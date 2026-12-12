"""Supply shared scene dependencies missing from the archived tutorial."""
from pathlib import Path
import re
import shutil
import sys
import tempfile

project=Path(sys.argv[1]).resolve()
if (project/'Temp/UnityLockfile').exists(): sys.exit('Close Unity first')
assets=project/'Assets'
scenes=assets/'Scenes'
path=scenes/'Tutorial.unity'
data=path.read_bytes()
main=(scenes/'Main.unity').read_bytes()
main=main[main.index(b'--- !u!114 &549606\n'):]
main=main[:main.index(b'--- !u!',25)]
backup=Path(tempfile.mkdtemp(prefix='tutorial-data.',dir=project.parent))
inventory=re.findall(rb'(?m)^  - Name: (Inventory_\w+)$',main)
for name in (*inventory,b'IsServer',b'IsDemo',b'LifetimeEarnings',b'HighestValueProduct',b'MapAppOpen'):
    pattern=rb'(?m)^  - Name: '+name+rb'\n    Type: .*\n    InitialValue: .*\n    Persistent: .*\n    Mode: .*\n'
    entries=re.findall(pattern,main)
    if len(entries)!=1: raise ValueError(name)
    if b"  - Name: "+name+b"\n" in data: continue
    start=data.index(b'  Creators:\n',data.index(b'--- !u!114 &85155\n'))+len(b'  Creators:\n')
    data=data[:start]+entries[0]+data[start:]
# The menu persistence singleton outlives scene changes and destroys its duplicate
# host. Keep the existing tutorial save manager on the local variables host.
manager=b'--- !u!114 &72414\n'
start=data.index(manager)
stop=data.index(b'--- !u!',start+len(manager))
component=data[start:stop]
if b'fileID: 1073277258,' not in component: raise ValueError('Check tutorial save manager')
if b'm_GameObject: {fileID: 6724}' in component:
    data=data[:start]+component.replace(b'fileID: 6724',b'fileID: 622')+data[stop:]
    link=b'  - component: {fileID: 72414}\n'
    if data.count(link)!=1: raise ValueError('Check manager link')
    data=data.replace(link,b'')
    pos=data.index(b'  - component: {fileID: 72247}\n',data.index(b'--- !u!1 &622\n'))
    data=data[:pos]+link+data[pos:]
elif b'm_GameObject: {fileID: 622}' not in component: raise ValueError('Check tutorial host')
if data!=path.read_bytes():
    shutil.copy2(path,backup/path.name)
    path.write_bytes(data)
print('Verified tutorial variables and save manager')
shutil.copy2(Path(__file__).with_name('TutorialStart.cs'),assets/'TutorialStart.cs')
