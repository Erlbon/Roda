import collections, os, sys, tempfile
# targets.tsv from targets.ps1: the first argument, or roda-programs in the temp folder.
TARGETS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(tempfile.gettempdir(), "roda-programs", "targets.tsv")
c = collections.defaultdict(list)
for l in open(TARGETS, encoding="utf-8-sig"):
    p = l.rstrip("\n").split("\t")
    if len(p) < 3:
        continue
    low = p[2].lower()
    i = low.find("start menu\\programs\\")
    rest = p[2][i + len("start menu\\programs\\"):] if i >= 0 else p[2]
    parts = rest.split("\\")
    c["\\".join(parts[:-1]) or "(top)"].append(p[0])
for k, v in sorted(c.items(), key=lambda kv: -len(kv[1])):
    print(len(v), k, "|", ", ".join(v)[:120])
