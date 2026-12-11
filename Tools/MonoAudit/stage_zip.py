"""Verify and extract a privately downloaded ZIP into a new directory."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import stat
import tempfile
import zipfile


def stage(source, output, include=None):
    source, output = source.resolve(), output.absolute()
    if output.exists() or output.is_symlink():
        raise ValueError("The destination must be new.")
    with source.open("rb") as stream:
        archive_hash = hashlib.file_digest(stream, "sha256").hexdigest()
        stream.seek(0)
        with zipfile.ZipFile(stream) as archive:
            entries = {}
            for info in archive.infolist():
                parts = info.filename.removesuffix("/").split("/")
                if (any(part in ("", ".", "..") or ":" in part or "\\" in part for part in parts)
                        or stat.S_ISLNK(info.external_attr >> 16)):
                    raise ValueError(f"Unsafe ZIP path: {info.filename!r}")
                key = tuple(part.casefold() for part in parts)
                if key in entries:
                    raise ValueError(f"Duplicate ZIP path: {info.filename!r}")
                entries[key] = info
            for key in entries:
                for depth in range(1, len(key)):
                    parent = entries.get(key[:depth])
                    if parent is not None and not parent.is_dir():
                        raise ValueError(f"Conflicting ZIP path: {parent.filename!r}")

            selected = [info for info in entries.values() if include is None or include(info.filename)]
            if not selected:
                raise ValueError("No archive members match the requested stage.")
            total_bytes = sum(info.file_size for info in selected)
            if shutil.disk_usage(output.parent).free < total_bytes:
                raise OSError("Insufficient disk space for the uncompressed ZIP.")
            manifest = []
            with tempfile.TemporaryDirectory(dir=output.parent, prefix=".mono-stage-") as temp:
                staging = Path(temp) / "files"
                staging.mkdir(mode=0o700)
                for info in selected:
                    target = staging / info.filename
                    if info.is_dir():
                        target.mkdir(parents=True, exist_ok=True)
                        continue
                    target.parent.mkdir(parents=True, exist_ok=True)
                    digest = hashlib.sha256()
                    with archive.open(info) as original, target.open("xb") as extracted:
                        while block := original.read(1024 * 1024):
                            extracted.write(block)
                            digest.update(block)
                    if target.stat().st_size != info.file_size:
                        raise ValueError(f"Size mismatch: {info.filename!r}")
                    manifest.append({"file": info.filename, "size": info.file_size,
                                     "sha256": digest.hexdigest()})
                staging.rename(output)
    return {"archiveSha256": archive_hash, "files": manifest}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("destination", type=Path)
    options = parser.parse_args()
    print(json.dumps(stage(options.archive, options.destination), indent=2))
