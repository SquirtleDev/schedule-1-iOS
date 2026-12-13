"""Check the serialized iOS Texture2D dimensions in this Unity 2022.3 export."""
import mmap
from pathlib import Path
import struct
import sys

NAMES = ("rv_Main_AlbedoTransparency", "rv_Interior_AlbedoTransparency",
         "bungalow_exterior_Base_Color")


def verify(data):
    found = set()
    for path in Path(data).glob("sharedassets*.assets"):
        with path.open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as blob:
            for name in NAMES:
                key = struct.pack("<I", len(name)) + name.encode("ascii")
                offset = blob.find(key)
                while offset >= 0:
                    # Aligned name, fallback format, two flags and padding,
                    # then width, height, image size, stripped mips and format.
                    pos = ((offset + len(key) + 3) & ~3) + 8
                    width, height, size, stripped, fmt, levels = struct.unpack_from("<6i", blob, pos)
                    if 1 <= levels <= 16 and size > 0 and 1 <= fmt < 128:
                        print(path.name, name, width, height, fmt, levels)
                        if (width, height, stripped) != (4096, 4096, 0):
                            raise SystemExit("Incorrect texture size or stripped mips for " + name)
                        found.add(name)
                    offset = blob.find(key, offset + len(key))
    missing = set(NAMES) - found
    if missing:
        raise SystemExit("Missing texture records " + ", ".join(sorted(missing)))


if __name__ == "__main__":
    verify(sys.argv[1])
