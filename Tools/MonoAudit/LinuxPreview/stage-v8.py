"""Apply the 0.4.7.8 overlay to a closed, previously staged private project."""
import re
import sys
from pathlib import Path

root, artwork = map(Path, sys.argv[1:])
assets = root/'Assets'
here = Path(__file__).parent
assert (assets/'Plugins/ScheduleOne.Game.dll').exists()
assert not (root/'Temp/UnityLockfile').exists()
ios = (assets/'Plugins/iOS/DeviceLight.mm').exists()

def write(path, data):
    if not path.exists() or path.read_bytes()!=data:
        path.write_bytes(data)

for name in ['DeviceMenu.cs','LanSession.cs','LanAuthenticator.cs','LanMenu.cs','DeviceDashboard.cs','DeviceSettings.cs','DeviceFeedback.cs',
             'WorldTouchPad.cs','ControlEditor.cs','WorldLoading.cs','RoadDust.cs','WorldForwardCamera.cs','DeviceAgent.cs',
             'Resources/DeviceMist.shader','Shader/DeviceSky.shader','DeviceAvatar.shader','DeviceFace.shader','WorldForest.cs','DeviceTarget.shader',
             'Editor/DeviceMasks.cs'] + (['DeviceLifetime.cs','Editor/WorldScenePreparation.cs','Editor/WorldIOSBuild.cs','Plugins/iOS/DeviceLight.mm'] if ios else []):
    write(assets/name,(here/Path(name).name).read_bytes())
for name,key in dict(Header8='ee3dac1a',Controls11='53013701').items():
    source=artwork/(name+'.png')
    if not source.exists():
        source,=artwork.glob('*-'+key+'-*.png')
    write(assets/'Resources/DeviceUI'/(name+'.bytes'),source.read_bytes())
settings=root/'ProjectSettings/ProjectSettings.asset'
write(settings,re.sub(rb'(?m)^  bundleVersion: .*',b'  bundleVersion: 0.4.7.8',settings.read_bytes()))
guid=b'91479e461e67485fbd868b098f36ed46'
write(assets/'DeviceTarget.shader.meta',b'fileFormatVersion: 2\nguid: '+guid+b'\n')
marker=assets/'Material/pot target mat.mat'
write(marker,re.sub(rb'(?m)^  m_Shader: .*',b'  m_Shader: {fileID: 4800000, guid: '+guid+b', type: 3}',marker.read_bytes()).replace(b'm_CustomRenderQueue: 3000',b'm_CustomRenderQueue: 3100'))
shader=assets/'TextMesh Pro/Shaders/TMP_SDF.shader.meta'
sdf=re.search(rb'guid: (\w+)',shader.read_bytes())[1]
for material in (assets/'Material').glob('*.mat'):
    data=material.read_bytes()
    if b'a8cbe54524fa21247808cbf026f5cf02' in data:
        write(material,re.sub(rb'(?m)^  m_Shader: .*',b'  m_Shader: {fileID: 4800000, guid: '+sdf+b', type: 3}',data))
# In URP a diffuse alpha channel overrides the terrain layer's smoothness.
# These four opaque RGB maps have a constant white alpha in the private source.
for name in ('sand_redder','sand_redder dark','Gravel_Albedo','T_ground_03_BC'):
    path=assets/'Texture2D'/(name+'.png.meta')
    write(path,path.read_bytes().replace(b'alphaUsage: 1',b'alphaUsage: 0'))
rock=assets/'TerrainLayer/Rocky sand.terrainlayer'
write(rock,rock.read_bytes().replace(b'm_Metallic: 0.11',b'm_Metallic: 0'))
sand=assets/'Material/sandy world base.mat'
data=sand.read_bytes().replace(b'_EnvironmentReflections: 1',b'_EnvironmentReflections: 0').replace(b'_SpecularHighlights: 1',b'_SpecularHighlights: 0')
write(sand,data.replace(b'm_ValidKeywords: []',b'm_ValidKeywords:\n  - _ENVIRONMENTREFLECTIONS_OFF\n  - _SPECULARHIGHLIGHTS_OFF'))
if ios:
    for meta in (assets/'Texture2D').glob('*.png.meta'):
        data=meta.read_bytes()
        if b'enableMipMap: 1' in data:
            data=data.replace(b'ignoreMipmapLimit: 1',b'ignoreMipmapLimit: 0')
            if meta.name in ('rv_Main_AlbedoTransparency.png.meta','rv_Interior_AlbedoTransparency.png.meta','bungalow_exterior_Base_Color.png.meta'):
                data=data.replace(b'streamingMipmaps: 1',b'streamingMipmaps: 0')
            write(meta,data)
guid=b'f307ed6223f74c20afbc0057d267c523'
write(assets/'DeviceCoverage.shader',(here/'DeviceCoverage.shader').read_bytes())
write(assets/'DeviceCoverage.shader.meta',b'fileFormatVersion: 2\nguid: '+guid+b'\n')
for shape in ('round','square'):
    path=assets/'Resources/pots/cheapplasticpot/materials'/f'soil cover ({shape}).mat'
    data=re.sub(rb'(?m)^  m_Shader: .*',b'  m_Shader: {fileID: 4800000, guid: '+guid+b', type: 3}',path.read_bytes())
    if b'_Round:' not in data:
        data=re.sub(rb'(?m)^(    (?:- |  ))_Transparency:',lambda m:m[1]+b'_Round: '+(b'1' if shape=='round' else b'0')+b'\n'+m[0],data)
    assert b'_Round:' in data
    write(path,data)
menu=assets/'Scenes/Menu.unity'
data=menu.read_bytes()
write(menu,re.sub(rb'(?m)^  CustomLink: https://trello\.com/[^\r\n]+',b'  CustomLink: https://cash.app/$Squirtletugs',data))
