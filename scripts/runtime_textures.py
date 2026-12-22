# Textures the game builds at run time with constant content (no game data needed), so the console finds them in the ASTC cache:
#   - the empty 200x150 map section: MapRenderer uploads it once per map section when a world is entered (all pixels 0 while unexplored).
# Writes <hash>_<W>x<H>.rgba into the given folder, hashed like FNA3D does (FNV-like, 8 bytes per step).
# Usage: runtime_textures.py <rgba dir>
import os, struct, sys

def fna3d_hash(b):
    n = len(b); m = (1 << 64) - 1; h = (1469598103934665603 ^ n) & m; i = 0
    while i + 8 <= n:
        h ^= struct.unpack_from("<Q", b, i)[0]; h = (h * 1099511628211) & m; h ^= h >> 32; i += 8
    while i < n:
        h ^= b[i]; h = (h * 1099511628211) & m; i += 1
    return h

TEXTURES = [(200, 150, bytes(200 * 150 * 4))]   # empty map section
if __name__ == "__main__":
    out = sys.argv[1]
    for w, h, data in TEXTURES:
        name = "%016x_%dx%d.rgba" % (fna3d_hash(data), w, h)
        with open(os.path.join(out, name), "wb") as f:
            f.write(data)
        print("runtime texture:", name)
