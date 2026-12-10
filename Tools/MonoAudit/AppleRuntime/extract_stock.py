"""Extract only the signed stock ARM64 macOS player binaries from Unity's official package."""
import argparse
import base64
import gzip
import hashlib
from pathlib import Path
import struct
from xml.etree import ElementTree
import zlib

MD5 = "Is99C5rFLQvhw6XA3xXeqA=="
VARIATION = "./Variations/macos_arm64_player_nondevelopment_mono/UnityPlayer.app/Contents/"
MEMBERS = {
    VARIATION + "MacOS/UnityPlayer": "UnityPlayer",
    VARIATION + "Frameworks/UnityPlayer.dylib": "UnityPlayer.dylib",
    VARIATION + "Frameworks/libmonobdwgc-2.0.dylib": "libmonobdwgc-2.0.dylib",
}


def extract(package, output):
    output.mkdir(mode=0o700)
    remaining = MEMBERS.copy()
    with package.open("rb") as source:
        if base64.b64encode(hashlib.file_digest(source, "md5").digest()).decode() != MD5:
            raise ValueError("Official Unity package checksum did not match.")
        source.seek(0)
        magic, header_length, _, toc_length, _, _ = struct.unpack(">4sHHQQI", source.read(28))
        if magic != b"xar!":
            raise ValueError("Expected the official XAR package.")
        source.seek(header_length)
        toc = ElementTree.fromstring(zlib.decompress(source.read(toc_length)))
        payload = next(f.find("data") for f in toc.findall(".//file") if f.findtext("name") == "Payload")
        source.seek(header_length + toc_length + int(payload.findtext("offset")))
        with gzip.GzipFile(fileobj=source) as contents:
            while remaining:
                header = contents.read(76)
                if header[:6] != b"070707":
                    raise ValueError("Invalid package payload member.")
                name = contents.read(int(header[59:65], 8))[:-1].decode()
                if name == "TRAILER!!!":
                    break
                size = int(header[65:76], 8)
                if name not in remaining:
                    contents.seek(size, 1)
                    continue
                binary = output / remaining.pop(name)
                with binary.open("xb") as target:
                    while size:
                        chunk = contents.read(min(size, 1024 * 1024))
                        if not chunk:
                            raise ValueError(f"Truncated package member {name}.")
                        target.write(chunk)
                        size -= len(chunk)
                binary.chmod(0o700)
    if remaining:
        raise ValueError(f"Missing official package members: {remaining}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    extract(args.package, args.output)
