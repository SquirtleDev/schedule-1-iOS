"""Compare source MonoBehaviour counts by script with the staged scene DLL bindings (Linux)."""
import ctypes
import ctypes.util
from collections import Counter
import gc
import re
import struct
import sys
from pathlib import Path
import UnityPy

game,project=map(Path,sys.argv[1:])
assets=project/'Assets'
md4=ctypes.CDLL(ctypes.util.find_library("crypto")).MD4
def file_id(script):
    key=b's\0\0\0'+(script.m_Namespace+script.m_ClassName).encode()
    digest=ctypes.create_string_buffer(16)
    md4(key,len(key),digest)
    return struct.unpack_from('<i',digest)[0]

def scripts():
    env=UnityPy.load(str(game/'globalgamemanagers.assets'))
    result={}
    for obj in env.file.objects.values():
        if obj.type.name!='MonoScript': continue
        script=obj.read()
        if script.m_AssemblyName in ('Assembly-CSharp','Assembly-CSharp.dll'):
            result[obj.path_id]=(file_id(script),script.m_Namespace+'.'+script.m_ClassName)
    return result

def original(path,ids):
    env=UnityPy.load(str(path))
    source=Counter()
    idx=1+[f.path for f in env.file.externals].index('globalgamemanagers.assets')
    for o in env.file.objects.values():
        if o.type.name!='MonoBehaviour': continue
        fid,pid=struct.unpack_from('<iq',o.get_raw_data(),16)
        if fid==idx and pid in ids: source[ids[pid]]+=1
    return source

ids=scripts()
print(len(ids),'source script records')
if not ids: raise ValueError('No game scripts')
guids=[re.search(rb'guid: (\w+)',p.read_bytes())[1] for p in (assets/'Plugins').glob('ScheduleOne.*.dll.meta')]
pattern=re.compile(rb'm_Script: \{fileID: (-?\d+), guid: (?:'+b'|'.join(guids)+rb'),')
failed=False
for i,name in enumerate(('Menu','Main','Tutorial')):
    src=original(game/('level'+str(i)),ids)
    gc.collect()
    port=Counter()
    with (assets/'Scenes'/(name+'.unity')).open('rb') as f:
        while chunk:=f.read(2**20):
            port.update(map(int,pattern.findall(chunk+f.readline())))
    print(name,sum(src.values()),'original bindings,',sum(port.values()),'staged')
    for (key,script),count in sorted(src.items()):
        if port[key]!=count:
            print(name,script,count,'->',port[key])
            failed=True
    for ns in ('Quests','NPCs','Dialogue','Cutscenes'):
        keys=[key for key,script in src if script.startswith('ScheduleOne.'+ns+'.')]
        print(name,ns,sum(n for (k,_),n in src.items() if k in keys),'->',sum(port[k] for k in keys))
    if not src or not port: raise ValueError('Empty scene')
    print(name,'extra IDs',len(port.keys()-{k for k,_ in src}),flush=True)
files=[p for p in (game/'StreamingAssets').rglob('*') if p.is_file() and p.relative_to(game/'StreamingAssets').parts[0] in ('DefaultSave','DefaultTutorialSave')]
mismatch=[p.name for p in files if p.read_bytes()!=(assets/p.relative_to(game)).read_bytes()]
print(len(files),'default save files, changed',mismatch)
sys.exit(int(failed or bool(mismatch)))
