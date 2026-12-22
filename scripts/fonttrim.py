#!/usr/bin/env python3
"""Removes from the Terraria fonts (Deflate XNB, flag 0x20, see XnbTex deflate) the pages that hold ONLY CJK characters
(about 205 MB of font textures -> 13.5 MB; CJK text then shows the default character).
Usage: fonttrim.py <in dir> <out dir>   (the input is not changed)"""
import sys, os, struct, zlib
def cjk(c): return 0x1100<=c<=0x11FF or 0x2E80<=c<=0xD7FF or 0xF900<=c<=0xFAFF or 0xFE30<=c<=0xFE4F or 0xFF00<=c<=0xFFEF
class R:
    def __init__(s,b): s.b=b; s.o=0
    def take(s,n):
        assert n>=0 and s.o+n<=len(s.b),"read past the end of the file"; v=s.b[s.o:s.o+n]; s.o+=n; return v
    def i(s): return struct.unpack('<i',s.take(4))[0]
    def v(s):
        r=sh=0
        while True:
            x=s.take(1)[0]; r|=(x&127)<<sh; sh+=7
            if x<128: return r
    def ch(s):
        f=s.b[s.o]; n=1 if f<0x80 else 2 if f<0xE0 else 3
        return ord(s.take(n).decode('utf-8','surrogatepass'))
def trim(src,dst):
    d=open(src,'rb').read(); assert d[:3]==b'XNB' and d[5]&0x20,"not a Deflate XNB"
    assert struct.unpack_from('<i',d,6)[0]==len(d)
    n=struct.unpack_from('<i',d,10)[0]; raw=zlib.decompress(d[14:],-15); assert len(raw)==n
    r=R(raw); names=[]
    for _ in range(r.v()): names.append(r.take(r.v()).decode()); r.i()
    assert r.v()==0,"unexpected shared resources"
    def typ(s): t=r.v(); assert t and s in names[t-1],(t,s,names)
    typ('DynamicSpriteFontReader'); r.take(8); dflt=r.ch(); cnt=r.o; num=r.i(); start=r.o
    keep=[]; kb=tb=0; kc=0; hasd=False
    for _ in range(num):
        a=r.o; typ('Texture2DReader'); r.take(12); tex=0
        for _ in range(r.i()): z=r.i(); r.take(z); tex+=z
        typ('ListReader'); g=r.i(); r.take(16*g)
        typ('ListReader'); g2=r.i(); r.take(16*g2)
        typ('ListReader'); cs=[r.ch() for _ in range(r.i())]
        typ('ListReader'); g3=r.i(); r.take(12*g3)
        assert g==g2==g3==len(cs)
        tb+=tex
        if not all(cjk(c) for c in cs) or dflt in cs: keep.append(raw[a:r.o]); kb+=tex; kc+=len(cs); hasd|=dflt in cs
    assert r.o==len(raw),"trailing bytes"; assert hasd,"the default character would be lost"
    out=raw[:cnt]+struct.pack('<i',len(keep))+b''.join(keep)
    z=zlib.compressobj(9,zlib.DEFLATED,-15); c=z.compress(out)+z.flush()
    open(dst,'wb').write(d[:6]+struct.pack('<ii',14+len(c),len(out))+c)
    print(f"{os.path.basename(src):18} pages {num}->{len(keep)}  texture {tb/2**20:.1f}->{kb/2**20:.1f} MB  characters kept {kc}")
if __name__=='__main__':
    os.makedirs(sys.argv[2],exist_ok=True)
    for f in sorted(os.listdir(sys.argv[1])):
        if f.endswith('.xnb'): trim(os.path.join(sys.argv[1],f),os.path.join(sys.argv[2],f))
