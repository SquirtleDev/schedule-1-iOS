"""Recover original floating point tree transforms and stage mobile lighting."""
import math, struct, sys, re, shutil
from pathlib import Path
import UnityPy

source, *projects = map(Path,sys.argv[1:])
maps = {}
for obj in UnityPy.load(str(source/'resources.assets')).objects:
    if obj.type.name != 'Texture2D' or obj.peek_name() not in ('TreeInstanceData_Pos','TreeInstanceData_Rot'):
        continue
    tex=obj.read()
    if tex.m_TextureFormat != 20 or tex.m_Width!=64 or tex.m_Height!=64:
        raise ValueError(tex.m_Name)
    maps[tex.m_Name.split('_')[-1]]=list(struct.iter_unpack('<4f',tex.get_image_data()))
records = bytearray()
for p,r in zip(maps['Pos'],maps['Rot'],strict=True):
    if p[3]<0.1: continue
    if not all(map(math.isfinite,p+r)) or abs(sum(x*x for x in r)-1)>0.001:
        raise ValueError((p,r))
    records.extend(struct.pack('<8f',*p,*r))
if len(records)!=2604*32: raise ValueError(len(records))
for project in projects:
    if (project/'Temp/UnityLockfile').exists(): sys.exit('Close Unity first')
    assets=project/'Assets'
    out=assets/'Resources/instancing/PineTransforms.bytes'
    out.write_bytes(records)
    for name in ['WorldForwardCamera.cs','WorldForest.cs']:
        shutil.copy2(Path(__file__).with_name(name),assets)
    profiles=list((assets/'MonoBehaviour').glob('URP_[0-3]*.asset'))
    if len(profiles)!=4: raise ValueError(profiles)
    for path in profiles:
        data=path.read_text()
        for key,value in dict(ShadowDistance=115,MainLightShadowmapResolution=2048,
                              AdditionalLightShadowsSupported=1,AdditionalLightsShadowmapResolution=1024,
                              SoftShadowsSupported=1).items():
            data,n=re.subn('(?m)^  m_'+key+': .*','  m_'+key+': '+str(value),data)
            if n!=1: raise ValueError((path,key))
        path.write_text(data)
    print(out,len(records)//32)
    shader=assets/'DevicePines.shader'
    guid='c222565b91844aa7b369e868066ecf5f'
    mat=assets/'Material/InstancedBillboard.mat'
    text=mat.read_text()
    if '71b3204b5bb312c47ba59d7dce9470f9' not in text or 'm_EnableInstancingVariants: 1' not in text:
        raise ValueError(mat)
    shutil.copy2(Path(__file__).with_name(shader.name),shader)
    shader.with_suffix('.shader.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\n')
    text=text.replace('guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3','guid: '+guid+', type: 3')
    if guid not in text: raise ValueError(mat)
    mat.write_text(text)
