#!/usr/bin/env python3
"""Finishes the ASTC cache: moves <dir>/<hash>_<W>x<H>.astc into <dir>/<first 2 hex>/ (exFAT looks up names linearly,
so one folder with 15000 files is slow on the console) and writes <dir>/astcmap.txt from XnbTex's raw map
(only lines whose ASTC file exists, one line per file key, sorted).
Usage: astc_finish.py <astc dir> <astcmap_raw.txt>"""
import os, re, sys
d, raw = sys.argv[1], sys.argv[2]
moved = 0
for f in os.listdir(d):
    if re.fullmatch(r"[0-9a-f]{16}_\d+x\d+\.astc", f):
        s = os.path.join(d, f[:2]); os.makedirs(s, exist_ok=True)
        os.replace(os.path.join(d, f), os.path.join(s, f)); moved += 1
have = set()
for s in os.listdir(d):
    p = os.path.join(d, s)
    if os.path.isdir(p):
        have.update(n[:-5] for n in os.listdir(p) if n.endswith(".astc"))
m, missing = {}, 0
for l in open(raw):
    p = l.rstrip("\n").split("\t")
    if len(p) != 4: continue
    if "%s_%sx%s" % (p[1], p[2], p[3]) not in have: missing += 1; continue
    m.setdefault(p[0], p)
with open(os.path.join(d, "astcmap.txt.part"), "w") as f:
    for k in sorted(m): f.write("\t".join(m[k]) + "\n")
os.replace(os.path.join(d, "astcmap.txt.part"), os.path.join(d, "astcmap.txt"))
print("astc: %d files in subfolders (%d moved), map %d keys, %d raw lines without ASTC" % (len(have), moved, len(m), missing))
sys.exit(1 if missing else 0)
