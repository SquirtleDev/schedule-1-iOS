"""Disable only empty material draw calls on Main's navigation bake helpers."""
from pathlib import Path
import re,sys,tempfile,shutil

project=Path(sys.argv[1]).resolve()
if (project/'Temp/UnityLockfile').exists():
    sys.exit('Close the project first')
scene=project/'Assets/Scenes/Main.unity'
data=scene.read_bytes()
helper=b'  m_Name: Nav mesh cut (leave enabled during nav bake)\n'
ids=set()
for match in re.finditer(rb'(?m)^--- !u!1 &(\d+)\nGameObject:\n',data):
    if helper in data[match.end():data.index(b'\n--- !u!',match.end())]:
        ids.add(match[1])
mesh=b'guid: df0aab4107a9bf44b9bb1a145e2e67d5'
def owner(block):
    return block.partition(b'm_GameObject: {fileID: ')[2].partition(b'}')[0]
combined=set()
for match in re.finditer(rb'(?m)^--- !u!33 &\d+\nMeshFilter:\n',data):
    block=data[match.end():data.index(b'\n--- !u!',match.end())]
    if mesh in block: combined.add(owner(block))
targets=[]
helpers=ids.intersection(combined)
for match in re.finditer(rb'(?m)^--- !u!23 &\d+\nMeshRenderer:\n',data):
    block=data[match.end():data.index(b'\n--- !u!',match.end())]
    if owner(block) not in helpers: continue
    if b'  m_Materials:\n  - {fileID: 0}\n  m_StaticBatchInfo:' not in block:
        sys.exit('Navigation renderer has nonempty materials')
    targets.append(match.end()+block.index(b'  m_Enabled: ')+len(b'  m_Enabled: '))
if len(targets)!=1376:
    sys.exit('Unexpected number of bake meshes '+str(len(targets)))
backup=Path(tempfile.mkdtemp(prefix='bake-meshes.',dir=project.parent))
shutil.copy2(scene,backup)
updated=bytearray(data)
for pos in targets:
    if data[pos:pos+1] not in (b'0',b'1'): sys.exit('Invalid enabled flag')
    updated[pos]=ord('0')
if data!=updated:
    scene.write_bytes(updated)
print('Verified',len(targets),'navigation-only renderers, backup',backup)
