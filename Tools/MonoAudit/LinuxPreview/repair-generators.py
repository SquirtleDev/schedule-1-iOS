"""Deactivate only identical tutorial trash volumes in a closed private export."""
import re
import sys
from pathlib import Path

def repair(scene):
    raw = scene.read_bytes()
    parts = raw.split(b'--- !u!')
    records = {int(doc.splitlines()[0].split(b'&')[1]): doc for doc in parts[1:]}
    def field(doc, key):
        return re.search(rb'^  '+key+rb': (.*)$',doc,re.M)[1]
    def signature(doc):
        # Disregard serialized identity, retaining the actual component configuration.
        return re.sub(rb'^  (m_GameObject|m_Father): .*$',b'',doc.split(b'\n',1)[1],flags=re.M)
    owners = set()
    changed = 0
    for i, doc in enumerate(parts):
        if not doc.startswith(b'1 &') or b'm_IsActive: 1' not in doc:
            continue
        ids = re.findall(rb'  - component: {fileID: (\d+)}',doc)
        components = [records[int(num)] for num in ids]
        generator = next((c for c in components if b'TrashCountMultiplier:' in c and b'StaticGUID:' in c), None)
        if generator is None or b'  generatedTrash: []' not in generator:
            continue
        transform = components[0]
        if b'  m_Children: []' not in transform: continue
        parent = records[int(re.search(rb'm_Father: {fileID: (\d+)}',transform)[1])]
        # Check both groups share the same parent and identical transforms.
        key = (field(generator,b'StaticGUID'), field(parent,b'm_Father'),
               tuple(field(parent,p) for p in (b'm_LocalPosition',b'm_LocalRotation',b'm_LocalScale')),
               tuple(signature(c) for c in components))
        if key in owners:
            parts[i] = doc.replace(b'  m_IsActive: 1',b'  m_IsActive: 0')
            changed += 1
        owners.add(key)
    if changed:
        scene.write_bytes(b'--- !u!'.join(parts))
    print("Identical tutorial generator copies deactivated:",changed)

if __name__ == '__main__':
    root=Path(sys.argv[1])
    if (root/'Temp/UnityLockfile').exists(): raise SystemExit('Close Unity before staging')
    repair(root/'Assets/Scenes/Tutorial.unity')
