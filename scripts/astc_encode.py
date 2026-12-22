# Encodes every <hash>_<W>x<H>.rgba in SRC to DST/<hash>_<W>x<H>.astc with astcenc (-medium; 4x4 below 1 MB, 5x5 below 4 MB, else 6x6).
# Usage: astc_encode.py <rgba dir> <astc dir> <astcenc binary>
import os, sys, re, struct, zlib, subprocess, tempfile
from multiprocessing import Pool

SRC, DST, ENC = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(DST, exist_ok=True)

def block_for(nbytes):
    if nbytes < 1048576: return "4x4"
    if nbytes < 4194304: return "5x5"
    return "6x6"

def write_png(path, w, h, data):
    row = w * 4
    raw = b"".join(b"\x00" + data[y*row:(y+1)*row] for y in range(h))
    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw, 1)))
        f.write(chunk(b"IEND", b""))

def work(name):
    m = re.match(r"([0-9a-f]{16})_(\d+)x(\d+)\.rgba$", name)
    if not m: return ("skip", name)
    w, h = int(m.group(2)), int(m.group(3))
    out = os.path.join(DST, name[:-5] + ".astc")
    if os.path.exists(out): return ("exists", name)
    data = open(os.path.join(SRC, name), "rb").read()
    if len(data) != w * h * 4: return ("wrong size", name)
    fd, png = tempfile.mkstemp(suffix=".png"); os.close(fd)
    try:
        write_png(png, w, h, data)
        r = subprocess.run([ENC, "-cl", png, out[:-5] + ".part.astc", block_for(len(data)), "-medium", "-j", "1", "-silent"],
                           capture_output=True, text=True)
        if r.returncode != 0: return ("error", name + " " + r.stderr.strip()[:200])
        os.rename(out[:-5] + ".part.astc", out)
        return ("ok", name)
    finally:
        os.remove(png)

if __name__ == "__main__":
    names = sorted(n for n in os.listdir(SRC) if n.endswith(".rgba"))
    stats = {}
    with Pool(os.cpu_count()) as p:
        for i, (st, n) in enumerate(p.imap_unordered(work, names), 1):
            stats[st] = stats.get(st, 0) + 1
            if st not in ("ok", "exists"): print(st, n)
            if i % 2000 == 0: print("%d/%d" % (i, len(names)), flush=True)
    print("astcenc:", stats)
    sys.exit(0 if set(stats) <= {"ok", "exists"} else 1)
