"""Remove only empty, unreferenced component records verified against the supplied level2."""
from pathlib import Path
import re
import struct
import sys
import UnityPy

original, scene, output = map(Path, sys.argv[1:])
nulls = {}
for obj in UnityPy.load(str(original)).objects:
    if obj.type.name == "MonoBehaviour":
        raw = obj.get_raw_data()
        if len(raw) == 32 and raw[16:] == bytes(16):
            nulls[obj.path_id] = struct.unpack_from("<q", raw, 4)[0]
if len(nulls) != 30:
    sys.exit("Unexpected source level, expected 30 empty records")
text = scene.read_bytes()
blocks = re.split(rb"(?m)(?=^--- !u!)", text)
removed = set()
links = set()
kept = []
link = re.compile(rb"(?m)^  - component: \{fileID: (\d+)\}\r?\n")
for block in blocks:
    header = re.match(rb"--- !u!(\d+) &(\d+)\r?\n", block)
    if header:
        kind, ident = map(int, header.groups())
        if kind == 114 and ident in nulls:
            if (b"  m_GameObject: {fileID: %d}" % nulls[ident] not in block or
                    not block.rstrip().endswith(b"  m_Script: {fileID: 0}\n  m_Name:\n  m_EditorClassIdentifier:")):
                sys.exit(f"Unexpected serialized data in {ident}")
            removed.add(ident)
            continue
        if kind == 1 and ident in nulls.values():
            def replace(match):
                component = int(match[1])
                if nulls.get(component) != ident:
                    return match[0]
                links.add(component)
                return b""
            block = link.sub(replace, block)
    kept.append(block)
result = b"".join(kept)
if removed != nulls.keys() or links != removed or any(
        int(match[1]) in removed for match in re.finditer(rb"\{fileID: (\d+)\}", result)):
    sys.exit("Component links differ or other references remain")
with output.open("xb") as target:
    target.write(result)
print(f"Verified and removed {len(removed)} empty records from the private copy")
