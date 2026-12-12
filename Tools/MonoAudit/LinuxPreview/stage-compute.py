"""Preserve original D3D-only assets outside the iOS import path. Restore Editor VFX sources."""
from pathlib import Path
import re
import shutil
import sys
import tempfile

project, editor = map(Path, sys.argv[1:3])
assets = project/'Assets'
if (project/'Temp/UnityLockfile').exists() or not (assets/'Plugins/ScheduleOne.Effects.dll').is_file():
    sys.exit('Expected a closed private copy')
sources = editor/'Resources/PackageManager/BuiltInPackages/com.unity.visualeffectgraph/Shaders'
stock = {'VFXCopyBuffer':'CopyBuffer', 'VFXFillIndirectArgs':'Indirect', 'Sort':'Sort', 'UpdateStrips':'StripUpdate'}
folder = assets/'ComputeShader'
settings = project/'ProjectSettings/VFXManager.asset'
original = settings.read_text()
patched = original
for name, key in stock.items():
    source = sources/(name+'.compute')
    if not source.is_file():
        sys.exit('Missing Unity source '+name)
    meta = folder/(name+'.asset.meta')
    if not meta.exists():
        meta = folder/(name+'.compute.meta')
    guid = re.search(r'^guid: (\w+)', meta.read_text(), re.M)[1]
    patched, count = re.subn(r'  m_'+key+r'Shader: .*', '  m_'+key+'Shader: {fileID: 7200000, guid: '+guid+', type: 3}', patched)
    if count != 1:
        sys.exit('Unexpected VFX settings')
backup = Path(tempfile.mkdtemp(prefix='compute-backup.',dir=project.parent))
print('Compute backup', backup)
shutil.copy2(settings, backup)
for path in [*folder.glob('*.asset'), assets/'Resources/shaders/CoverShader.asset']:
    if not path.exists():
        continue
    data = path.read_bytes()
    if b'--- !u!72 ' not in data or set(re.findall(rb'targetRenderer: (\d+)',data)) != {b'2'}:
        sys.exit('Unexpected compute format '+str(path))
    for item in (path, Path(str(path)+'.meta')):
        dest = backup/item.relative_to(assets)
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.move(item,dest)
for name in stock:
    target = folder/(name+'.compute')
    code = (sources/target.name).read_text().replace('Packages/com.unity.visualeffectgraph/Shaders/', '')
    target.write_text(code)
    meta = backup/'ComputeShader'/(name+'.asset.meta')
    if meta.exists():
        guid = re.search(r'^guid: (\w+)',meta.read_text(),re.M)[1]
        Path(str(target)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\nComputeShaderImporter:\n  externalObjects: {}\n')
for name in ('VFXInstancing.hlsl','VFXParticleStripCommon.hlsl'):
    shutil.copy2(sources/name,folder/name)
settings.write_text(patched)
print('Restored',len(stock),'VFX utility kernels. Unconverted compute assets remain in the private backup.')
# Keep the resource paths and GUIDs for runtime loads and serialized prefab users.
changes = {}
shutil.copy2(sources/"SDFBaker/SdfUtils.hlsl",folder/"SdfUtils.hlsl")
for source in Path(sys.argv[3]).glob('*.compute'):
    name = source.stem
    if name in stock or name == 'InstancingShader':
        continue
    target = (assets/'Resources/shaders' if name == 'CoverShader' else folder)/source.name
    meta = backup/target.relative_to(assets).with_suffix('.asset.meta')
    if not meta.exists():
        meta = Path(str(target)+'.meta')
    if not meta.exists():
        sys.exit('Missing compute GUID for '+name)
    guid = re.search(r'^guid: (\w+)',meta.read_text(),re.M)[1]
    shutil.copy2(source,target)
    Path(str(target)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\nComputeShaderImporter:\n  externalObjects: {}\n')
    before = ('{fileID: 7200000, guid: '+guid+', type: 2}').encode()
    changes[before] = before.replace(b'type: 2',b'type: 3')
    print('Restored', target.name)
for path in [*(assets/'Scenes').glob('*.unity'), *assets.rglob('*.prefab'), *(assets/'MonoBehaviour').glob('*.asset')]:
    data = path.read_bytes()
    if b'fileID: 7200000,' not in data:
        continue
    revised = data
    for before, after in changes.items():
        revised = revised.replace(before,after)
    if revised != data:
        dest = backup/path.relative_to(assets)
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(path,dest)
        path.write_bytes(revised)
