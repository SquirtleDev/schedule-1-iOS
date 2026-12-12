"""Rebind legacy UnityEngine.UI.Image animation curves to the installed UGUI source."""
from pathlib import Path
import re
import shutil
import sys
import tempfile

project=Path(sys.argv[1]).resolve()
if (project/'Temp/UnityLockfile').exists(): sys.exit('Close Unity first')
images=list((project/'Library/PackageCache').glob('com.unity.ugui@*/**/Image.cs.meta'))
if len(images)!=1: raise ValueError(images)
guid=re.search(rb'^guid: (\w+)',images[0].read_bytes(),re.M)[1]
if guid!=b'fe87c0e1cc204ed48ad3b37840f39efc': raise ValueError(images[0])
# -765806418 is the signed little-endian first word of MD4("s\0\0\0UnityEngine.UIImage").
old=b'script: {fileID: -765806418, guid: d3e719b59ab71ba3f6b398058c866280, type: 3}'
new=b'script: {fileID: 11500000, guid: '+guid+b', type: 3}'
backup=Path(tempfile.mkdtemp(prefix='curves.',dir=project.parent))
for path in (project/'Assets/AnimationClip').glob('*.anim'):
    data=path.read_bytes()
    if old in data:
        print(path.name,data.count(old))
        shutil.copy2(path,backup/path.name)
        path.write_bytes(data.replace(old,new))
