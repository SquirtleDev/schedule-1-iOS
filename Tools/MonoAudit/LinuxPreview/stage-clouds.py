"""Bind the planar weather meshes to a transparent URP shader."""
from pathlib import Path
import re
import shutil
import sys
import tempfile

project = Path(sys.argv[1]).resolve()
assets = project/'Assets'
if (project/'Temp/UnityLockfile').exists():
    raise SystemExit('Close the editor first')
shader = assets/'DeviceClouds.shader'
guid = '7aaeb29cc5ca449481cf83e37d11f158'
noise = re.search(r'^guid: (\w+)', (assets/'Texture2D/T_CloudNoise_2.png.meta').read_text(), re.M)[1]
backup = Path(tempfile.mkdtemp(dir=project.parent, prefix='clouds-'))
changes = {}
for suffix in ['', ' (Tutorial)']:
    path = assets/'Material'/('Weather_PlanarClouds'+suffix+'.mat')
    data = path.read_text()
    if guid in data and noise in data:
        continue
    if '_CloudDensity:' not in data or '_CloudNoise:' in data or '    m_TexEnvs:\n' not in data:
        raise ValueError(path)
    prefix = '    - ' if '    - _CloudDensity:' in data else '      '
    data = re.sub(r'^  m_Shader: .*$', '  m_Shader: {fileID: 4800000, guid: '+guid+', type: 3}',data,flags=re.M)
    data = re.sub(r'^  m_CustomRenderQueue: .*$', '  m_CustomRenderQueue: 2900',data,flags=re.M)
    data = data.replace('    m_TexEnvs:\n', '    m_TexEnvs:\n'+prefix+'''_CloudNoise:
        m_Texture: {fileID: 2800000, guid: '''+noise+''', type: 3}
        m_Scale: {x: 1, y: 1}
        m_Offset: {x: 0, y: 0}
''')
    if guid not in data:
        raise ValueError(path)
    changes[path] = data
shutil.copyfile(Path(__file__).with_name(shader.name), shader)
shader.with_suffix('.shader.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\n')
for path,data in changes.items():
    shutil.copy2(path,backup)
    path.write_text(data)
print('Weather material backups',backup)

# Limit the sky reflection to the open ocean. Other liquids use different properties.
path = assets/'Material/StylizedWater2_Ocean - Copy.mat'
guid = '780ee254a11e46269e4e6f9d1c704096'
shader = assets/'DeviceOcean.shader'
data = path.read_text()
if '_BumpMap:' not in data or '_ReflectionStrength:' not in data:
    raise ValueError(path)
shutil.copyfile(Path(__file__).with_name(shader.name), shader)
shader.with_suffix('.shader.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\n')
if guid not in data:
    shutil.copy2(path,backup)
    data = re.sub(r'^  m_Shader: .*$', '  m_Shader: {fileID: 4800000, guid: '+guid+', type: 3}',data,flags=re.M)
    data = re.sub(r'^  m_CustomRenderQueue: .*$', '  m_CustomRenderQueue: 2000',data,flags=re.M)
    if guid not in data:
        raise ValueError(path)
    path.write_text(data)
