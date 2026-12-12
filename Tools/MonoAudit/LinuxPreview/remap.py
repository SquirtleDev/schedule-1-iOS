import re, struct, sys, pathlib
S, P = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
def md4(msg):
    msg = bytearray(msg); ml = len(msg) * 8
    msg += b"\x80"; msg += b"\x00" * ((56 - len(msg) % 64) % 64); msg += struct.pack("<Q", ml)
    h = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476]; M = 0xffffffff
    rol = lambda x, n: ((x << n) | (x >> (32 - n))) & M
    for i in range(0, len(msg), 64):
        X = struct.unpack("<16I", msg[i:i+64]); a, b, c, d = h
        F = lambda x, y, z: (x & y) | (~x & z); G = lambda x, y, z: (x & y) | (x & z) | (y & z); H = lambda x, y, z: x ^ y ^ z
        for k in range(16):
            s = [3, 7, 11, 19][k % 4]; a, b, c, d = d, rol((a + F(b, c, d) + X[k]) & M, s), b, c
        for k in range(16):
            s = [3, 5, 9, 13][k % 4]; idx = [0, 4, 8, 12, 1, 5, 9, 13, 2, 6, 10, 14, 3, 7, 11, 15][k]
            a, b, c, d = d, rol((a + G(b, c, d) + X[idx] + 0x5a827999) & M, s), b, c
        for k in range(16):
            s = [3, 9, 11, 15][k % 4]; idx = [0, 8, 4, 12, 2, 10, 6, 14, 1, 9, 5, 13, 3, 11, 7, 15][k]
            a, b, c, d = d, rol((a + H(b, c, d) + X[idx] + 0x6ed9eba1) & M, s), b, c
        h = [(x + y) & M for x, y in zip(h, [a, b, c, d])]
    return struct.pack("<4I", *h)
assert md4(b"abc").hex() == "a448017aaf21d8525fc10ae87aa6729d"
fid = lambda ns, n: struct.unpack("<i", md4(("s\0\0\0" + ns + n).encode())[:4])[0]
guid_of = lambda meta: re.search(r"guid: ([0-9a-f]{32})", meta.read_text()).group(1)
dll_guid = {m.name[:-5]: guid_of(m) for m in (S / "run1/removed-urp").glob("*.dll.meta")}
# package scripts: (namespace, class) -> guid
pkg = {}
for cs in (P / "Library/PackageCache").rglob("*.cs"):
    meta = cs.with_name(cs.name + ".meta")
    if not meta.exists(): continue
    text = cs.read_text(errors="ignore"); name = cs.stem
    if not re.search(r"\b(class|struct)\s+" + re.escape(name) + r"\b", text): continue
    nss = re.findall(r"^\s*namespace\s+([\w.]+)", text, re.M)
    pkg.setdefault((nss[0] if nss else "", name), guid_of(meta))
mapping = {}; unmatched = 0
for line in (S / "rename/types.tsv").read_text().splitlines():
    dll, ns, n = line.split("\t"); g = dll_guid[dll]
    if (ns, n) in pkg: mapping[(g, fid(ns, n))] = pkg[(ns, n)]
    else: unmatched += 1
print("mapped", len(mapping), "unmatched types", unmatched)
old_guids = set(dll_guid.values())
ref = re.compile(r"\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: 3\}")
files = changed = refs = left = 0
leftover = {}
for f in [*(P / "Assets").rglob("*"), *(P / "ProjectSettings").glob("*.asset")]:
    if not f.is_file() or f.suffix in (".dll", ".png", ".ogg", ".wav", ".fbx", ".ttf", ".otf", ".jpg", ".tga", ".exr", ".resS", ".cs", ".shader", ".hlsl", ".cginc"): continue
    try: text = f.read_text()
    except UnicodeDecodeError: continue
    if not any(g in text for g in old_guids): continue
    def sub(m):
        global refs, left
        key = (m.group(2), int(m.group(1)))
        if key in mapping: refs += 1; return "{fileID: 11500000, guid: %s, type: 3}" % mapping[key]
        if m.group(2) in old_guids: left += 1; leftover[key] = leftover.get(key, 0) + 1
        return m.group(0)
    new = ref.sub(sub, text)
    if new != text: f.write_text(new); changed += 1
print("files changed", changed, "refs remapped", refs, "unmapped refs", left, list(leftover.items())[:10])
