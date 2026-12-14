"""Limit the single customer ember light without altering shared materials or bloom."""
from pathlib import Path
import sys

project = Path(sys.argv[1])
if (project/'Temp/UnityLockfile').exists():
    sys.exit('Close the editor before staging')
joint = project/'Assets/Resources/avatar/equippables/Joint.prefab'
data = joint.read_bytes()
old = b'  m_Intensity: 20\n  m_Range: 0.05\n'
new = b'  m_Intensity: 0.0015\n  m_Range: 0.035\n'
if data.count(b'\nLight:\n') != 1 or data.count(old) + data.count(new) != 1:
    sys.exit('Unexpected customer ember light')
if old in data:
    joint.write_bytes(data.replace(old, new))
