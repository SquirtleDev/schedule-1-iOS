"""Verify the isolated tutorial and opening story flow against the supplied game."""
from pathlib import Path
import json
import re
import sys

game,tutorial,story=map(Path,sys.argv[1:])
def require(ok,what):
    if not ok: raise ValueError(what)
    print("PASS",what)

def read(path):
    return json.loads(path.read_bytes())

def verify_run(folder,name):
    text=(folder/'editor.log').read_text(errors='replace')
    require((folder/'TVGS/.isolated').exists() and 'FLOW exit 0' in text and 'FLOW returned to Menu' in text,
            name+' returned to Menu')
    errors=re.findall(r'^(?:Failed to (?:load|find|deserialize|write)|Skipped loading business|.*?Exception:|.*?error CS\d+|Shader error|UnityEngine.Debug:LogError|Quest .* not found).*$',text,re.M)
    if errors: raise ValueError((name,errors[:5]))
    print('PASS',name,'no matching load, script, shader or runtime errors')
    return text

t=verify_run(tutorial,'Tutorial')
require('FLOW setup skip=False' in t and 'STORY tutorial registered=True' in t and
        'STORY Tutorial quest entries=18' in t and 'STORY Tutorial objective ' in t,
        'Tutorial registered its quest and activated its opening objective')
require(t.count('STORY spline ')==8,'Eight tutorial splines initialized')
s=verify_run(story,'Main')
require('STORY phone frame=96 open=True' in s and 'STORY phone frame=124 open=False' in s,
        'Simulated touch opened and closed the phone')
require('STORY opened first conversation, read=True' in s,'Messages app conversation opened by editor test')
require('Stan=1' in s,'One initialized Stan record')
agents=re.search(r'CHECK agents (\d+) active=(\d+) bound=(\d+)',s)
routes=re.search(r'CHECK complete routes (\d+)',s)
require(agents and routes and int(agents[2])>0 and agents[2]==agents[3]==routes[1],
        'Every active agent calculated a nearby route')
save=story/'TVGS/Schedule I/Saves/TempPlayer/SaveGame_2'
def objects(path):
    return sorted(json.loads(o['BaseData'])['GUID'] for o in read(path/'Businesses/Hyland Medical.json')['Objects'])
require(objects(game/'StreamingAssets/DefaultSave')==objects(save),'Hyland Medical retained all original object IDs')
nelson=next(n for n in read(save/'NPCs.json')['NPCs'] if json.loads(n['BaseData'])['ID']=='uncle_nelson')
conversation=next(json.loads(d['Contents']) for d in nelson['AdditionalDatas'] if d['Name']=='MessageConversation')
require(conversation['Read'] and conversation['MessageHistory'],'Saved first message as read')
quest=next(q for q in read(save/'Quests.json')['Quests'] if q['Title']=='Welcome to Hyland Point')
print('Saved objectives',[(e['Name'],e['State']) for e in quest['Entries'][:2]])
require(quest['Entries'][0]['State']==2 and quest['Entries'][1]['State']==1,'Saved progression to the payphone objective')
