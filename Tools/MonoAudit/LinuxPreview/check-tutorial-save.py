"""Validate the two isolated tutorial runs without modifying either slot."""
import json
from pathlib import Path
import sys

def read(run):
    slot=Path(run)/'TVGS/Schedule I/Saves/TempPlayer/SaveGame_2'
    tutorial=slot/'TutorialProgress'
    if not json.loads((slot/'Metadata.json').read_text(encoding='utf-8-sig'))['PlayTutorial']:
        raise ValueError('Main world selected too early')
    quest_data=json.loads((tutorial/'Quests.json').read_text())['Quests']
    active=[q for q in quest_data if q['Title']=='Another Day in Paradise' and q['State']==1]
    if len(active)!=1: raise ValueError('Opening quest missing')
    player=tutorial/'Players/Player_0'
    for name in ('Inventory','Appearance','Variables'):
        json.loads((player/(name+'.json')).read_text())
    return json.loads((player/'Player.json').read_text()),active[0]['GUID']

old,old_id=read(sys.argv[1])
new,new_id=read(sys.argv[2])
if old_id!=new_id or old['Position']==new['Position'] or old['Rotation']==new['Rotation']:
    raise ValueError('The second snapshot must retain the quest and record the touch movement')
log=(Path(sys.argv[2])/'editor.log').read_text(errors='replace')
if '--rack' in sys.argv[3:]:
    def tools(run):
        path=Path(run)/'TVGS/Schedule I/Saves/TempPlayer/SaveGame_2/TutorialProgress/Players/Player_0/Inventory.json'
        items=[json.loads(entry) for entry in json.loads(path.read_text())['Items']]
        return sum(item['Quantity'] for item in items if item['ID']=='trimmers')
    if tools(sys.argv[1])!=0 or tools(sys.argv[2])!=1:
        raise ValueError('Expected one new set of trimmers in the saved inventory')
    for line in ('FLOW press MainMenu/Home/Bank/Panel/Continue','RACK verified Nelson listener UncleNelson_Tutorial_Morning',
                 'RACK drag verified','RACK hotbar tap verified','RACK moving switch deselected trimmers',
                 'Save complete!', 'SURVEY checkpoint persisted', 'FLOW exit 0'):
        if line not in log: raise ValueError('Missing test evidence '+line)
    print('Verified Continue, Nelson binding, movement, rack transfer, hotbar tap and saved inventory')
    sys.exit(0)
for line in ('FLOW press MainMenu/Home/Bank/Panel/Continue','TOUCH moved=', 'released=True',
             'TOUCH jumpButton=True','STORY phone frame=96 open=True','STORY phone frame=124 open=False',
             'Save complete!', 'SURVEY checkpoint persisted'):
    if line not in log: raise ValueError('Missing test evidence '+line)
print('Continue, movement, camera, jump, phone open/close and second save verified')
