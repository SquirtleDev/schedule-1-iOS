"""Read the observed Unity 2022.3 D3D11 per-variant shader parameter layout."""
import struct


class ParameterReader:
    def __init__(self, data):
        self.data = data
        self.offset = 0

    def integers(self, count):
        size = count * 4
        if self.offset + size > len(self.data):
            raise ValueError("Truncated shader parameter record.")
        result = struct.unpack_from(f"<{count}i", self.data, self.offset)
        self.offset += size
        return result

    def integer(self):
        return self.integers(1)[0]

    def count(self, minimum_record_size):
        count = self.integer()
        if count < 0 or count > (len(self.data) - self.offset) // minimum_record_size:
            raise ValueError("Invalid shader parameter array size.")
        return count

    def name(self):
        size = self.integer()
        padded_size = (size + 3) & ~3
        end = self.offset + padded_size
        if size < 0 or end > len(self.data):
            raise ValueError("Invalid shader parameter name size.")
        value = self.data[self.offset:self.offset + size].decode("ascii")
        self.offset = end
        return value

    def members(self):
        return [{"name": self.name(), "fields": self.integers(6)}
                for _ in range(self.count(28))]


def read_variant_parameters(data):
    """Read only known records, retaining unverified fields as raw values."""
    reader = ParameterReader(data)
    if reader.integer() != 202012090:
        raise ValueError("Unsupported shader parameter version.")

    buffers = []
    for _ in range(reader.count(16)):
        name = reader.name()
        size = reader.integer()
        members = reader.members()
        structures = []
        for _ in range(reader.count(20)):
            structure_name = reader.name()
            fields = reader.integers(3)
            structures.append({"name": structure_name, "fields": fields, "members": reader.members()})
        buffers.append({"name": name, "size": size, "members": members, "structures": structures})

    textures = []
    buffer_bindings = []
    inline_samplers = []
    for _ in range(reader.count(16)):
        name = reader.name()
        kind, slot = reader.integers(2)
        if kind == 0:
            sampler_slot, dimension = reader.integers(2)
            textures.append({"name": name, "slot": slot, "samplerSlot": sampler_slot,
                             "dimension": dimension})
        elif kind == 1:
            buffer_bindings.append({"name": name, "slot": slot, "flags": reader.integer()})
        elif kind == 4:
            inline_samplers.append({"slot": slot, "state": reader.integer()})
        else:
            raise ValueError("Unsupported shader resource record.")

    if reader.offset != len(data):
        raise ValueError("Unconsumed shader parameter data.")
    return {"buffers": buffers, "bufferBindings": buffer_bindings,
            "textures": textures, "inlineSamplers": inline_samplers}
