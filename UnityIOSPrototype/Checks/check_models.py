import json
import math
from pathlib import Path

base = Path(__file__).resolve().parents[1]
models = base / "Assets" / "YardModels"
original = base.parent / "BreakwaterRelay" / "App" / "Models"
for name in ("UtilityPickup", "CoastalFir", "RelayBench"):
    path = models / (name + ".json")
    assert path.read_bytes() == (original / path.name).read_bytes(), name
    surfaces = json.loads(path.read_text())
    slots = set()
    triangles = 0
    for part in surfaces:
        slot = part["slot"]
        points = part["points"]
        normals = part["normals"]
        faces = part["indices"]
        assert slot and slot not in slots, (name, slot)
        slots.add(slot)
        assert len(points) == len(normals) > 0 and len(points) % 3 == 0
        assert all(math.isfinite(value) for value in points + normals)
        assert len(part["color"]) == 3 and all(0 <= ch <= 1 for ch in part["color"])
        assert 0 <= part["metal"] <= 1 and 0 <= part["rough"] <= 1
        assert faces and len(faces) % 3 == 0
        assert all(isinstance(index, int) and 0 <= index < len(points) // 3 for index in faces)
        triangles += len(faces) // 3
    assert triangles > 0
    print(f"{name}: {len(surfaces)} surfaces, {triangles:,} triangles, provenance and index bounds verified")
