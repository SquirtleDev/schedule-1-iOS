"""Restore missing default save templates in a private preview, never user saves."""
import argparse
from pathlib import Path
import json
import zipfile

def restore(archive, project):
    root = project / "Assets" / "StreamingAssets"
    if not (project / "Assets/Scenes/Main.unity").is_file():
        raise ValueError("Expected the extracted world project")
    with zipfile.ZipFile(archive) as z:
        prefix = "Schedule I/Schedule I_Data/StreamingAssets/"
        for folder in ("DefaultSave", "DefaultTutorialSave"):
            paths = [n for n in z.namelist() if n.startswith(prefix+folder+"/") and not n.endswith("/")]
            if not paths:
                raise ValueError("Missing "+folder)
            for name in paths:
                target = root / name[len(prefix):]
                if not target.resolve().is_relative_to((root/folder).resolve()):
                    raise ValueError(name)
                content = z.read(name)
                if target.suffix == ".json":
                    json.loads(content)
                target.parent.mkdir(parents=True, exist_ok=True)
                if not target.exists():
                    with target.open("xb") as f:
                        f.write(content)
                if target.read_bytes() != content:
                    raise ValueError("Existing template differs: "+str(target))
            print(folder, len(paths), "files verified")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("project", type=Path)
    args = parser.parse_args()
    restore(args.archive, args.project)
