#!/usr/bin/env python3
# Copies <gamedata>/Content/Images/*.xnb (top level only) to <gamedata>/R36SImages/<group>/, group = FNV-1a(lower-case name) & 127.
# The patched FNA (TitleContainer.OpenStream) reads these copies: exFAT looks names up linearly and Images/ has ~14000 files.
# The originals stay (ReLogic lists them at startup). Usage: images_subdir.py <gamedata>
import os, sys, shutil
g = sys.argv[1]; src = os.path.join(g, "Content", "Images"); dst = os.path.join(g, "R36SImages")
def grupa(n):
    h = 2166136261
    for c in n.lower(): h = ((h ^ ord(c)) * 16777619) & 0xFFFFFFFF
    return "%02x" % (h & 127)
n = c = 0
for f in os.listdir(src):
    p = os.path.join(src, f)
    if not (f.lower().endswith(".xnb") and os.path.isfile(p)): continue
    n += 1; d = os.path.join(dst, grupa(f)); q = os.path.join(d, f)
    if os.path.exists(q) and os.path.getsize(q) == os.path.getsize(p): continue
    os.makedirs(d, exist_ok=True); shutil.copyfile(p, q); c += 1
print("R36SImages: %d files, %d copied, %d groups" % (n, c, len(os.listdir(dst))))
