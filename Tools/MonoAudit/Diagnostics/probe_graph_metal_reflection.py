"""Translate original SM4/SM5 programs using Unity's serialized reflection."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import struct

from metal_stage_metadata import channel_trailer, constant_shape, parameter_blob, verify_parameter_blob
from translate_graph_samples import dxbc_programs, original_menu_graphs, private_output, run, stages, unity_bindings

VARYING = re.compile(r"\b(\w+)\s+\w+\s*\[\[\s*user\((\w+)\)")


def metal_layout(source):
    """Calculate and assert the alignment of the emitted float-only Metal buffers."""
    layouts = []
    assertions = []
    structs = re.findall(r"\bstruct (\w+_Type)\s*\{([^{}]+)\};", source)
    slots = {name: int(slot) for name, slot in re.findall(
        r"\bconstant (\w+_Type)&\s+\w+\s*\[\[\s*buffer\s*\((\d+)\)", source
    )}
    for name, body in structs:
        members = []
        alignment, offset = 1, 0
        for declaration in body.strip().splitlines():
            field = re.fullmatch(r"\s*(float(?:[1-4](?:x[1-4])?)?)\s+(\w+);\s*", declaration)
            if field is None:
                raise ValueError("Unrecognized constant-buffer layout in emitted Metal source.")
            metal_type, member = field.groups()
            rows, columns, matrix = constant_shape(metal_type)
            vector_alignment = {1: 4, 2: 8, 3: 16, 4: 16}[rows if matrix else columns]
            alignment = max(alignment, vector_alignment)
            offset = (offset + vector_alignment - 1) & -vector_alignment
            members.append({"name": member, "type": metal_type, "offset": offset})
            assertions.append(
                f'static_assert(__builtin_offsetof({name}, {member}) == {offset}, "buffer member offset");'
            )
            offset += (columns if matrix else 1) * vector_alignment
        size = (offset + alignment - 1) & -alignment
        if name not in slots:
            raise ValueError("No binding slot for a declared Metal constant buffer.")
        layouts.append({"buffer": name.removesuffix("_Type"), "slot": slots[name],
                        "size": size, "members": members})
        assertions.append(f'static_assert(sizeof({name}) == {size}, "buffer size");')
    if len(layouts) != len(re.findall(r"\[\[\s*buffer\s*\(", source)):
        raise ValueError("Unmodeled Metal buffer bindings.")
    return layouts, "\n".join(assertions) + "\n"


def words(*values):
    return struct.pack(f"<{len(values)}I", *values)


class ReflectionTable:
    def __init__(self):
        self.data = bytearray(28)

    def append(self, data):
        offset = len(self.data)
        self.data.extend(data)
        return offset

    def string(self, text):
        data = text.encode("ascii") + b"\0"
        return self.append(data + b"\0" * (-len(data) % 4))

    def write(self, offset, *values):
        data = words(*values)
        self.data[offset:offset + len(data)] = data


def shader_reflection(program, names, variant, program_version):
    if program_version not in (0x40, 0x50):
        raise ValueError("The probe requires shader model 4.0 or 5.0 descriptors.")
    if variant["bufferBindings"] or variant["textures"] or variant["inlineSamplers"]:
        raise ValueError("The probe requires shared resource bindings.")
    parameters = program.m_CommonParameters
    buffer_layouts = {}
    for buffer in parameters.m_ConstantBuffers:
        if buffer.m_StructParams:
            raise ValueError("The probe only supports flat constant buffers.")
        members = {}
        for item in buffer.m_MatrixParams:
            members[names[item.m_NameIndex]] = (item.m_Type, item.m_RowCount, 4, 1,
                                               item.m_ArraySize, item.m_Index)
        for item in buffer.m_VectorParams:
            members[names[item.m_NameIndex]] = (item.m_Type, 1, item.m_Dim, 0,
                                               item.m_ArraySize, item.m_Index)
        buffer_layouts[names[buffer.m_NameIndex]] = (buffer.m_Size, members)
    for buffer in variant["buffers"]:
        if not buffer["name"]:
            if buffer["size"] != 0 or buffer["members"] or buffer["structures"]:
                raise ValueError("Unexpected data in unnamed constant buffer.")
            continue
        if buffer["structures"] or buffer["name"] not in buffer_layouts:
            raise ValueError("The probe only supports flat constant buffers with shared declarations.")
        _, members = buffer_layouts[buffer["name"]]
        for member in buffer["members"]:
            old = members.get(member["name"])
            if old is not None and old != member["fields"]:
                raise ValueError("Conflicting shared and variant shader constant fields.")
            members[member["name"]] = member["fields"]
        buffer_layouts[buffer["name"]] = (buffer["size"], members)

    bindings = [(names[item.m_NameIndex], 0, 0, 0, 0, item.m_Index)
                for item in parameters.m_ConstantBufferBindings]
    samplers = set()
    for texture in parameters.m_TextureParams:
        # Unity TextureDimension.Tex2D is 2, D3D_SRV_DIMENSION_TEXTURE2D is 4.
        if (texture.m_Dim != 2 or texture.m_MultiSampled or
                texture.m_SamplerIndex < 0 or texture.m_SamplerIndex in samplers):
            raise ValueError("The probe supports unshared regular Texture2D samplers.")
        samplers.add(texture.m_SamplerIndex)
        name = names[texture.m_NameIndex]
        bindings.append((name, 2, 5, 4, 0xFFFFFFFF, texture.m_Index))
        bindings.append(("sampler" + name, 3, 0, 0, 0, texture.m_SamplerIndex))
    if parameters.m_Samplers or parameters.m_UAVParams or parameters.m_BufferParams:
        raise ValueError("The probe requires simple buffer and texture bindings.")

    table = ReflectionTable()
    buffer_offset = table.append(bytes(24 * len(buffer_layouts)))
    resource_offset = table.append(bytes(32 * len(bindings)))
    table.write(0, len(buffer_layouts), buffer_offset, len(bindings), resource_offset, program_version << 4, 0, 0)
    stride = 40 if program_version == 0x50 else 24
    for index, (name, (size, members)) in enumerate(buffer_layouts.items()):
        member_offset = table.append(bytes(stride * len(members)))
        table.write(buffer_offset + index * 24, table.string(name), len(members), member_offset, size, 0, 0)
        for slot, (member, fields) in enumerate(sorted(members.items(), key=lambda item: item[1][-1])):
            kind, rows, columns, matrix, array, offset = fields
            if kind != 0 or array != 0:
                raise ValueError("The probe only supports direct float constants.")
            shader_type = 3 if matrix else int(columns > 1)
            type_offset = table.append(struct.pack("<6HI", shader_type, 3, rows, columns, 0, 0, 0))
            table.write(member_offset + slot * stride, table.string(member), offset,
                        rows * columns * 4, 2, type_offset, 0)
    for index, (name, *binding) in enumerate(bindings):
        table.write(resource_offset + 32 * index, table.string(name), *binding, 1, 0)
    return bytes(table.data)


def dxbc_chunks(bytecode):
    count, = struct.unpack_from("<I", bytecode, 28)
    offsets = struct.unpack_from(f"<{count}I", bytecode, 32)
    for offset in offsets:
        size, = struct.unpack_from("<I", bytecode, offset + 4)
        yield bytecode[offset:offset + 8 + size]


def attach_reflection(shader, original, candidate):
    chunks = list(dxbc_chunks(original))
    if any(chunk.startswith(b"RDEF") for chunk in chunks):
        raise ValueError("The original already has D3D reflection.")
    code, = [chunk for chunk in chunks if chunk[:4] in (b"SHEX", b"SHDR")]
    version, = struct.unpack_from("<I", code, 8)
    shader_pass = shader.m_ParsedForm.m_SubShaders[candidate["subshader"]].m_Passes[candidate["pass"]]
    program = getattr(shader_pass, "prog" + candidate["stage"])
    names = {index: name for name, index in shader_pass.m_NameIndices}
    reflection = shader_reflection(program, names, candidate["variantParameters"], version & 0xFFFF)
    chunks.append(b"RDEF" + words(len(reflection)) + reflection)
    offset = 32 + 4 * len(chunks)
    locations = []
    for chunk in chunks:
        locations.append(offset)
        offset += len(chunk)
    # This is a cross-compiler input. Retain original program/signature chunks.
    return b"DXBC" + bytes(16) + words(1, offset, len(chunks), *locations) + b"".join(chunks)


def find_shader(args):
    matches = [shader for shader in original_menu_graphs(args.game_data, args.shader_inventory, args.menu_shader_audit)
               if shader.m_ParsedForm.m_Name == args.shader]
    if len(matches) != 1:
        raise ValueError("Expected one original shader identity.")
    return matches[0]


def emit_metal(args, filename, data, gpu_type):
    filename.write_bytes(data)
    metal = filename.with_suffix(".metal")
    if not run([args.hlslcc, filename, metal], filename.with_suffix(".log")):
        raise ValueError("HLSLcc did not emit Metal source for the reflected original stage.")
    source = metal.read_text()
    layout, assertions = metal_layout(source)
    parameters = parameter_blob(source, layout)
    verify_parameter_blob(parameters, layout)
    filename.with_suffix(".parameters").write_bytes(parameters)
    filename.with_suffix(".channels").write_bytes(channel_trailer(gpu_type, source))
    metal.write_text(source + "\n" + assertions)
    return source, layout


def metal_pair(args):
    shader = find_shader(args)
    directory = private_output(args.private_output)
    selected_passes = set()
    sources = {}
    layouts = {}
    for stage, original in stages(shader).items():
        candidates = [item for item in unity_bindings(shader, original, stage)
                      if "variantParameters" in item and not item["keywords"]]
        candidate, = candidates
        subshader, pass_index = candidate["subshader"], candidate["pass"]
        selected_passes.add((subshader, pass_index))
        filename = directory / (candidate["stage"] + ".dxbc")
        sources[candidate["stage"]], layouts[candidate["stage"]] = emit_metal(
            args, filename, attach_reflection(shader, original, candidate), 23 if stage == 1 else 24
        )
    if len(selected_passes) != 1 or set(sources) != {"Vertex", "Fragment"}:
        raise ValueError("Expected a vertex and fragment stage from the same original pass.")
    # Varying keys include the semantic, so compare each semantic and its type.
    vertex = set(VARYING.findall(sources["Vertex"]))
    fragment = set(VARYING.findall(sources["Fragment"]))
    if not fragment or not fragment <= vertex:
        raise ValueError("The Metal stages disagree on the varying interface.")
    (directory / "buffer-layouts.json").write_text(json.dumps(layouts, indent=2) + "\n")
    return {"originalPasses": 1, "hlslccMetalStages": 2, "linkedVaryings": len(fragment),
            "buffersWithLayoutAssertions": sum(map(len, layouts.values()))}


def metal_all_programs(args):
    shader = find_shader(args)
    directory = private_output(args.private_output)
    programs = {}
    for stage, original in dxbc_programs(shader):
        programs[hashlib.sha256(original).digest()] = stage, original
    variants = set()
    layouts = {}
    varyings = {}
    for stage, original in programs.values():
        candidates = unity_bindings(shader, original, stage)
        if not candidates or any("variantParameters" not in item for item in candidates):
            raise ValueError("An original stage has no fully decoded Unity variant binding.")
        for candidate in candidates:
            data = attach_reflection(shader, original, candidate)
            digest = hashlib.sha256(data).hexdigest()
            if digest not in layouts:
                source, layouts[digest] = emit_metal(
                    args, directory / (digest + ".dxbc"), data, 23 if stage == 1 else 24
                )
                varyings[digest] = set(VARYING.findall(source))
            variants.add((candidate["subshader"], candidate["pass"], candidate["stage"],
                          tuple(candidate["keywords"] or ()), digest))
    checked = 0
    passes = {(subshader, shader_pass) for subshader, shader_pass, _, _, _ in variants}
    for subshader, shader_pass in passes:
        vertices = [(set(keywords), digest) for sub, index, stage, keywords, digest in variants
                    if (sub, index, stage) == (subshader, shader_pass, "Vertex")]
        fragments = [(set(keywords), digest) for sub, index, stage, keywords, digest in variants
                     if (sub, index, stage) == (subshader, shader_pass, "Fragment")]
        joint = set.union(set(), *(keywords for keywords, _ in vertices)) & set.union(
            set(), *(keywords for keywords, _ in fragments)
        )
        for keywords, digest in fragments:
            candidates = [vertex for vk, vertex in vertices if vk & joint == keywords & joint]
            if not candidates or any(not varyings[digest] <= varyings[vertex] for vertex in candidates):
                raise ValueError("An original pass has incompatible Metal varyings.")
            checked += 1
    (directory / "buffer-layouts.json").write_text(json.dumps(layouts, indent=2) + "\n")
    (directory / "program-mapping.json").write_text(json.dumps(sorted(variants), indent=2) + "\n")
    return {"originalPrograms": len(programs), "mappedVariants": len(variants),
            "hlslccMetalStages": len(layouts), "passes": len(passes), "matchedFragmentVariants": checked}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_data", type=Path)
    parser.add_argument("shader_inventory", type=Path)
    parser.add_argument("menu_shader_audit", type=Path)
    parser.add_argument("private_output", type=Path)
    parser.add_argument("--hlslcc", type=Path, required=True)
    parser.add_argument("--shader", required=True)
    parser.add_argument("--all-programs", action="store_true")
    os.umask(0o077)
    args = parser.parse_args()
    result = metal_all_programs(args) if args.all_programs else metal_pair(args)
    print(json.dumps(result, sort_keys=True))
