"""Private project only. Retain the game's VFX parameter sheets, events and CPU spawners."""
import re,sys,shutil,tempfile
from pathlib import Path
project=Path(sys.argv[1]).resolve()
assets=project/'Assets'
if (project/'Temp/UnityLockfile').exists(): sys.exit('Close Unity first')
backup=Path(tempfile.mkdtemp(prefix='effects.',dir=project.parent))
print('Effects backup',backup)
def update(p,data):
    if data==p.read_bytes(): return
    dst=backup/p.relative_to(assets)
    dst.parent.mkdir(exist_ok=True,parents=True)
    if not dst.exists(): shutil.copy2(p,dst)
    p.write_bytes(data)
guid='98b8e3695a5a46afb5ba09deacb3bc05'
def attach_script(path,guid,vfx):
    s=path.read_bytes()
    if guid.encode() in s: return
    ids={}
    blocks=[]
    def agent(m):
        block=m[0]
        if not vfx and b'  m_Enabled: 1\n' not in block: return block
        owner=re.search(rb'm_GameObject: {fileID: ([-0-9]+)}',block)[1]
        if owner in ids: raise ValueError(path)
        cid=str(770640000000000000+int(vfx)*100000+len(ids)).encode()
        ids[owner]=cid
        blocks.append(b"""--- !u!114 &"""+cid+b"""
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: """+owner+b"""}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: """+guid.encode()+b""", type: 3}
  m_Name:
  m_EditorClassIdentifier:
""")
        return block if vfx else block.replace(b'  m_Enabled: 1\n',b'  m_Enabled: 0\n',1)
    kind=rb'2083052967 &[-0-9]+\nVisualEffect:' if vfx else rb'195 &[-0-9]+\nNavMeshAgent:'
    s=re.sub(rb'(?ms)^--- !u!'+kind+rb'\n.*?(?=^--- |\Z)',agent,s)
    if vfx and not blocks: return
    def attach(m):
        cid=ids.pop(m[1],None)
        if not cid: return m[0]
        return m[0]+b'  - component: {fileID: '+cid+b'}\n'
    s=re.sub(rb'(?m)^--- !u!1 &([-0-9]+)\nGameObject:\n(?:  [^\n]*\n){0,8}?  m_Component:\n  - component: [^\n]+\n',attach,s)
    if ids or not blocks: raise ValueError((path,len(ids)))
    print('Stage effects' if vfx else 'Stage agents',path.name,len(blocks))
    update(path,s.rstrip(b'\n')+b'\n'+b''.join(blocks))
for path in [assets/'Scenes/Main.unity',assets/'Scenes/Tutorial.unity',assets/'GameObject/SpecialCustomerNPC.prefab',assets/'GameObject/SpecialCustomerLeaderNPC.prefab']:
    attach_script(path,guid,False)
if '--agents-only' in sys.argv:
    shutil.copy2(Path(__file__).with_name('DeviceAgent.cs'),assets)
    sys.exit(0)
effectGuid='5615b22188034398ac519fba7014ce43'
for path in [assets/'Scenes/Main.unity',assets/'Scenes/Tutorial.unity',*assets.rglob('*.prefab')]:
    if b'VisualEffect:\n' in path.read_bytes(): attach_script(path,effectGuid,True)
(assets/'DeviceEffects.cs.meta').write_text('fileFormatVersion: 2\nguid: '+effectGuid+'\n')
for path in (assets/'VisualEffectAsset').glob('*.asset'):
    if path.stem not in {'Fire_Embers','Rain','LightningImpact','LightningStike','WeatherLightningClouds','Partygoers','Beerpong_Splash','Burnout','UmbrellaDrips'}: continue
    s=path.read_bytes()
    if b'  - type: 1\n    flags:' not in s: continue
    head,systems=s.split(b'\n  m_Systems:\n')
    systems,tail=systems.split(b'\n  m_RendererSettings:\n')
    cpu,gpu=systems.split(b'  - type: 1\n',1)
    if b'  - type: 0\n' in gpu or b'name: Spawn system' not in cpu: raise ValueError(path)
    head=re.sub(rb'(?ms)^    m_Buffers:\n.*?(?=^    m_CPUBuffers:)',b'    m_Buffers: []\n    m_TemporaryBuffers: []\n',head)
    update(path,head+b'\n  m_Systems:\n'+cpu+b'  m_RendererSettings:\n'+tail)
for path in (assets/'MonoBehaviour').glob('URP_[0-3]*.asset'):
    s=path.read_bytes()
    for key,v in [('AdditionalLightsRenderingMode',1),('AdditionalLightsPerObjectLimit',6)]:
        s=re.sub(b'(?m)^  m_'+key.encode()+b': .*',b'  m_'+key.encode()+b': '+str(v).encode(),s)
    update(path,s)
for name in ['DeviceAgent.cs','DeviceEffects.cs','WorldForwardCamera.cs']:
    shutil.copy2(Path(__file__).with_name(name),assets)
(assets/'DeviceAgent.cs.meta').write_text('fileFormatVersion: 2\nguid: '+guid+'\n')
for name in ['DeviceMist.shader','DeviceParticles.shader']:
    shutil.copy2(Path(__file__).with_name(name),assets/'Resources')
# The same four source cursors are used by the desktop preview and mouse input.
for path in (assets/'Texture2D').glob('Cursor*.png.meta'):
    s=path.read_bytes()
    for key,v in [(b'  textureType',7),(b'    textureCompression',0),(b'    textureFormat',4)]:
        s=re.sub(rb'(?m)^'+key+b': .*',key+b': '+str(v).encode(),s)
    update(path,s)
