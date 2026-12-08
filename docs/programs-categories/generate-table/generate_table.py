"""Generate Roda's programs-generated.tsv from open data.

Usage:  python -I generate_table.py <scratch-dir> [<final-tsv-path>]

Downloads (into the scratch dir only, never the repo):
  - Wikidata SPARQL results (CC0): Windows software with a Flathub id, and
    Windows software of a few obvious classes.
  - Flathub's appstream.xml.gz: categories by Flathub app id.
Reads hand.tsv (next to this script): hand-written keys, categories, and notes.
Writes <scratch-dir>/programs-generated.tsv, and a copy to <final-tsv-path> if given.
Re-running uses cached downloads in the scratch dir; delete them to refetch.
"""
import gzip
import json
import os
import re
import sys
import time
import unicodedata
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET

UA = "RodaTableGenerator/1.0 (https://github.com/Erlbon/Roda)"
SPARQL = "https://query.wikidata.org/sparql"
FLATHUB = "https://dl.flathub.org/repo/appstream/x86_64/appstream.xml.gz"

WINDOWS = "(wdt:P279|wdt:P31)* wd:Q1406"

MAIN = {"AudioVideo", "Development", "Education", "Game", "Graphics", "Network",
        "Office", "Science", "Settings", "System", "Utility", "HealthFitness"}
ADDITIONAL = set("""Audio Video Building Debugger IDE GUIDesigner Profiling RevisionControl Translation
Calendar ContactManagement Database Dictionary Chart Email Finance FlowChart PDA ProjectManagement
Presentation Spreadsheet WordProcessor Scanning OCR Photography Publishing RasterGraphics VectorGraphics
2DGraphics 3DGraphics Viewer Art Construction Music Languages ArtificialIntelligence Astronomy Biology
Chemistry ComputerScience DataVisualization Economy Electricity Geography Geology Geoscience History
Humanities ImageProcessing Literature Maps Math NumericalAnalysis MedicalSoftware Physics Robotics
Spirituality Sports ParallelComputing Amusement Archiving Compression Electronics Engineering
DesktopSettings HardwareSettings Printing PackageManager Dialup InstantMessaging Chat IRCClient Feed
FileTransfer HamRadio News P2P RemoteAccess Telephony TelephonyTools VideoConference WebBrowser
WebDevelopment Midi Mixer Sequencer Tuner TV AudioVideoEditing Player Recorder DiscBurning ActionGame
AdventureGame ArcadeGame BoardGame BlocksGame CardGame KidsGame LogicGame RolePlaying Shooter
Simulation SportsGame StrategyGame LauncherStore Accessibility Documentation Adult Screensaver
TextEditor Monitor Security Emulator FileManager TerminalEmulator FileSystem TextTools Calculator
Clock""".split())
VALID = MAIN | ADDITIONAL

# Wikidata class -> freedesktop categories. Order = priority when an item has several classes.
CLASSES = [
    ("Q13741", "integrated development environment", "Development;IDE"),
    ("Q189439", "version control", "Development;RevisionControl"),
    ("Q6368", "web browser", "Network;WebBrowser"),
    ("Q570871", "email client", "Network;Email"),
    ("Q21577192", "BitTorrent client", "Network;FileTransfer;P2P"),
    ("Q565428", "download manager", "Network;FileTransfer"),
    ("Q3503189", "FTP client", "Network;FileTransfer"),
    ("Q10417670", "IRC client", "Network;IRCClient"),
    ("Q2462003", "instant messaging client", "Network;InstantMessaging"),
    ("Q1200186", "remote desktop software", "Network;RemoteAccess"),
    ("Q498267", "news aggregator", "Network;Feed"),
    ("Q131212", "text editor", "Utility;TextEditor"),
    ("Q25303924", "file archiver", "Utility;Archiving"),
    ("Q1281199", "password manager", "Utility"),
    ("Q54277", "word processor", "Office;WordProcessor"),
    ("Q183197", "spreadsheet", "Office;Spreadsheet"),
    ("Q2115026", "presentation software", "Office;Presentation"),
    ("Q207170", "office suite", "Office"),
    ("Q732970", "file manager", "System;FileManager"),
    ("Q1071233", "terminal emulator", "System;TerminalEmulator"),
    ("Q202871", "emulator", "System;Emulator"),
    ("Q1165574", "system monitor", "System;Monitor"),
    ("Q5282305", "disk cleaner", "System"),
    ("Q4839801", "backup software", "System"),
    ("Q93249", "antivirus software", "System"),
    ("Q4819879", "audio player", "AudioVideo;Audio;Player"),
    ("Q1637192", "video player software", "AudioVideo;Video;Player"),
    ("Q210337", "media player software", "AudioVideo;Player"),
    ("Q1194334", "media center", "AudioVideo;Player"),
    ("Q1060750", "digital audio workstation", "AudioVideo;Audio;AudioVideoEditing"),
    ("Q1373429", "video editing software", "AudioVideo;Video;AudioVideoEditing"),
    ("Q4819859", "audio converter", "AudioVideo;Audio"),
    ("Q5156020", "video converter", "AudioVideo;Video"),
    ("Q1023097", "CD ripper", "AudioVideo;Audio"),
    ("Q860676", "image viewer", "Graphics;Viewer"),
    ("Q2351962", "raster graphics editor", "Graphics;RasterGraphics"),
    ("Q1155404", "vector graphics editor", "Graphics;VectorGraphics"),
    ("Q3653635", "3D modeling software", "Graphics;3DGraphics"),
    ("Q1639024", "mathematical software", "Education;Science;Math"),
    ("Q4497736", "chemistry software", "Education;Science;Chemistry"),
    ("Q124024028", "game launcher", "Game;LauncherStore"),
    ("Q7889", "video game", "Game"),
]
CLASS_LIMIT = {"Q7889": 400}  # video games: only the best-known (most Wikipedia articles)
CLASS_LIMIT_DEFAULT = 600

NOISE_WORDS = {"x64", "x86", "64-bit", "32-bit", "64bit", "32bit", "arm64", "beta", "preview", "portable"}
VERSION_RE = re.compile(r"^v?\d+(\.\d+)*$")
SPLIT_RE = re.compile(r"[^\w+#.&]+", re.UNICODE)


def normalise(name):
    s = name.lower()
    for ch in "®™©":
        s = s.replace(ch, "")
    s = re.sub(r"\([^)]*\)", " ", s)
    # \w covers letters, digits and "_" ; treat "_" as a separator like Roda does
    s = s.replace("_", " ")
    s = SPLIT_RE.sub(" ", s)
    words = [w for w in s.split() if not VERSION_RE.match(w) and w not in NOISE_WORDS]
    s = " ".join(words).strip()
    if s.endswith("."):
        s = s[:-1].rstrip()
    return s


def http_get(url, data=None, accept=None, tries=5):
    delay = 20
    for attempt in range(tries):
        req = urllib.request.Request(url, data=data, headers={"User-Agent": UA})
        if accept:
            req.add_header("Accept", accept)
        try:
            with urllib.request.urlopen(req, timeout=200) as r:
                return r.read()
        except urllib.error.HTTPError as e:
            if e.code in (429, 500, 502, 503, 504) and attempt < tries - 1:
                retry = e.headers.get("Retry-After")
                wait = int(retry) if retry and retry.isdigit() else delay
                print("  HTTP %s, waiting %ss" % (e.code, wait))
                time.sleep(wait)
                delay *= 2
                continue
            raise
        except urllib.error.URLError:
            if attempt < tries - 1:
                time.sleep(delay)
                delay *= 2
                continue
            raise


def sparql(query, cache):
    if os.path.exists(cache):
        with open(cache, encoding="utf-8") as f:
            return json.load(f)
    time.sleep(12)  # be polite: one query at a time, with a pause
    raw = http_get(SPARQL + "?" + urllib.parse.urlencode({"query": query, "format": "json"}),
                   accept="application/sparql-results+json")
    with open(cache, "wb") as f:
        f.write(raw)
    return json.loads(raw.decode("utf-8"))


def val(b, k):
    return b[k]["value"] if k in b else None


def fetch_wikidata(scratch):
    """Returns (flathub_items, class_items).
    flathub_items: list of (qid, label, flathub_id)
    class_items: dict qid -> (label, [class qids])"""
    qa = """SELECT DISTINCT ?item ?label ?fid WHERE {
  ?item wdt:P4655 ?fid .
  ?item wdt:P306 ?os . ?os %s .
  ?item rdfs:label ?label FILTER(LANG(?label) = "en")
}""" % WINDOWS
    a = sparql(qa, os.path.join(scratch, "wd_flathub.json"))
    flathub_items = [(val(b, "item").rsplit("/", 1)[1], val(b, "label"), val(b, "fid"))
                     for b in a["results"]["bindings"]]
    class_items = {}
    for cq, cname, _ in CLASSES:
        limit = CLASS_LIMIT.get(cq, CLASS_LIMIT_DEFAULT)
        if cq == "Q7889":
            # Games: direct Windows claim keeps the query cheap; order by number of Wikipedia articles.
            q = """SELECT ?item ?label ?sl WHERE {
  ?item wdt:P31 wd:Q7889 . ?item wdt:P306 wd:Q1406 .
  ?item wikibase:sitelinks ?sl .
  ?item rdfs:label ?label FILTER(LANG(?label) = "en")
} ORDER BY DESC(?sl) LIMIT %d""" % limit
        else:
            q = """SELECT DISTINCT ?item ?label WHERE {
  ?item wdt:P31/wdt:P279* wd:%s .
  ?item wdt:P306 ?os . ?os %s .
  ?item rdfs:label ?label FILTER(LANG(?label) = "en")
} LIMIT %d""" % (cq, WINDOWS, limit)
        cache = os.path.join(scratch, "wd_class_%s.json" % cq)
        try:
            r = sparql(q, cache)
        except Exception as e:  # keep going: one class failing must not stop the run
            print("  class %s (%s) failed: %s" % (cq, cname, e))
            continue
        n = 0
        for b in r["results"]["bindings"]:
            qid = val(b, "item").rsplit("/", 1)[1]
            label = val(b, "label")
            if re.fullmatch(r"Q\d+", label):
                continue
            class_items.setdefault(qid, (label, []))[1].append(cq)
            n += 1
        print("  class %s %-28s %d items" % (cq, cname, n))
    return flathub_items, class_items


def fetch_flathub(scratch):
    path = os.path.join(scratch, "appstream.xml.gz")
    if not os.path.exists(path):
        with open(path, "wb") as f:
            f.write(http_get(FLATHUB))
    out = {}  # id -> (name, [categories])
    licences = {}
    with gzip.open(path) as f:
        for _, el in ET.iterparse(f):
            if el.tag != "component":
                continue
            cid = (el.findtext("id") or "").strip()
            if cid.endswith(".desktop"):
                cid = cid[:-8]
            name = (el.findtext("name") or "").strip()
            cats = [c.text.strip() for c in el.findall("categories/category") if c.text]
            lic = (el.findtext("metadata_license") or "(none)").strip()
            licences[lic] = licences.get(lic, 0) + 1
            if cid:
                out[cid] = (name, cats)
            el.clear()
    return out, licences


def order_categories(cats):
    """Keep only spec names; main category first; AudioVideo added for Audio/Video."""
    seen = []
    for c in cats:
        if c in VALID and c not in seen:
            seen.append(c)
    if not seen:
        return None
    if ("Audio" in seen or "Video" in seen) and "AudioVideo" not in seen:
        seen.append("AudioVideo")
    mains = [c for c in seen if c in MAIN]
    if not mains:
        return None
    # Main = first main category Flathub listed; but AudioVideo wins over a later one
    first = mains[0]
    rest = [c for c in seen if c != first]
    # drop other main categories except as secondary only when the first is not Game/AudioVideo
    return [first] + rest


def load_hand(path):
    rows = []
    if not os.path.exists(path):
        return rows
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.rstrip("\n")
            if not line or line.startswith("#"):
                continue
            parts = line.split("\t")
            if len(parts) < 2:
                continue
            rows.append((parts[0], parts[1]))
    return rows


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(2)
    scratch = sys.argv[1]
    final = sys.argv[2] if len(sys.argv) > 2 else None
    os.makedirs(scratch, exist_ok=True)
    here = os.path.dirname(os.path.abspath(__file__))

    print("Wikidata ...")
    flathub_items, class_items = fetch_wikidata(scratch)
    print("  Windows+Flathub-id items: %d; class items: %d" % (len(flathub_items), len(class_items)))
    print("Flathub appstream ...")
    flat, licences = fetch_flathub(scratch)
    print("  components: %d; metadata licences: %s" % (len(flat), json.dumps(licences, sort_keys=True)))

    class_cat = {cq: c for cq, _, c in CLASSES}
    class_rank = {cq: i for i, (cq, _, _) in enumerate(CLASSES)}

    table = {}  # key -> {"cats": [..], "src": set}

    def add(key, cats, src):
        if not key or len(key) < 3:
            return
        e = table.get(key)
        if e is None:
            table[key] = {"cats": cats, "src": set(src.split(","))}
        else:
            e["src"].update(src.split(","))

    stats = {"flathub_items": 0, "flathub_missing": 0, "class_only": 0}
    used_qids = set()
    for qid, label, fid in flathub_items:
        used_qids.add(qid)
        fe = flat.get(fid)
        cats = order_categories(fe[1]) if fe else None
        classes = sorted(class_items.get(qid, ("", []))[1], key=lambda c: class_rank[c])
        ccats = class_cat[classes[0]].split(";") if classes else None
        names = {label}
        if fe and fe[0]:
            names.add(fe[0])
        if cats:
            stats["flathub_items"] += 1
            src = "flathub,wikidata"
            use = cats
        elif ccats:
            stats["flathub_missing"] += 1
            src = "wikidata"
            use = ccats
        else:
            continue
        for n in names:
            add(normalise(n), use, src)

    for qid, (label, classes) in class_items.items():
        if qid in used_qids:
            continue
        classes = sorted(classes, key=lambda c: class_rank[c])
        add(normalise(label), class_cat[classes[0]].split(";"), "wikidata")
        stats["class_only"] += 1

    # hand-written rows win over everything
    hand = load_hand(os.path.join(here, "hand.tsv"))
    hand_n = 0
    for key, cats in hand:
        cl = [c for c in cats.split(";") if c]
        bad = [c for c in cl if c not in VALID]
        if bad:
            print("  hand row %r has unknown categories %s - skipped" % (key, bad))
            continue
        k = key if key.startswith("exe:") else normalise(key)
        old = table.get(k)
        srcs = {"hand"}
        if old and old["cats"] == cl:
            srcs |= old["src"]
        table[k] = {"cats": cl, "src": srcs}
        hand_n += 1

    # automatic quality filters (not applied to hand rows)
    keep_single = set()
    ks_path = os.path.join(here, "keep_single.txt")
    if os.path.exists(ks_path):
        with open(ks_path, encoding="utf-8") as f:
            keep_single = {l.strip() for l in f if l.strip() and not l.startswith("#")}
    noisy = re.compile(r"emacs|\bmode$|\bversion\b|\bnotmuch\b|\.el$")
    auto_dropped = {"non-latin": 0, "single word, Wikidata only": 0, "emacs or version noise": 0}
    for k in list(table):
        e = table[k]
        if "hand" in e["src"]:
            continue
        name = k
        letters = [c for c in name if c.isalpha()]
        if any(not unicodedata.name(c, "").startswith("LATIN") for c in letters) or "²" in name:
            del table[k]
            auto_dropped["non-latin"] += 1
        elif noisy.search(name):
            del table[k]
            auto_dropped["emacs or version noise"] += 1
        elif " " not in name and e["src"] == {"wikidata"} and name not in keep_single:
            del table[k]
            auto_dropped["single word, Wikidata only"] += 1
    print("automatic filters removed: %s" % json.dumps(auto_dropped))

    # removal list (reviewed by hand): keys that are too generic or wrong
    drop_path = os.path.join(here, "drop.txt")
    dropped = []
    if os.path.exists(drop_path):
        with open(drop_path, encoding="utf-8") as f:
            for line in f:
                line = line.rstrip("\n")
                if not line or line.startswith("#"):
                    continue
                k = line.split("\t")[0]
                if k in table and "hand" not in table[k]["src"]:
                    del table[k]
                    dropped.append(k)

    lines = ["# Roda programs table, generated from open data (Wikidata CC0, Flathub appstream names and categories, hand additions).",
             "# See programs-sources.md for sources, licences, mappings and counts. Made by docs/programs-categories/generate-table/generate_table.py.",
             "# Columns (TAB-separated): key, freedesktop categories (main first, ';'-separated), source tags."]
    for key in sorted(table):
        e = table[key]
        order = ["flathub", "wikidata", "winget", "choco", "hand"]
        src = ",".join(s for s in order if s in e["src"])
        lines.append("%s\t%s\t%s" % (key, ";".join(e["cats"]), src))
    text = "\n".join(lines) + "\n"
    out = os.path.join(scratch, "programs-generated.tsv")
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    if final:
        with open(final, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    print("lines: %d (hand rows %d, dropped %d) stats: %s" % (len(table), hand_n, len(dropped), stats))


if __name__ == "__main__":
    main()
