"""Populate the exported iOS asset catalog from the staged game's square logo."""
import json
from pathlib import Path
import subprocess
import sys

project, export = map(Path, sys.argv[1:])
logo = project / 'Assets/Texture2D/S1 Logo Whiteout.png'
catalog, = export.rglob('*.appiconset/Contents.json')
data = json.loads(catalog.read_text())
icons = data['images']
if not any(icon['idiom'] == 'ios-marketing' for icon in icons):
    icons.append(dict(idiom='ios-marketing', size='1024x1024', scale='1x',
                      filename='Icon-Marketing.png'))
for icon in icons:
    side = round(float(icon['size'].split('x')[0]) * int(icon['scale'][:-1]))
    filename = icon['filename']
    if Path(filename).name != filename:
        raise ValueError(filename)
    path = catalog.parent / filename
    subprocess.run(['convert', str(logo), '-background', '#17241b',
                    '-alpha', 'remove', '-alpha', 'off', '-resize', f'{side}x{side}',
                    '-strip', 'PNG24:' + str(path)], check=True)
    header = path.read_bytes()[:26]
    if header[16:24] != side.to_bytes(4, 'big') * 2 or header[25] != 2:
        raise ValueError(path)
catalog.write_text(json.dumps(data, indent=2) + '\n')
print('Installed', len(icons), 'opaque app icons')
