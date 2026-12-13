"""Compare a release IPA with its Unity export, including all streamed data."""
import argparse
import hashlib
import plistlib
import re
from zipfile import ZipFile


def inventory(package, prefix):
    result = {}
    for entry in package.infolist():
        if entry.is_dir() or not entry.filename.startswith(prefix):
            continue
        name = entry.filename[len(prefix):]
        if name in result:
            raise SystemExit(f"Duplicate data file {name}")
        with package.open(entry) as stream:
            result[name] = hashlib.file_digest(stream, "sha256").digest()
    return result


def verify(export_path, ipa_path, build):
    with ZipFile(export_path) as export, ZipFile(ipa_path) as ipa:
        plist, = (p for p in ipa.namelist() if re.fullmatch(r"Payload/[^/]+\.app/Info.plist", p))
        info = plistlib.loads(ipa.read(plist))
        if str(info["CFBundleVersion"]) != build:
            raise SystemExit("Unexpected build number")
        root = plist.removesuffix("Info.plist")
        if ipa.testzip() is not None:
            raise SystemExit("IPA CRC check failed")
        expected = inventory(export, "Xcode/Data/")
        actual = inventory(ipa, root + "Data/")
        if not actual:
            actual = inventory(ipa, root + "Frameworks/UnityFramework.framework/Data/")
        if not {"level0", "level1", "level2"} <= expected.keys():
            raise SystemExit("Missing exported scene")
        differences = sorted(k for k in actual.keys() | expected.keys() if actual.get(k) != expected.get(k))
        if differences:
            raise SystemExit(f"Data mismatch in {differences}")
        raw = sum(k.startswith("Raw/") for k in actual)
        print(f"Build {build} {info['CFBundleIdentifier']} verified {len(actual)} files including {raw} Raw")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("export")
    parser.add_argument("ipa")
    parser.add_argument("build")
    args = parser.parse_args()
    verify(args.export, args.ipa, args.build)
