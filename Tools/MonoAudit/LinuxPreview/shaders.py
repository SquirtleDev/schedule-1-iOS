import re, sys, pathlib, shutil
S, P = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
guid_of = lambda meta: re.search(r"guid: ([0-9a-f]{32})", meta.read_text()).group(1)
pkg = {}
for f in (P / "Library/PackageCache").rglob("*"):
    if f.suffix not in (".shader",) or not f.with_name(f.name + ".meta").exists(): continue
    m = re.search(r'^\s*Shader\s+"([^"]+)"', f.read_text(errors="ignore"), re.M)
    if m: pkg.setdefault(m.group(1), guid_of(f.with_name(f.name + ".meta")))
rec = {}
for f in (P / "Assets").rglob("*.asset"):
    head = f.read_text(errors="ignore")[:4000]
    if "Shader:" not in head.split("\n", 4)[-1][:200] and "--- !u!48 " not in head: continue
    m = re.search(r"m_Name: (.+)", head)
    pf = re.search(r"m_ParsedForm:.*?m_Name: (.+?)\n", head, re.S)
    name = (pf.group(1) if pf else m.group(1) if m else "").strip()
    if name not in pkg:
        byfile = {k.replace("/", "_") + ".asset": k for k in pkg}
        name = byfile.get(f.name, name)
    if name in pkg: rec[guid_of(f.with_name(f.name + ".meta"))] = (pkg[name], f, name)
for f in (P / "Assets").rglob("*.shader"):
    m = re.search(r'^\s*Shader\s+"([^"]+)"', f.read_text(errors="ignore"), re.M)
    if m and m.group(1) in pkg and "TextMesh Pro" not in str(f): rec[guid_of(f.with_name(f.name + ".meta"))] = (pkg[m.group(1)], f, m.group(1))
print("recovered shaders matched to package:", len(rec))
for g, (_, f, n) in list(rec.items())[:60]: print("  ", n)
ref = re.compile(r"\{fileID: 4800000, guid: ([0-9a-f]{32}), type: [23]\}")
changed = refs = 0
for f in [*(P / "Assets").rglob("*"), *(P / "ProjectSettings").glob("*.asset")]:
    if not f.is_file() or f.suffix not in (".mat", ".asset", ".unity", ".prefab", ".meta", ".controller", ".playable", ""): continue
    try: text = f.read_text()
    except UnicodeDecodeError: continue
    def sub(m):
        global refs
        if m.group(1) in rec: refs += 1; return "{fileID: 4800000, guid: %s, type: 3}" % rec[m.group(1)][0]
        return m.group(0)
    new = ref.sub(sub, text)
    if new != text: f.write_text(new); changed += 1
out = S / "run1/removed-shaders"; out.mkdir(exist_ok=True)
for _, f, _ in rec.values():
    for x in (f, f.with_name(f.name + ".meta")):
        if x.exists(): shutil.move(str(x), out / x.name)
print("files changed", changed, "refs", refs)
