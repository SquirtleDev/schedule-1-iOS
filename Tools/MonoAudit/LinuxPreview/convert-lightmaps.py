"""Decode the supplied BC6H/BC7 menu lightmaps, preserving linear HDR values and mip levels."""
import re
import sys
import shutil
import tempfile
from pathlib import Path
import numpy as np
from imagecodecs import BCN, bcn_decode

project = Path(sys.argv[1])
if (project/'Temp/UnityLockfile').exists():
    sys.exit('Close project first')
backup = Path(tempfile.mkdtemp(prefix='lightmaps.',dir=project.parent))
for path in (project/'Assets/Scenes/Menu').glob('Lightmap*.texture2D'):
    data = path.read_text()
    def field(name):
        return re.search(r'^  '+name+r': (\w+)',data,re.M)[1]
    fmt = int(field('m_TextureFormat'))
    if fmt in (4,17): continue
    if fmt not in (24,25): sys.exit('Unsupported format '+path.name)
    hdr = fmt == 24
    raw = bytes.fromhex(field('_typelessdata'))
    offset = 0
    buf = bytearray()
    for mip in range(int(field('m_MipCount'))):
        w,h = [max(1,int(field(k))>>mip) for k in ('m_Width','m_Height')]
        width,height = (w+3)&~3,(h+3)&~3
        size = width*height
        img = bcn_decode(raw[offset:offset+size],BCN.FORMAT.BC6HU if hdr else BCN.FORMAT.BC7,
                         shape=(height,width,3 if hdr else 4))[:h,:w]
        offset += size
        if hdr:
            if img.dtype != np.float16 or not np.isfinite(img).all():
                sys.exit('Invalid HDR data')
            rgba = np.ones((h,w,4),dtype='<f2')
            rgba[:,:,:3] = img
            img = rgba
        elif img.dtype != np.uint8: sys.exit('Invalid RGBA data')
        buf.extend(img.tobytes())
    if offset != len(raw): sys.exit('Unexpected mip lengths')
    for key,value in [('m_TextureFormat',17 if hdr else 4),('m_CompleteImageSize',len(buf)),
                      ('image data',len(buf)),('_typelessdata',buf.hex())]:
        data = re.sub('^  '+key+': .*$',f'  {key}: {value}',data,flags=re.M)
    shutil.copy2(path,backup)
    path.write_text(data)
    print(path.name,fmt,'->',17 if hdr else 4,len(buf))
