"""Encode the observed Unity Metal ABI records for reflected simple stages."""
import re
import struct

from shader_parameter_blob import read_variant_parameters


ATTRIBUTES = {"POSITION0": 0, "NORMAL0": 1, "TANGENT0": 2, "COLOR0": 3,
              **{f"TEXCOORD{index}": 4 + index for index in range(8)}}


def signed_words(*values):
    return struct.pack(f"<{len(values)}i", *values)


def name_bytes(name):
    data = name.encode("ascii")
    return signed_words(len(data)) + data + b"\0" * (-len(data) % 4)


def constant_shape(metal_type):
    if not re.fullmatch(r"float(?:[1-4](?:x[1-4])?)?", metal_type):
        raise ValueError("Only direct float fields are supported by the Metal reflection probe.")
    dimensions = (metal_type.removeprefix("float") or "1").split("x")
    if len(dimensions) == 2:
        columns, rows = map(int, dimensions)
        return rows, columns, 1
    return 1, int(dimensions[0]), 0


def channel_trailer(stage, source):
    if stage == 24:  # Fragment
        return signed_words(0, 0)
    if stage != 23:  # Vertex
        raise ValueError("Unexpected Unity Metal stage type.")
    channels = re.findall(r"\w+\s+(\w+)\s+\[\[\s*attribute\((\d+)\)", source)
    if len(channels) != len(re.findall(r"\[\[\s*attribute\s*\(", source)):
        raise ValueError("Unrecognized Metal vertex input attribute.")
    indexed = [(ATTRIBUTES[name], 13 + int(slot)) for name, slot in channels]
    if len({channel for channel, _ in indexed}) != len(indexed):
        raise ValueError("Metal vertex inputs repeat a Unity vertex channel.")
    return signed_words(sum(1 << channel for channel, _ in indexed), len(indexed),
                        *(value for item in indexed for value in item))


def parameter_blob(source, layouts):
    # The official iOS player tables have one unnamed constant-buffer record,
    # followed by the named buffers and the resource bindings for each stage.
    parts = [signed_words(202012090, 1 + len(layouts)), signed_words(0, 0, 0, 0)]
    bindings = []
    for buffer in layouts:
        name = name_bytes(buffer["buffer"])
        members = buffer["members"]
        parts.extend((name, signed_words(buffer["size"], len(members))))
        for member in members:
            rows, columns, matrix = constant_shape(member["type"])
            parts.extend((name_bytes(member["name"]),
                          signed_words(0, rows, columns, matrix, 0, member["offset"])))
        parts.append(signed_words(0))  # No nested struct fields.
        bindings.append(name + signed_words(1, buffer["slot"], 0))
    samplers = {name: int(slot) for name, slot in re.findall(
        r"\bsampler\s+(\w+)\s*\[\[\s*sampler\s*\((\d+)\)", source
    )}
    textures = re.findall(
        r"\btexture2d<float,\s*access::sample\s*>\s*(\w+)\s*\[\[\s*texture\s*\((\d+)\)", source
    )
    if len(textures) != len(re.findall(r"\[\[\s*texture\s*\(", source)):
        raise ValueError("Unrecognized Metal texture binding.")
    for name, slot in textures:
        sampler = "sampler" + name
        if sampler not in samplers:
            raise ValueError("No matched sampler for the reflected Metal texture.")
        bindings.append(name_bytes(name) + signed_words(0, int(slot), samplers.pop(sampler), 4))
    if samplers:
        raise ValueError("The probe does not encode standalone Metal sampler states.")
    return b"".join(parts + [signed_words(len(bindings))] + bindings)


def verify_parameter_blob(data, layouts):
    result = read_variant_parameters(data)
    for buffer, original, binding in zip(result["buffers"][1:], layouts, result["bufferBindings"], strict=True):
        if (buffer["name"], buffer["size"], binding["name"], binding["slot"]) != (
            original["buffer"], original["size"], original["buffer"], original["slot"]
        ):
            raise ValueError("Metal constant buffer did not round trip.")
        for member, field in zip(buffer["members"], original["members"], strict=True):
            if (member["name"], member["fields"][-1]) != (field["name"], field["offset"]):
                raise ValueError("Metal constant offset did not round trip.")
