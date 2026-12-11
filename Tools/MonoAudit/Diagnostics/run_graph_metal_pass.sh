#!/usr/bin/env bash
set -euo pipefail
umask 077
if [[ "${1:-}" == --serialize ]]; then
    data="$2"
    baseline="$3"
    stage="$4"
    mkdir -m 700 "$stage"
    serialize=1
else
    stage="$PRIVATE_METAL_DIR"
    data="$stage/game/Schedule I/Schedule I_Data"
    serialize=0
fi
diagnostics="$PWD/Tools/MonoAudit/Diagnostics"
revision=3ea1fcd6bd0ac445bc078de0bf32f0950188577b
source="$stage/hlslcc"
mkdir "$source"
curl -fsSL --retry 2 "https://codeload.github.com/Unity-Technologies/HLSLcc/tar.gz/$revision" -o "$stage/hlslcc.tar.gz"
printf '%s  %s\n' 'f07b9c04c1090216b0d434d3b87ad986b2231257ecb76f42de9dd4c12224f2a0' "$stage/hlslcc.tar.gz" | shasum -a 256 -c -
tar xzf "$stage/hlslcc.tar.gz" --strip-components=1 -C "$source"
(
    cd "$source"
    c++ -std=c++11 -O1 -I. -Iinclude -Isrc -Isrc/cbstring -Isrc/internal_includes \
        "$diagnostics/hlslcc_metal_probe.cpp" src/*.cpp src/cbstring/*.c -o "$stage/hlslcc-probe"
) >"$stage/hlslcc-build.log" 2>&1 || { echo "HLSLcc compiler build failed."; exit 1; }

python3 -m venv "$stage/python"
"$stage/python/bin/python" -m pip install --disable-pip-version-check UnityPy==1.25.4 >"$stage/pip.log" 2>&1 \
    || { echo "Unity asset inspector installation failed."; exit 1; }
"$stage/python/bin/python" -B - "$stage" "$diagnostics/.." "$data" "$serialize" >"$stage/stage.log" 2>&1 <<'PY' || { echo "Private shader input staging failed."; exit 1; }
import json
from pathlib import Path
import sys

sys.path.insert(0, sys.argv[2])
from stage_zip import stage
from UnityPy import load

root = Path(sys.argv[1])
member = "Schedule I/Schedule I_Data/sharedassets0.assets"
game = root / "game"
name = "Shader Graphs/Particle Shader"
if sys.argv[4] == "0":
    stage(root / "mono.zip", game, include=lambda filename: filename == member)
original = Path(sys.argv[3]) / "sharedassets0.assets"
matches = [{"file": original.name, "pathId": entry.path_id, "name": name}
           for entry in load(str(original)).objects
           if entry.type.name == "Shader" and getattr(entry.read().m_ParsedForm, "m_Name", None) == name]
if len(matches) != 1:
    raise ValueError("Expected the original particle shader.")
(root / "inventory.json").write_text(json.dumps(matches))
(root / "selection.json").write_text(json.dumps({"privateShaderCounts": {name: 1}}))
PY
"$stage/python/bin/python" -B "$diagnostics/probe_graph_metal_reflection.py" \
    "$data" "$stage/inventory.json" "$stage/selection.json" \
    "$stage/stages" --hlslcc "$stage/hlslcc-probe" --shader 'Shader Graphs/Particle Shader' --all-programs \
    >"$stage/reflection.log" 2>&1 || { echo "Original shader program reflection failed."; exit 1; }
"$stage/python/bin/python" -B - "$stage/reflection.log" <<'PY'
import json
from pathlib import Path
import sys

result = json.loads(Path(sys.argv[1]).read_text())
for name in ("originalPrograms", "mappedVariants", "matchedFragmentVariants", "passes", "hlslccMetalStages"):
    print(f"{name}={int(result[name])}")
PY

if [[ "$serialize" == 1 ]]; then
    "$stage/python/bin/python" -B "$diagnostics/stage_original_metal_asset.py" \
        "$baseline" "$data/sharedassets0.assets" "$stage/stages" "$stage/replacement" \
        --shader 'Shader Graphs/Particle Shader'
    echo "PRIVATE_PARTICLE_SHADER_STAGED"
    exit 0
fi

if ! xcrun --sdk iphoneos metal --version >"$stage/metal-tool.log" 2>&1; then
    xcodebuild -downloadComponent MetalToolchain >"$stage/metal-tool-install.log" 2>&1 \
        || { echo "Apple Metal toolchain unavailable."; exit 1; }
fi
count=0
for shader in "$stage"/stages/*.metal; do
    name=$(basename "$shader" .metal)
    xcrun --sdk iphoneos metal -c -std=ios-metal2.4 -mios-version-min=16.0 \
        "$shader" -o "$stage/$name.air" >"$stage/$name.compiler.log" 2>&1 \
        || { echo "iPhoneOS Metal compiler rejected a stage after $count compiled stages."; exit 1; }
    test -s "$stage/$name.air"
    xcrun --sdk iphoneos metallib "$stage/$name.air" -o "$stage/$name.metallib" \
        >"$stage/$name.linker.log" 2>&1 || { echo "iPhoneOS Metal library link failed."; exit 1; }
    test "$(head -c 4 "$stage/$name.metallib")" = MTLB
    count=$((count + 1))
done
echo "Compiled and linked $count original-program stages with the iPhoneOS Metal SDK."
