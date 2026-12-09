import os, re, sys, glob, tempfile, xml.etree.ElementTree as ET, winreg

# targets.tsv from targets.ps1: the first argument, or roda-programs in the temp folder.
TARGETS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(tempfile.gettempdir(), "roda-programs", "targets.tsv")

# 1. choco: package -> (tags, install locations, files)
choco = {}
lib = r"C:\ProgramData\chocolatey\lib"
for d in os.listdir(lib):
    ns = glob.glob(os.path.join(lib, d, "*.nuspec"))
    if not ns:
        continue
    txt = open(ns[0], encoding="utf-8-sig", errors="ignore").read()
    m = re.search(r"<tags>([^<]*)", txt)
    choco[d.lower()] = {"tags": (m.group(1) if m else "").split(), "locs": [lib + "\\" + d]}
for d in os.listdir(r"C:\ProgramData\chocolatey\.chocolatey"):
    pkg = re.sub(r"\.\d.*$", "", d).lower()
    reg = os.path.join(r"C:\ProgramData\chocolatey\.chocolatey", d, ".registry")
    if pkg in choco and os.path.exists(reg):
        try:
            for k in ET.parse(reg).getroot().iter("key"):
                loc = k.findtext("InstallLocation") or ""
                if loc.strip():
                    choco[pkg]["locs"].append(loc.strip().rstrip("\\"))
                icon = (k.findtext("DisplayIcon") or "").split(",")[0].strip('"')
                if icon:
                    choco[pkg]["locs"].append(os.path.dirname(icon))
        except Exception:
            pass

# 2. uninstall registry entries -> install locations
uninst = []
for hive, path in [(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                   (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
                   (winreg.HKEY_CURRENT_USER, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")]:
    try:
        k = winreg.OpenKey(hive, path)
    except OSError:
        continue
    for i in range(winreg.QueryInfoKey(k)[0]):
        try:
            sk = winreg.OpenKey(k, winreg.EnumKey(k, i))
            def g(n):
                try: return str(winreg.QueryValueEx(sk, n)[0])
                except OSError: return ""
            locs = [g("InstallLocation").strip('"').rstrip("\\")]
            ic = g("DisplayIcon").split(",")[0].strip('"')
            if ic: locs.append(os.path.dirname(ic))
            uninst.append((g("DisplayName"), [l for l in locs if l]))
        except OSError:
            pass

def under(t, loc):
    t, loc = t.lower(), loc.lower()
    return len(loc) > 3 and (t == loc or t.startswith(loc + "\\"))

rows = []
for line in open(TARGETS, encoding="utf-8-sig"):
    parts = line.rstrip("\n").split("\t")
    if len(parts) < 3: continue
    name, target, lnk = parts
    pk = [p for p, v in choco.items() if any(under(target, l) for l in v["locs"]) and target]
    un = [n for n, ls in uninst if target and any(under(target, l) for l in ls)]
    rows.append((name, target, pk, un))

hit_c = sum(1 for r in rows if r[2]); hit_u = sum(1 for r in rows if r[3])
print(f"shortcuts {len(rows)}  choco-matched {hit_c}  uninstall-matched {hit_u}  none {sum(1 for r in rows if not r[2] and not r[3])}")
for name, target, pk, un in sorted(rows, key=lambda r: r[0].lower()):
    tags = " ".join(sorted({t for p in pk for t in choco[p]["tags"]}))[:70]
    print(f"{name[:38]:38} | {','.join(pk)[:28]:28} | {tags:70} | {(un[0] if un else '')[:30]}")
