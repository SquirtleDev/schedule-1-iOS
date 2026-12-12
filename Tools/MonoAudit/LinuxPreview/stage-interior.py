"""Preserve the recovered RV textures at close range and use a luminous LED face."""
import re
import shutil
import sys
import tempfile
from pathlib import Path

assets=Path(sys.argv[1]).resolve()/'Assets'
if (assets.parent/'Temp/UnityLockfile').exists(): sys.exit('Close Unity first')
backup=Path(tempfile.mkdtemp(prefix='interior.',dir=assets.parent.parent))
print('Interior backup',backup)
def write(path,text):
    if path.exists():
        if text==path.read_text(): return
        dest=backup/path.relative_to(assets)
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(path,dest)
    path.write_text(text)

def field(text,key,value):
    text,n=re.subn(r'(?m)^([ \t]*(?:- )?'+re.escape(key)+r': ).*$',lambda m:m[1]+str(value),text)
    if not n: raise ValueError(key)
    return text

for old in ("WorldWindow.cs","Resources/DeviceGlow.shader","Resources/DeviceEmitter.shader","Resources/DeviceWindow.shader"):
    for suffix in ("",".meta"):
        p=assets/(old+suffix)
        if p.exists(): shutil.move(p,backup/p.name)
guid="8d2bb70cbf9db8d4da26e15b26e74248"
led=assets/"Resources/lights/ledlight/materials/ledlight_light_on.mat"
s=led.read_text()
if '_EMISSION' not in s: raise ValueError(led)
s=field(s,'m_Shader','{fileID: 4800000, guid: '+guid+', type: 3}')
s=field(s,'_EmissionColor','{r: 2.7174556, g: 0.19410396, b: 12.357952, a: 1}')
write(led,s)
for name in ['fluro_on_mat','rv_Sink mat','rv_Benchtop mat']:
    p=assets/'Material'/(name+'.mat')
    s=p.read_text()
    if name.startswith('fluro'):
        s=field(s,'_EmissionColor','{r: 3.999248, g: 3.7898633, b: 3.0570168, a: 1}')
    else:
        s=field(s,'_Smoothness',.5)
    write(p,s)
for base in ('rv_Benchtop','rv_Cabinet','rv_Sink','rv_Interior','rv_Floor','rv_WindowTrim'):
    for path in (assets/'Texture2D').glob(base+'_*.png.meta'):
        s=field(path.read_text(),'ignoreMipmapLimit',1)
        s=field(s,'aniso',4)
        s=field(s,'maxTextureSize',512)
        write(path,s)
for name in ['WorldForwardCamera.cs']:
    write(assets/name,Path(__file__).with_name(name).read_text())
write(assets/'Resources/DeviceMist.shader',Path(__file__).with_name('DeviceMist.shader').read_text())

# Bridge the desktop diffuse slots to URP without replacing the original maps.
import UnityPy
game=Path(sys.argv[2])
wanted={'mansion_brownwood_mat':'wood_lighter','metal_mediumgrey_mat':'metal','metal_lightgrey_mat':'metal'}
rack=set(wanted)
for p in (assets/'Material').glob('*.mat'):
    s=p.read_text()
    if ('guid: 933532a4fcc9baf4fa0491de14d08ed7' in s and
        re.search(r'_DiffuseTexture:\s+m_Texture: {fileID: 2800000',s) and
        all(key+':' not in s or re.search(key+r':\s+m_Texture: {fileID: 0}',s) for key in ('_BaseMap','_MainTex'))):
        wanted.setdefault(p.stem,None)
found=set()
for file in ('resources.assets','sharedassets0.assets','sharedassets1.assets','sharedassets2.assets'):
    env=UnityPy.load(str(game/file))
    for obj in env.objects:
        if obj.type.name!='Material' or obj.peek_name() not in wanted: continue
        name=obj.peek_name()
        props=obj.read().m_SavedProperties
        colors=dict(props.m_Colors)
        c=colors['_Color']
        tint=f'{{r: {c.r}, g: {c.g}, b: {c.b}, a: {c.a}}}'
        scale=dict(props.m_Floats)['_Tiling']
        xy=colors.get('_Tiling2')
        sx,sy=(scale*xy.r,scale*xy.g) if xy else (scale,scale)
        p=assets/'Material'/(name+'.mat')
        s=p.read_text()
        block=re.search(r'_DiffuseTexture:\n((?: +m_.*\n){3})',s)[1]
        if name in rack:
            meta=assets/'Texture2D'/(wanted[name]+'.png.meta')
            guid=re.search(r'guid: (\w+)',meta.read_text())[1]
            if guid not in block: raise ValueError(p)
            write(meta,field(meta.read_text(),'ignoreMipmapLimit',1))
        block=field(block,'m_Scale',f'{{x: {sx}, y: {sy}}}')
        for key in ('_BaseMap','_MainTex'):
            s,n=re.subn('('+key+r':\n)(?: +m_.*\n){3}',lambda m:m[1]+block,s)
            if not n and key+':' not in s:
                s=s.replace('    m_TexEnvs:\n','    m_TexEnvs:\n    - '+key+':\n'+block,1)
            elif n!=1: raise ValueError(key)
        write(p,field(field(s,'_BaseColor',tint),'_Color',tint))
        if name in rack: print(name,wanted[name],tint)
        found.add(name)
    if found==wanted.keys(): break
if found!=wanted.keys(): raise ValueError(wanted.keys()-found)

print(len(found),'diffuse bindings verified')
scene=assets/'Scenes/Main.unity'
before=b'  - setunlocked stan_thompson\n'
after=b'  - setunlocked stan_carney\n'
data=scene.read_bytes()
if before in data:
    if data.count(before)!=1 or 'ID: stan_carney' not in (assets/'MonoBehaviour/Stan Carney.asset').read_text():
        raise ValueError('Check Stan NPC ID')
    shutil.copy2(scene,backup/scene.name)
    scene.write_bytes(data.replace(before,after))
elif after not in data: raise ValueError('Missing Stan command')
