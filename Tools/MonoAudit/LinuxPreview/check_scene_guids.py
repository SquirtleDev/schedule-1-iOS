"""Check direct YAML GUID references only. This does not resolve DLL fileIDs."""
from argparse import ArgumentParser
from collections import Counter
from pathlib import Path
import re

GUID = re.compile(rb'\bguid: ([0-9a-f]{32})\b')
BUILTINS = {b'00000000000000000000000000000000',
            b'0000000000000000e000000000000000',
            b'0000000000000000f000000000000000'}

def check(project, dependencies=False):
    known = BUILTINS.copy()
    for root in (project / "Assets", project / "Library/PackageCache", project / "Packages"):
        for path in root.rglob("*.meta"):
            with path.open('rb') as stream:
                match = re.search(rb'^guid: ([0-9a-f]{32})\b', stream.read(1024), re.M)
                if match:
                    known.add(match[1])
    failed = False
    for name in ("Menu", "Tutorial", "Main"):
        path = project / "Assets/Scenes" / (name + ".unity")
        counts = Counter()
        with path.open('rb') as stream:
            if not stream.readline().startswith(b'%YAML'):
                raise ValueError(f"{path} requires YAML serialization")
            while chunk := stream.read(1024 * 1024):
                counts.update(GUID.findall(chunk + stream.readline()))
        missing = counts.keys() - known
        print(name, len(counts), "distinct GUIDs,", len(missing), "unresolved")
        for guid in sorted(missing):
            print(guid.decode(), counts[guid], "references")
        failed |= bool(missing)
    if dependencies:
        checked = 0
        unresolved = Counter()
        for path in (project / "Assets").rglob("*"):
            if path.suffix.lower() not in {".prefab", ".mat", ".asset", ".anim", ".controller", ".mixer", ".playable"}:
                continue
            with path.open("rb") as stream:
                if not stream.readline().startswith(b"%YAML"):
                    continue
                checked += 1
                while chunk := stream.read(1024 * 1024):
                    chunk += stream.readline()
                    if path.suffix==".mixer":
                        # Exposed mixer parameter UUIDs belong to the mixer itself.
                        chunk = re.sub(rb"(?m)^  - guid: [0-9a-f]{32}\r?$", b"", chunk)
                    for guid in set(GUID.findall(chunk)) - known:
                        if not unresolved[guid]:
                            print(guid.decode(), path.relative_to(project))
                        unresolved[guid] += 1
        print(checked, "serialized YAML assets,", len(unresolved), "unresolved GUIDs")
        failed |= bool(unresolved)
    return int(failed)

if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("--dependencies", action="store_true")
    args = parser.parse_args()
    raise SystemExit(check(args.project, args.dependencies))
