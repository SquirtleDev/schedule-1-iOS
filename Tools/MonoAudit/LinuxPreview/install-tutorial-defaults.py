"""Install only missing starter records captured by the game in an isolated tutorial."""
import json
from pathlib import Path
import shutil
import sys
project,flow=map(lambda arg:Path(arg).resolve(),sys.argv[1:])
if (project/'Temp/UnityLockfile').exists(): sys.exit('Close Unity first')
src=flow/'TVGS/defaults'
dest=project/'Assets/StreamingAssets/DefaultTutorialSave'
if not (flow/'TVGS/.isolated').exists() or 'FLOW setup skip=False' not in (flow/'editor.log').read_text(errors='replace'):
    raise ValueError('Expected isolated tutorial')
records={'GenericSaveables.json':'GenericSaveables.json'}
for name in ('Inventory','Appearance','Variables'):
    records['Player_0/'+name+'.json']='Players/Player_0/'+name+'.json'
for relative in records:
    data=json.loads((src/relative).read_bytes())
    if relative.endswith('Inventory.json'):
        ids=[json.loads(i)['ID'] for i in data['Items'] if i]
        if any(i not in ('','cash') for i in ids): raise ValueError(ids)
    if relative.endswith('Variables.json') and any(v['Value'].lower()!='false' for v in data['Variables']):
        raise ValueError('Expected fresh tutorial flags')
    if relative.endswith('GenericSaveables.json') and len(data['Saveables'])!=5:
        raise ValueError('Check tutorial object count')
for relative,target in records.items():
    path=dest/target
    if not path.exists(): shutil.copy2(src/relative,path)
    elif path.read_bytes()!=(src/relative).read_bytes(): raise ValueError('Existing data differs for '+target)
