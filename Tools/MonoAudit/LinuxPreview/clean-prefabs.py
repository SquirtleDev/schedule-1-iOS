"""Remove empty MonoBehaviour records only if the containing object is their only user."""
from pathlib import Path
import re
import sys
import shutil
import tempfile

project = Path(sys.argv[1])
if (project/'Temp/UnityLockfile').exists():
    sys.exit('Close project first')
assets = project/'Assets'
backup = Path(tempfile.mkdtemp(prefix='prefabs.',dir=project.parent))
for rel in ['GameObject/Equippable_Storable.prefab',
            'Resources/vehicles/unused/smallflatbed/SmallFlatbed.prefab',
            'Resources/models/GarageDoorFrame.prefab']:
    path = assets/rel
    data = path.read_bytes()
    parts = re.split(rb'(?m)(?=^--- !u!)',data)
    empty = {}
    keep = []
    for part in parts:
        match = re.match(rb'--- !u!114 &(\d+)\nMonoBehaviour:',part)
        if match and part.rstrip().endswith(b'  m_Script: {fileID: 0}\n  m_Name:\n  m_EditorClassIdentifier:'):
            empty[match[1]] = re.search(rb'm_GameObject: \{fileID: (\d+)\}',part)[1]
        else:
            keep.append(part)
    if not empty: continue
    for component,owner in empty.items():
        link = b'  - component: {fileID: '+component+b'}\n'
        if data.count(b'{fileID: '+component+b'}') != 1:
            sys.exit('Extra reference in '+rel)
        parent = next(i for i,part in enumerate(keep) if part.startswith(b'--- !u!1 &'+owner+b'\n'))
        if link not in keep[parent]: sys.exit('Unexpected owner in '+rel)
        keep[parent] = keep[parent].replace(link,b'')
    shutil.copy2(path,backup)
    path.write_bytes(b''.join(keep))
    print(path.name,len(empty))
