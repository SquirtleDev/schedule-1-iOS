"""Install the portable sky and restore alpha tests on recovered foliage."""
from pathlib import Path
import re
import shutil
import sys
import tempfile

project = Path(sys.argv[1]).resolve()
assets = project/'Assets'
if (project/'Temp/UnityLockfile').exists() or not (assets/'Plugins/ScheduleOne.Game.dll').exists():
    sys.exit('Use a closed private project')
backup = Path(tempfile.mkdtemp(prefix='graphics.',dir=project.parent))
print('Graphics backup',backup)
def preserve(path):
    dest = backup/path.relative_to(assets)
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(path,dest)

original = assets/'Shader/Custom_ScheduleOneSky.asset'
shader = assets/'Shader/DeviceSky.shader'
guid = 'f9b66501122082e4ea0eafdbe5a50c18'
if original.exists():
    meta = Path(str(original)+'.meta')
    if 'guid: '+guid not in meta.read_text() or shader.exists():
        sys.exit('Unexpected sky asset')
    for file in (original,meta):
        preserve(file)
        file.unlink()
    Path(str(shader)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\nShaderImporter:\n  externalObjects: {}\n')
elif not shader.exists():
    sys.exit('No original or installed sky shader')
shutil.copy2(Path(__file__).with_name('DeviceSky.shader'),shader)
mat = assets/'Material/SkyMat.mat'
preserve(mat)
text = mat.read_text()
if guid not in text: sys.exit('Unknown sky material')
mat.write_text(text.replace('guid: '+guid+', type: 2','guid: '+guid+', type: 3'))
for name in ['Fir Common Leaves','Fir Common Leaves no wind','Fir L1 Billboard','Fir L2 Billboard',
             'InstancedTree_LOD0','InstancedTree_LOD1','InstancedBillboard','InstancedGrass','StylizedGrass','StylizedGrass Desert']:
    mat = assets/'Material'/(name+'.mat')
    data = mat.read_text()
    if 'guid: 933532a4fcc9baf4fa0491de14d08ed7' not in data:
        sys.exit('Expected URP Lit material '+name)
    preserve(mat)
    # URP's material importer re-derives keywords from these properties on reload.
    data = re.sub(r'(?m)^  - _ALPHATEST_ON\n','',data)
    data = re.sub(r'(?m)^  m_ValidKeywords:(?: \[\])?$', '  m_ValidKeywords:\n  - _ALPHATEST_ON',data)
    data = re.sub(r'(?m)^  m_CustomRenderQueue: .*','  m_CustomRenderQueue: 2450',data)
    data = data.replace('  stringTagMap: {}','  stringTagMap:\n    RenderType: TransparentCutout')
    data = re.sub(r'(?m)^    RenderType: .*','    RenderType: TransparentCutout',data)
    for prop,value in [('_AlphaClip','1'),('_Cull','0'),('_Cutoff','0.32')]:
        data,n = re.subn(r'(?m)^(    - '+prop+r': ).*',r'\g<1>'+value,data)
        if not n:
            if '    m_Floats:\n' not in data: sys.exit('Unexpected float properties '+name)
            data=data.replace('    m_Floats:\n', '    m_Floats:\n    - '+prop+': '+value+'\n',1)
    mat.write_text(data)
for profile in (assets/'MonoBehaviour').glob('URP_[0-3]*.asset'):
    preserve(profile)
    text = profile.read_text()
    text = re.sub(r'(?m)^  m_MSAA: \d+', '  m_MSAA: 2',text)
    text = re.sub(r'(?m)^  m_AdditionalLightShadowsSupported: \d+', '  m_AdditionalLightShadowsSupported: 0',text)
    text = re.sub(r'(?m)^  m_ShadowDistance: .*','  m_ShadowDistance: 40',text)
    text = re.sub(r'(?m)^  m_MainLightShadowmapResolution: .*','  m_MainLightShadowmapResolution: 1024',text)
    profile.write_text(text)
