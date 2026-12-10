#!/usr/bin/env python3
"""Identify local IL2CPP inputs without uploading data or extracting code."""

import argparse
from pathlib import Path
import struct


def inspect_pe(path):
    with path.open("rb") as file:
        header = file.read(64)
        if len(header) != 64 or header[:2] != b"MZ":
            raise ValueError(f"{path.name}: missing DOS/PE header")
        pe_offset, = struct.unpack_from("<I", header, 60)
        if pe_offset < len(header):
            raise ValueError(f"{path.name}: invalid PE header offset")
        file.seek(pe_offset)
        signature = file.read(4)
        coff = file.read(20)
        if signature != b"PE\x00\x00" or len(coff) != 20:
            raise ValueError(f"{path.name}: missing or truncated PE header")
        machine, _, _, _, _, optional_size, flags = struct.unpack("<HHIIIHH", coff)
        optional = file.read(optional_size)
        if len(optional) < 2 or len(optional) != optional_size:
            raise ValueError(f"{path.name}: missing or truncated PE optional header")
        magic, = struct.unpack_from("<H", optional)
        if not flags & 0x2000 or magic not in (0x10B, 0x20B):
            raise ValueError(f"{path.name}: expected a Windows PE DLL")
    return {0x014C: "x86", 0x8664: "x86-64", 0xAA64: "ARM64"}.get(
        machine, f"unrecognized machine 0x{machine:04x}"
    )


def inspect_metadata(path):
    with path.open("rb") as file:
        header = file.read(8)
    if len(header) != 8:
        raise ValueError(f"{path.name}: truncated metadata header")
    magic, version = struct.unpack("<II", header)
    if magic != 0xFAB11BAF:
        raise ValueError(f"{path.name}: standard IL2CPP metadata magic absent")
    return version


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_assembly", type=Path)
    parser.add_argument("metadata", type=Path)
    args = parser.parse_args()
    try:
        machine = inspect_pe(args.game_assembly)
        version = inspect_metadata(args.metadata)
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")
    print(f"Game assembly header: Windows PE DLL ({machine})")
    print(f"IL2CPP metadata header: version {version}")
    print("Header check only. File pairing and contents remain unverified.")


if __name__ == "__main__":
    main()
