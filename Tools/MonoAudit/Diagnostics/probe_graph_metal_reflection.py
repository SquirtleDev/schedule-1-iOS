"""Test an exact SM4 pass pair with reflection rebuilt from Unity's serialized metadata."""
import argparse
import json
import os
from pathlib import Path
import re
import struct

from translate_graph_samples import original_menu_graphs, private_output, run, stages, unity_bindings


def metal_layout(source):
    """Calculate and assert the alignment of the emitted float-only Metal buffers."""
    layouts = []
    assertions = []
    structs = re.findall(r"\bstruct (\w+_Type)\s*\{([^{}]+)\};", source)
    for name, body in structs:
        members = []
        alignment, offset = 1, 0
        for declaration in body.strip().splitlines():
            field = re.fullmatch(r"\s*(float(?:[1-4](?:x[1-4])?)?)\s+(\w+);\s*", declaration)
            if field is None:
                raise ValueError("Unrecognized constant-buffer layout in emitted Metal source.")
            metal_type, member = field.groups()
            dimensions = (metal_type.removeprefix("float") or "1").split("x")
            columns, rows = map(int, dimensions) if len(dimensions) == 2 else (1, int(dimensions[0]))
            vector_alignment = {1: 4, 2: 8, 3: 16, 4: 16}[rows]
            alignment = max(alignment, vector_alignment)
            offset = (offset + vector_alignment - 1) & -vector_alignment
            members.append({"name": member, "type": metal_type, "offset": offset})
            assertions.append(
                f'static_assert(__builtin_offsetof({name}, {member}) == {offset}, "buffer member offset");'
            )
            offset += columns * vector_alignment
        size = (offset + alignment - 1) & -alignment
        layouts.append({"buffer": name.removesuffix("_Type"), "size": size, "members": members})
        assertions.append(f'static_assert(sizeof({name}) == {size}, "buffer size");')
    if not layouts:
        raise ValueError("No named Metal constant buffers found.")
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


def sm4_reflection(program, names):
    parameters = program.m_CommonParameters
    buffers = parameters.m_ConstantBuffers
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
    buffer_offset = table.append(bytes(24 * len(buffers)))
    resource_offset = table.append(bytes(32 * len(bindings)))
    table.write(0, len(buffers), buffer_offset, len(bindings), resource_offset, 0x400, 0, 0)
    for index, buffer in enumerate(buffers):
        if buffer.m_StructParams:
            raise ValueError("The probe only supports flat constant buffers.")
        members = [(item, True) for item in buffer.m_MatrixParams] + [
            (item, False) for item in buffer.m_VectorParams
        ]
        member_offset = table.append(bytes(24 * len(members)))
        name = table.string(names[buffer.m_NameIndex])
        table.write(buffer_offset + index * 24, name, len(members), member_offset, buffer.m_Size, 0, 0)
        for slot, (item, matrix) in enumerate(sorted(members, key=lambda member: member[0].m_Index)):
            if item.m_Type != 0 or item.m_ArraySize != 0:
                raise ValueError("The probe only supports direct float constants.")
            rows = item.m_RowCount if matrix else 1
            columns = 4 if matrix else item.m_Dim
            shader_type = 3 if matrix else int(columns > 1)
            type_offset = table.append(struct.pack("<6HI", shader_type, 3, rows, columns, 0, 0, 0))
            table.write(member_offset + slot * 24, table.string(names[item.m_NameIndex]),
                        item.m_Index, rows * columns * 4, 2, type_offset, 0)
    for index, (name, *binding) in enumerate(bindings):
        table.write(resource_offset + 32 * index, table.string(name), *binding, 1, 0)
    return bytes(table.data)


def attach_reflection(bytecode, reflection):
    count, = struct.unpack_from("<I", bytecode, 28)
    offsets = struct.unpack_from(f"<{count}I", bytecode, 32)
    chunks = []
    for offset in offsets:
        tag = bytecode[offset:offset + 4]
        size, = struct.unpack_from("<I", bytecode, offset + 4)
        if tag == b"RDEF":
            raise ValueError("The original already has D3D reflection.")
        if tag in (b"SHEX", b"SHDR"):
            version, = struct.unpack_from("<I", bytecode, offset + 8)
            if version & 0xFFFF != 0x0040:
                raise ValueError("The probe requires shader model 4.0 descriptors.")
        chunks.append(bytecode[offset:offset + 8 + size])
    chunks.append(b"RDEF" + words(len(reflection)) + reflection)
    offset = 32 + 4 * len(chunks)
    locations = []
    for chunk in chunks:
        locations.append(offset)
        offset += len(chunk)
    # This is a cross-compiler input. Retain original program/signature chunks.
    return b"DXBC" + bytes(16) + words(1, offset, len(chunks), *locations) + b"".join(chunks)


def metal_pair(args):
    matches = [shader for shader in original_menu_graphs(args.game_data, args.shader_inventory, args.menu_shader_audit)
               if shader.m_ParsedForm.m_Name == args.shader]
    if len(matches) != 1:
        raise ValueError("Expected one original shader identity.")
    shader, = matches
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
        shader_pass = shader.m_ParsedForm.m_SubShaders[subshader].m_Passes[pass_index]
        program = getattr(shader_pass, "prog" + candidate["stage"])
        variant = candidate["variantParameters"]
        if (variant["bufferBindings"] or variant["textures"] or variant["inlineSamplers"]
                or any(item["members"] or item["structures"] for item in variant["buffers"])):
            raise ValueError("The probe requires a pass fully described by the shared parameter records.")
        names = {index: name for name, index in shader_pass.m_NameIndices}
        filename = directory / (candidate["stage"] + ".dxbc")
        filename.write_bytes(attach_reflection(original, sm4_reflection(program, names)))
        metal = filename.with_suffix(".metal")
        if not run([args.hlslcc, filename, metal], filename.with_suffix(".log")):
            raise ValueError("HLSLcc did not emit Metal source for the reflected original stage.")
        source = metal.read_text()
        layout, assertions = metal_layout(source)
        # Keep the derived layout for reconstructing parameter records later.
        metal.write_text(source + "\n" + assertions)
        sources[candidate["stage"]] = source
        layouts[candidate["stage"]] = layout
    if len(selected_passes) != 1 or set(sources) != {"Vertex", "Fragment"}:
        raise ValueError("Expected a vertex and fragment stage from the same original pass.")
    # Varying keys include the semantic, so compare each semantic and its type.
    pattern = re.compile(r"\b(\w+)\s+\w+\s*\[\[\s*user\((\w+)\)")
    vertex = set(pattern.findall(sources["Vertex"]))
    fragment = set(pattern.findall(sources["Fragment"]))
    if not fragment or not fragment <= vertex:
        raise ValueError("The Metal stages disagree on the varying interface.")
    (directory / "buffer-layouts.json").write_text(json.dumps(layouts, indent=2) + "\n")
    return {"originalPasses": 1, "hlslccMetalStages": 2, "linkedVaryings": len(fragment),
            "buffersWithLayoutAssertions": sum(map(len, layouts.values()))}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_data", type=Path)
    parser.add_argument("shader_inventory", type=Path)
    parser.add_argument("menu_shader_audit", type=Path)
    parser.add_argument("private_output", type=Path)
    parser.add_argument("--hlslcc", type=Path, required=True)
    parser.add_argument("--shader", required=True)
    os.umask(0o077)
    print(json.dumps(metal_pair(parser.parse_args()), sort_keys=True))
