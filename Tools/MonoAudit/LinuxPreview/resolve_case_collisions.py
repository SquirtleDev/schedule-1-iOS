"""Disambiguate recovered files that Unity ignores due to filename case."""
import argparse
from collections import defaultdict
from pathlib import Path
import re

def plan(assets):
    groups = defaultdict(list)
    for meta in assets.rglob("*.meta"):
        groups[str(meta.relative_to(assets)).casefold()].append(meta)
    for key in sorted(groups):
        for meta in sorted(groups[key])[1:]:
            path = meta.with_suffix("")
            if path.parent.name not in ("Texture2D", "Mesh", "MonoBehaviour", "Material") or path.parent.parent != assets:
                raise ValueError(f"Unreviewed directory for {path}")
            if not path.is_file():
                raise FileNotFoundError(path)
            guid = re.search(r'^guid: ([0-9a-f]{32})$',meta.read_text(),re.M)[1]
            new = path.with_name(path.stem + "_" + guid[:12] + path.suffix)
            new_meta = Path(str(new)+".meta")
            if new.exists() or new_meta.exists() or str(new_meta.relative_to(assets)).casefold() in groups:
                raise FileExistsError(new)
            yield path, new, meta, new_meta

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    assets = args.project / "Assets"
    if args.apply and (args.project/"Temp/UnityLockfile").exists():
        raise RuntimeError("Editor lock present, cannot safely move asset pairs")
    pairs=list(plan(assets))
    for src,dst,meta,new_meta in pairs:
        print(src.relative_to(assets), "->", dst.name)
        if args.apply:
            src.rename(dst)
            try:
                meta.rename(new_meta)
            except OSError:
                dst.rename(src)
                raise
    print(len(pairs), "pairs moved" if args.apply else "pairs planned")

if __name__ == "__main__":
    main()
