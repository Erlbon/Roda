"""Make-Wallpapers.py - compresses Roda's wheel pictures for the Wallpapers part (1999A, 7 Dec 2026).

Reads the owner's original pictures (Roda_desktop_<key>.jpg/.png) from the folder given, writes a compressed JPEG of
each to src/Roda/Wallpapers in this repo, and writes the list Roda reads (wallpapers.json: key -> file name). Prints
every file it reads and writes, with the sizes before and after. The pictures keep their size in pixels; a new set
(2001A, 4K) is made the same way and replaces the old files, with no change to Roda's code.

    python art/Make-Wallpapers.py <folder with the originals> [quality, default 90]

Needs Pillow (pip install pillow).
"""
import json
import os
import sys

from PIL import Image

KEYS = ["dark", "bright", "dawn", "night", "black"]   # DayCycle.PictureKeys


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    source = sys.argv[1]
    quality = int(sys.argv[2]) if len(sys.argv) > 2 else 90
    repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    target = os.path.join(repo, "src", "Roda", "Wallpapers")
    os.makedirs(target, exist_ok=True)

    listing = {}
    total_in = total_out = 0
    for key in KEYS:
        original = None
        for ext in (".png", ".jpg", ".jpeg"):
            p = os.path.join(source, "Roda_desktop_" + key + ext)
            if os.path.isfile(p):
                original = p
                break
        if original is None:
            print("MISSING  " + key + ": no Roda_desktop_" + key + ".png/.jpg in " + source)
            return 1
        name = "Roda_desktop_" + key + ".jpg"
        out = os.path.join(target, name)
        with Image.open(original) as img:
            img.convert("RGB").save(out, "JPEG", quality=quality, optimize=True, progressive=True, subsampling="4:2:0")
            w, h = img.size
        size_in, size_out = os.path.getsize(original), os.path.getsize(out)
        total_in += size_in
        total_out += size_out
        print("%-7s %s (%.2f MB) -> %s (%.2f MB, %dx%d, quality %d)"
              % (key, original, size_in / 1e6, out, size_out / 1e6, w, h, quality))
        listing[key] = name

    list_path = os.path.join(target, "wallpapers.json")
    with open(list_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(listing, f, indent=2)
        f.write("\n")
    print("wrote   " + list_path)
    print("total   %.2f MB -> %.2f MB" % (total_in / 1e6, total_out / 1e6))
    return 0


if __name__ == "__main__":
    sys.exit(main())
