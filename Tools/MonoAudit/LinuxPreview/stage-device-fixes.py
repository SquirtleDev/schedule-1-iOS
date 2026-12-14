"""Install recovered game UI, texture settings and URP material bindings in a staged project."""
from pathlib import Path
import re
import shutil
import sys
import tempfile

project = Path(sys.argv[1]).resolve()
assets = project/'Assets'
here = Path(__file__).parent
if (project/'Temp/UnityLockfile').exists() or not (assets/'Plugins/TutorialStorage.dll').exists():
    sys.exit('Close the staged project and run patch-tutorial-storage.sh first')
backup = Path(tempfile.mkdtemp(prefix='device-repairs.', dir=project.parent))
print('Backup',backup)
def write(path, data):
    if path.exists():
        if path.read_bytes()==data: return
        dest=backup/path.relative_to(project)
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(path,dest)
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(data)

def shader(name, guid, targets):
    path=assets/(name+'.shader')
    write(path,(here/path.name).read_bytes())
    meta=path.with_suffix('.shader.meta')
    if not meta.exists(): write(meta,('fileFormatVersion: 2\nguid: '+guid+'\n').encode())
    assert guid in meta.read_text()
    for target in targets:
        p=assets/target
        s=p.read_text()
        s,count=re.subn('(?m)^  m_Shader: .*','  m_Shader: {fileID: 4800000, guid: '+guid+', type: 3}',s)
        assert count==1
        if name=='DeviceAvatar':
            s=re.sub('(?ms)^  m_ValidKeywords:.*?^  m_InvalidKeywords:', '  m_ValidKeywords: []\n  m_InvalidKeywords:',s)
            s=s.replace('m_CustomRenderQueue: 3000','m_CustomRenderQueue: 2000').replace('RenderType: Transparent','RenderType: Opaque')
            s=s.replace("disabledShaderPasses:\n  - DepthOnly\n  - SHADOWCASTER","disabledShaderPasses: []")
            s=s.replace('_AlphaClip: 1','_AlphaClip: 0').replace('_Surface: 1','_Surface: 0').replace('_Cutoff: 2.63','_Cutoff: 0.5')
        write(p,s.encode())

shader('DeviceAvatar','68b786b6224648af9e57f7a470501ed4',['Material/Avatar.mat'])
shader('DeviceLiquid','b3451e04bcd44162907c50caf741d4f1',
       ['Material/LiquidVolumeDefaultNoFlask.mat']+list(Path('Resources/materials')/p.name for p in (assets/'Resources/materials').glob('LiquidVolume*.mat')))
water=assets/'Resources/pots/cheapplasticpot/materials/Waterlogged material.mat'
write(water,re.sub('(?m)^  m_Shader: .*','  m_Shader: {fileID: 4800000, guid: 780ee254a11e46269e4e6f9d1c704096, type: 3}',water.read_text()).encode())
ui=assets/'Resources/DeviceUI'
sprites={re.search('guid: (\\w+)',p.read_text())[1]:p.with_suffix('') for p in (assets/'Sprite').glob('Input_*.asset.meta')}
textures={'Extended logo with shadow','S1 Logo Whiteout'}
for name in textures:
    write(ui/(name+'.asset'),(assets/'Sprite'/(name+'.asset')).read_bytes())
for platform in ('Xbox','PlayStation'):
    for path in (assets/'Resources/inputdata/promptbindings'/platform.lower()).glob('*_Button_*.asset'):
        sprite=sprites[re.search('  Sprite: .*guid: (\\w+)',path.read_text())[1]]
        write(ui/(platform+'_'+path.name.split('_Button_')[1]),sprite.read_bytes())
        textures.add(sprite.stem.split('_Spritesheet')[0]+'_Spritesheet')
for path in (assets/'Texture2D').glob('*.png.meta'):
    if path.name[:-9] in textures or re.search('atlas|caravan|camper|motorhome|vehicle|van body|building|desert',path.name,re.I):
        data=path.read_text().replace('ignoreMipmapLimit: 0','ignoreMipmapLimit: 1').replace('aniso: 1\n','aniso: 4\n')
        write(path,data.encode())
for name in ('WorldForwardCamera.cs','WorldTouchPad.cs','DeviceMenu.cs'):
    write(assets/name,(here/name).read_bytes())
for name in ('DeviceSky.shader','DeviceMist.shader','TutorialStart.cs','WorldIOSBuild.cs'):
    folder={'DeviceSky.shader':'Shader','DeviceMist.shader':'Resources','WorldIOSBuild.cs':'Editor'}.get(name,'')
    if name!='WorldIOSBuild.cs' or (assets/'Editor'/name).exists():
        write(assets/folder/name,(here/name).read_bytes())
# Keep the original variable types and persistence flags for callbacks shared with Main.
scene=assets/'Scenes/Tutorial.unity'
data=scene.read_bytes()
anchor=b'  - Name: Active_Contract_Count\n'
for key in (b'Cash_Balance',b'Total_Money',b'NearBungalow',b'SownSeedsCount',b'WateredPotsCount',b'SuccessfulSampleCount'):
    if b'  - Name: '+key+b'\n' in data: continue
    with (assets/'Scenes/Main.unity').open('rb') as main:
        for line in main:
            if line==b'  - Name: '+key+b'\n':
                block=line+b''.join(next(main) for _ in range(4))
                assert b'Persistent:' in block and data.count(anchor)==1
                data=data.replace(anchor,block+anchor)
                break
        else: raise ValueError(key)
write(scene,data)
quality=project/'ProjectSettings/QualitySettings.asset'
if (assets/'Plugins/iOS/ScheduleDocumentPicker.mm').exists():
    player=project/'ProjectSettings/ProjectSettings.asset'
    write(player,player.read_bytes().replace(b'appleEnableProMotion: 0',b'appleEnableProMotion: 1').replace(b'gpuSkinning: 1',b'gpuSkinning: 0'))
    write(assets/'Plugins/iOS/DeviceLight.mm',(here/'DeviceLight.mm').read_bytes())

# The face is a transparent overlay on top of the opaque body mesh.
shader('DeviceFace','fff738c00b4f4c77816c54a63cd1a47a',['Material/Face.mat'])
# VLB creates hidden meshes from the config, not the renderer materials
# serialized in the scenes. Point both quality levels at the mobile pass.
beam='8bcf8c3688504d3e8523d7110feb61a2'
shader('DeviceBeam',beam,['Material/VLBDummyMaterialSD.mat','Material/VLBDummyMaterialHD.mat'])
config=assets/'Resources/VLBConfigOverride.asset'
text,n=re.subn(r'(?m)^(  _BeamShader(?:HD)?: ).*',r'\g<1>{fileID: 4800000, guid: '+beam+', type: 3}',config.read_text())
assert n==2
write(config,text.encode())
write(assets/'DeviceSettings.cs',(here/'DeviceSettings.cs').read_bytes())
write(ui/'TouchReference.bytes',(here/'TouchReference.png').read_bytes())
for name in ['MenuTitle','discord','twitter','reddit','gear_icon']:
    write(ui/(name+'.png'),(assets/'Texture2D'/(name+'.png')).read_bytes())
for name in ['Wheat','Shrub','Shrub No wind']:
    mat=assets/'Material'/(name+'.mat')
    s=mat.read_text()
    s=re.sub(r'(?m)^  - _ALPHATEST_ON\n','',s)
    s=re.sub(r'(?m)^  m_ValidKeywords:(?: \[\])?$', '  m_ValidKeywords:\n  - _ALPHATEST_ON',s)
    s=re.sub(r'(?m)^  m_CustomRenderQueue: .*','  m_CustomRenderQueue: 2450',s)
    s=s.replace('  stringTagMap: {}','  stringTagMap:\n    RenderType: TransparentCutout').replace('RenderType: Opaque','RenderType: TransparentCutout')
    for prop,value in [('_AlphaClip','1'),('_Cull','0'),('_Cutoff','0.37')]:
        s=re.sub(r'(?m)^(    - '+prop+': ).*',r'\g<1>'+value,s)
    write(mat,s.encode())

# Unity resolves object arguments by assembly-qualified name before binding
# persistent listeners. The recovered conversation and call classes live in Game.
for name in ['Tutorial','Main','Menu']:
    path=assets/'Scenes'/(name+'.unity')
    s=path.read_bytes()
    for typ in [b'ScheduleOne.Dialogue.Conversation',b'ScheduleOne.ScriptableObjects.PhoneCallData']:
        prefix=b'm_ObjectArgumentAssemblyTypeName: '+typ+b', '
        s=s.replace(prefix+b'Assembly-CSharp',prefix+b'ScheduleOne.Game')
    write(path,s)
# Runtime changes made before Play are lost when Unity reloads the scene.
# Set all Linux test tiers before launching the software renderer.
ios=(assets/'Plugins/iOS/DeviceLight.mm').exists()
limit=b'0' if ios else b'3'
write(quality,re.sub(rb'globalTextureMipmapLimit: [0-9]+',b'globalTextureMipmapLimit: '+limit,quality.read_bytes()))
# Keep native source resolution in the build. Stream mip levels by projected
# screen size instead of forcing the entire world into memory at full detail.
import struct
for path in (assets/'Texture2D').glob('*.png'):
    with path.open('rb') as f:
        header=f.read(24)
    if header[:4]!=b'\x89PNG' or max(struct.unpack('>II',header[16:]))<1024: continue
    meta=path.with_suffix('.png.meta')
    text=meta.read_bytes()
    # Repair existing staged imports as well as future exports. Interior
    # maps had a separate 512 cap in both default and platform settings.
    native=min(16384,1 << (max(struct.unpack('>II',header[16:]))-1).bit_length())
    text=re.sub(rb'maxTextureSize: (\d+)',lambda m:b'maxTextureSize: '+str(max(native,int(m[1]))).encode(),text)
    if b'enableMipMap: 1' not in text:
        write(meta,text)
        continue
    text=text.replace(b'streamingMipmaps: 0',b'streamingMipmaps: 1')
    if path.stem.startswith(('rv_','bungalow_')):
        text=text.replace(b'streamingMipmapsPriority: 0',b'streamingMipmapsPriority: 3')
        text=text.replace(b'ignoreMipmapLimit: 0',b'ignoreMipmapLimit: 1')
    if ios and b'buildTarget: iPhone' not in text:
        # The RV and bungalow retain ASTC 4x4. Stream other world maps at
        # native resolution with ASTC 6x6 to bound graphics memory on iPhone.
        block=re.search(rb'  - serializedVersion: 3\n    buildTarget: DefaultTexturePlatform\n(?:    [^\n]+\n)+',text)
        if block and not path.stem.startswith(('rv_','bungalow_')):
            iphone=block[0].replace(b'DefaultTexturePlatform',b'iPhone').replace(b'overridden: 0',b'overridden: 1')
            iphone=re.sub(rb'textureFormat: -?\d+',b'textureFormat: 50',iphone)
            text=text[:block.end()]+iphone+text[block.end():]
    write(meta,text)
q=re.sub(rb'streamingMipmapsMemoryBudget: \d+',b'streamingMipmapsMemoryBudget: 256',quality.read_bytes())
q=re.sub(rb'streamingMipmapsMaxLevelReduction: \d+',b'streamingMipmapsMaxLevelReduction: 4',q)
write(quality,q)

# Allow bursts of footsteps and interaction sounds to overlap during town startup.
pool=assets/'MonoBehaviour/DefaultSFXSettings.asset'
key=b'  AudioSourcePoolSize:\n    Override: 1\n    Value: '
write(pool,pool.read_bytes().replace(key+b'20\n',key+b'40\n'))
# The tutorial's junk cans contain two LOD groups for the same objects.
# Keep the child group, which also owns the can body and all lower LODs.
def fix_cans(data):
    groups={}
    bodies={}
    for m in re.finditer(rb'(?ms)^--- !u!205 &(-?\d+)\nLODGroup:\n.*?(?=^--- |\Z)',data):
        owner=re.search(rb'  m_GameObject: {fileID: (-?\d+)}',m[0])[1]
        groups[owner]=set(re.findall(rb'renderer: {fileID: (-?\d+)}',m[0]))
        bodies[owner]=m[0]
    wrappers=set()
    cans=set()
    for m in re.finditer(rb'(?ms)^--- !u!1 &(-?\d+)\nGameObject:\n.*?(?=^--- |\Z)',data):
        if b'  m_Name: Can_Cuke_Junk\n' in m[0]: wrappers.add(m[1])
        if b'  m_Name: can\n' in m[0]: cans.add(m[1])
    changes={}
    for k in wrappers & groups.keys():
        refs=groups[k]
        if len(refs)==2 and any(refs < groups[c] for c in cans & groups.keys()):
            old=bodies[k]
            new=re.sub(rb'    renderers:\n(?:    - renderer: [^\n]*\n)+',b'    renderers: []\n',old)
            changes[old]=new.replace(b'  m_Enabled: 1\n',b'  m_Enabled: 0\n')
    print("Removed duplicate renderer assignments from",len(changes),"can groups")
    return re.sub(rb'(?ms)^--- !u!205 &-?\d+\nLODGroup:\n.*?(?=^--- |\Z)',lambda m:changes.get(m[0],m[0]),data)

def stage_mobile_scene_data():
    scene=assets/'Scenes/Tutorial.unity'
    write(scene,fix_cans(scene.read_bytes()))
    # Cold scene activation can stall the local client on the editor's software renderer.
    menu=assets/'Scenes/Menu.unity'
    prefix=b'  _clientAddress: localhost\n  _timeout: '
    write(menu,menu.read_bytes().replace(prefix+b'15\n',prefix+b'90\n'))
    # Complete the missing prompt schemes using the inputs already handled
    # by VehicleCamera and Tap. Keep the existing bindings and action IDs.
    bindings=assets/'MonoBehaviour/Controls.asset'
    text=bindings.read_text()
    for action,path,scheme,uid in (
        ('VehicleMoveCamera','<Gamepad>/rightStick','Gamepad','0ba8a053-cb0e-49af-8f63-f883ba702ba1'),
        ('FillContainer','<Mouse>/leftButton','Keyboard and Mouse','92912e36-2ec6-4f66-b059-a6feed1806da')):
        if uid in text: continue
        target='      m_Action: '+action+'\n      m_Flags: 0\n'
        if text.count(target)!=1: raise ValueError(action)
        text=text.replace(target,target+f"""    - m_Name:
      m_Id: {uid}
      m_Path: '{path}'
      m_Interactions:
      m_Processors:
      m_Groups: ;{scheme}
"""+target)
    write(bindings,text.encode())
stage_mobile_scene_data()
