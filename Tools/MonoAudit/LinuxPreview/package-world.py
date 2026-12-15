"""Check and package a private device export for local transfer to a Mac."""
from pathlib import Path
import hashlib
import json
import plistlib
import re
import sys
import zipfile
from check_export_textures import verify as verify_textures

src, archive = map(Path, sys.argv[1:])
root = src/'Xcode'
def require(condition, message):
    if not condition:
        sys.exit(message)

require('WORLD Xcode project exported' in (src/'editor.log').read_text(errors='replace'), 'Missing successful Unity export')
verify_textures(root/'Data')
pbx = (root/'Unity-iPhone.xcodeproj/project.pbxproj').read_text()
for expected in ['ScheduleDocumentPicker.mm in Sources','UniformTypeIdentifiers.framework in Frameworks',
                 'ARCHS = arm64;', 'SDKROOT = iphoneos;', 'IPHONEOS_DEPLOYMENT_TARGET = 16.0;']:
    require(expected in pbx,'Missing Xcode setting '+expected)
for name in ['Data/level0','Data/level1','Data/level2','Data/Managed/Metadata/global-metadata.dat',
             'Data/Raw/TutorialMedia/pickup.mp4','Data/Raw/TutorialMedia/search.mp4',
             'Libraries/Plugins/iOS/ScheduleDocumentPicker.mm','Libraries/libiPhone-lib.a',
             'Unity-iPhone.xcodeproj/xcshareddata/xcschemes/Unity-iPhone.xcscheme',
             'Il2CppOutputProject/Source/il2cppOutput/ScheduleOne.Game.cpp']:
    require((root/name).stat().st_size>0, 'Empty file '+name)
for folder,count in [('DefaultSave',40),('DefaultTutorialSave',31)]:
    files=list((root/'Data/Raw'/folder).rglob('*.json'))
    require(len(files)==count,'Missing save data in '+folder)
    for path in files:
        json.loads(path.read_text(encoding='utf-8-sig'))
cpp=root/'Il2CppOutputProject/Source/il2cppOutput'
require(any(b"WorldForest_LateUpdate_m" in p.read_bytes() for p in cpp.glob("Assembly-CSharp*.cpp")), "Missing tree renderer")
for symbol in (b"DeviceDashboard_OnGUI_m",b"DeviceFeedback_Update_m",b"DeviceEffects_LateUpdate_m",b"DeviceAgent_TryBind_m",b"TutorialStart_Update_m"):
    require(any(symbol in p.read_bytes() for p in cpp.glob("Assembly-CSharp*.cpp")), "Missing runtime code "+symbol.decode())
entry=(cpp/'ScheduleOne.Game.cpp').read_bytes()
require(b'SteamManager_Awake_m' in entry, 'No game startup code')
for path in cpp.glob('ScheduleOne.Game*.cpp'):
    data=path.read_bytes()
    for symbol in (b'SteamAPI_RestartAppIfNecessary_m',b'SteamAPI_Init_m',b'SteamApps_BIsSubscribed_m',
                   b'SteamUtils_ShowGamepadTextInput_m'):
        require(symbol not in data, 'Unexpected platform dependency '+symbol.decode())
require(any(b'DeviceKeyboard_Open_m' in p.read_bytes() for p in cpp.glob('PrivateWorld.Keyboard*.cpp')),
        'Missing device keyboard implementation')
log=(src/'editor.log').read_text(errors='replace')
for shader in ['Custom/ScheduleOneSky','Custom/DeviceClouds','Custom/DeviceOcean','Custom/DevicePines','Custom/DeviceMist','Custom/DeviceParticles','Device/Avatar','Device/Face','Device/Beam','Device/Liquid','Device/WateringTarget','Device/SoilCoverage']:
    require(f"Shader error in '{shader}'" not in log, 'Shader compilation failed for '+shader)
    require(f'Shader warning in \'{shader}\'' not in log, 'Check shader warnings for '+shader)
    require(re.search(r'Serialized binary data for shader '+re.escape(shader)+
                      r' in [^\n]+\n\s+metal \(total internal programs: [1-9]',log),
            'Missing compiled Metal programs for '+shader)
info=plistlib.loads((root/'Info.plist').read_bytes())
require(info['CFBundleVersion']=='10' and info['CFBundleShortVersionString']=='0.4.7.7' and info.get('UIFileSharingEnabled') and info.get('LSSupportsOpeningDocumentsInPlace'),'Check build number and Documents access')
require(info.get('CADisableMinimumFrameDurationOnPhone'), 'Missing high refresh support')
catalog, = root.rglob('*.appiconset/Contents.json')
images=json.loads(catalog.read_text())['images']
require(any(x['idiom']=='ios-marketing' for x in images), 'Missing marketing icon')
for icon in images:
    width=round(float(icon['size'].split('x')[0])*int(icon['scale'][:-1]))
    header=(catalog.parent/icon['filename']).read_bytes()[:26]
    require(header[16:24]==width.to_bytes(4,'big')*2 and header[25]==2, 'Check app icon '+icon['filename'])
require(set(info['UISupportedInterfaceOrientations'])=={'UIInterfaceOrientationLandscapeLeft','UIInterfaceOrientationLandscapeRight'},'Landscape settings not applied')
runtime=(root/'Data/RuntimeInitializeOnLoads.json').read_text()
for type_name in ['WorldForwardCamera','WorldTouchPad','DeviceMenu','DeviceSettings']:
    require(type_name in runtime,'Missing startup registration '+type_name)
require(not archive.exists(), 'Choose a new private archive name')
temp=archive.with_suffix('.partial')
with zipfile.ZipFile(temp,'x',zipfile.ZIP_DEFLATED,compresslevel=1) as output:
    for path in sorted(root.rglob('*')):
        if any('_DoNotShip' in component for component in path.parts): continue
        require(not path.is_symlink() and path.suffix not in {'.ulf','.p12','.mobileprovision'}, 'Unexpected private file '+path.name)
        output.write(path,path.relative_to(src))
    output.write(Path(__file__).with_name('check-iphone-build.sh'),'check-iphone-build.sh')
    output.write(Path(__file__).with_name('DEVICE.txt'),'README.txt')
with zipfile.ZipFile(temp) as z:
    require(z.testzip() is None,'Archive CRC check failed')
with temp.open('rb') as stream:
    digest=hashlib.file_digest(stream,'sha256').hexdigest()
temp.rename(archive)
archive.with_suffix('.zip.sha256').write_text(f'{digest}  {archive.name}\n')
print(f'Verified {archive.name} ({archive.stat().st_size:,} bytes) {digest}')
