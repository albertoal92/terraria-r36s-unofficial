// XnbTex: exports the textures of a Terraria Content folder for the ASTC cache, without running the game.
// Usage: mono XnbTex.exe <FNA.dll> export <Images dir> <Fonts dir> <out dir>
//        mono XnbTex.exe <FNA.dll> deflate <in dir> <out dir>   (fonts: LZX -> Deflate XNB, flag 0x20, for fonttrim.py)
//   <out>/rgba/<hash>_<W>x<H>.rgba  raw RGBA of every texture (deduplicated by hash)
//   <out>/astcmap_raw.txt            "<file key>\t<hash>\t<W>\t<H>" for Color textures in Images/
//   <out>/summary.txt                counters
// The hashes are the same ones the patched FNA (R36SCache) and FNA3D compute at runtime:
//   file key = "x" + Hash(whole .xnb file) + "_" + file length   (looked up in astcmap.txt by ContentManager)
//   Color texture  -> Hash(level 0 RGBA, W*H*4)                    (FNA3D SetTextureData2D)
//   DXT1/3/5 level -> Hash(raw DXT level 0); RGBA decoded with FNA's own DxtUtil (FNA3D DXT path)
// Only single-level textures are exported (FNA3D does not use the cache for mipmapped textures).
// FNA internals (LzxDecoder, DxtUtil) are used through reflection, so the output matches FNA exactly.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

static class XnbTex
{
	static ulong Hash(byte[] p, int off, int n)
	{
		ulong h = 1469598103934665603UL ^ (ulong) n;
		int i = 0;
		for (; i + 8 <= n; i += 8)
		{
			h ^= BitConverter.ToUInt64(p, off + i);
			h *= 1099511628211UL;
			h ^= h >> 32;
		}
		for (; i < n; i += 1)
		{
			h ^= p[off + i];
			h *= 1099511628211UL;
		}
		return h;
	}

	static Type lzxType, dxtType;
	static MethodInfo lzxDecompress;
	static readonly Dictionary<int, MethodInfo> dxt = new Dictionary<int, MethodInfo>();

	static byte[] Decompress(byte[] file, string name)
	{
		if (file.Length < 10 || file[0] != 'X' || file[1] != 'N' || file[2] != 'B') throw new Exception("not an XNB file");
		byte version = file[4], flags = file[5];
		if (version != 5 && version != 4) throw new Exception("XNB version " + version);
		int xnbLength = BitConverter.ToInt32(file, 6);
		if (xnbLength != file.Length) throw new Exception("XNB length " + xnbLength + " but file has " + file.Length);
		if ((flags & 0x20) != 0)
		{
			int size = BitConverter.ToInt32(file, 10);
			byte[] o = new byte[size];
			using (var z = new System.IO.Compression.DeflateStream(new MemoryStream(file, 14, file.Length - 14), System.IO.Compression.CompressionMode.Decompress))
			{
				int got = 0, n;
				while (got < size && (n = z.Read(o, got, size - got)) > 0) got += n;
				if (got != size) throw new Exception("deflate: " + got + " of " + size);
			}
			return o;
		}
		if ((flags & 0x80) == 0)
		{
			byte[] o = new byte[file.Length - 10];
			Array.Copy(file, 10, o, 0, o.Length);
			return o;
		}
		int compressedSize = xnbLength - 14;
		int decompressedSize = BitConverter.ToInt32(file, 10);
		var outS = new MemoryStream(new byte[decompressedSize], 0, decompressedSize, true, true);
		var inS = new MemoryStream(file, 14, compressedSize, false, true);
		object dec = Activator.CreateInstance(lzxType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { 16 }, null);
		long pos = 0;
		while (pos < compressedSize)
		{
			int hi = inS.ReadByte(), lo = inS.ReadByte();
			int block = (hi << 8) | lo, frame = 0x8000;
			if (hi == 0xFF)
			{
				hi = lo; lo = (byte) inS.ReadByte(); frame = (hi << 8) | lo;
				hi = (byte) inS.ReadByte(); lo = (byte) inS.ReadByte(); block = (hi << 8) | lo;
				pos += 5;
			}
			else pos += 2;
			if (block == 0 || frame == 0) break;
			lzxDecompress.Invoke(dec, new object[] { inS, block, outS, frame });
			pos += block;
			inS.Seek(pos, SeekOrigin.Begin);
		}
		if (outS.Position != decompressedSize) throw new Exception("LZX: " + outS.Position + " of " + decompressedSize);
		return outS.GetBuffer();
	}

	class Tex { public int Format, W, H, Levels, Size, Off; public byte[] Buf; }

	// Reads the type reader table, then the first object: a Texture2D, or a ReLogic DynamicSpriteFont (one Texture2D per page).
	static List<Tex> ReadTextures(byte[] d, out string kind)
	{
		var r = new BinaryReader(new MemoryStream(d), System.Text.Encoding.UTF8);
		int readers = Read7(r);
		var names = new List<string>();
		for (int i = 0; i < readers; i += 1) { names.Add(r.ReadString().Split(',')[0]); r.ReadInt32(); }
		if (Read7(r) != 0) throw new Exception("unexpected shared resources");
		Func<string, bool> obj = want => { int id = Read7(r); if (id <= 0 || id > names.Count) throw new Exception("bad type id " + id); return names[id - 1].Contains(want); };
		int first = Read7(r);
		if (first <= 0 || first > names.Count) throw new Exception("bad type id " + first);
		kind = names[first - 1];
		var list = new List<Tex>();
		if (kind.EndsWith("Texture2DReader")) { list.Add(Tex2D(r, d)); return list; }
		if (!kind.EndsWith("DynamicSpriteFontReader")) return list;
		r.ReadSingle(); r.ReadInt32(); r.ReadChar();
		int pages = r.ReadInt32();
		for (int p = 0; p < pages; p += 1)
		{
			if (!obj("Texture2DReader")) throw new Exception("font page " + p + ": no Texture2D");
			Tex t = Tex2D(r, d);
			for (int l = 0; l < t.Levels; l += 1) { if (l > 0) r.BaseStream.Seek(r.ReadInt32(), SeekOrigin.Current); }
			list.Add(t);
			if (!obj("ListReader")) throw new Exception("font page " + p + ": glyphs"); r.BaseStream.Seek(16L * r.ReadInt32(), SeekOrigin.Current);
			if (!obj("ListReader")) throw new Exception("font page " + p + ": padding"); r.BaseStream.Seek(16L * r.ReadInt32(), SeekOrigin.Current);
			if (!obj("ListReader")) throw new Exception("font page " + p + ": characters"); int nc = r.ReadInt32(); for (int c = 0; c < nc; c += 1) r.ReadChar();
			if (!obj("ListReader")) throw new Exception("font page " + p + ": kerning"); r.BaseStream.Seek(12L * r.ReadInt32(), SeekOrigin.Current);
		}
		if (r.BaseStream.Position != d.Length) throw new Exception("trailing bytes after font");
		return list;
	}

	// Texture2D fields; leaves the reader after level 0 data
	static Tex Tex2D(BinaryReader r, byte[] d)
	{
		var t = new Tex();
		t.Format = r.ReadInt32(); t.W = r.ReadInt32(); t.H = r.ReadInt32(); t.Levels = r.ReadInt32();
		t.Size = r.ReadInt32(); t.Off = (int) r.BaseStream.Position; t.Buf = d;
		if (t.W <= 0 || t.H <= 0 || t.Levels <= 0 || t.Size < 0 || t.Off + t.Size > d.Length) throw new Exception("bad texture header");
		r.BaseStream.Seek(t.Size, SeekOrigin.Current);
		return t;
	}

	static int Read7(BinaryReader r)
	{
		int v = 0, s = 0; byte b;
		do { b = r.ReadByte(); v |= (b & 0x7F) << s; s += 7; } while ((b & 0x80) != 0);
		return v;
	}

	// every .xnb in <in> -> same name in <out>, decompressed and recompressed with raw Deflate (flag 0x20, read by the patched FNA)
	static int Deflate(string inDir, string outDir)
	{
		Directory.CreateDirectory(outDir);
		int n = 0;
		foreach (string f in Directory.GetFiles(inDir, "*.xnb"))
		{
			byte[] file = File.ReadAllBytes(f);
			byte[] raw;
			try { raw = Decompress(file, f); }
			catch (Exception e) { Console.Error.WriteLine("ERROR: " + Path.GetFileName(f) + ": " + (e.InnerException ?? e).Message); return 1; }
			int len = (file[5] & 0x20) != 0 ? BitConverter.ToInt32(file, 10) : raw.Length;
			var c = new MemoryStream();
			using (var z = new System.IO.Compression.DeflateStream(c, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(raw, 0, len);
			var o = new MemoryStream();
			o.Write(file, 0, 5); o.WriteByte((byte) ((file[5] & ~0xA0) | 0x20));
			o.Write(BitConverter.GetBytes(14 + (int) c.Length), 0, 4); o.Write(BitConverter.GetBytes(len), 0, 4); c.WriteTo(o);
			File.WriteAllBytes(Path.Combine(outDir, Path.GetFileName(f)), o.ToArray());
			n += 1;
		}
		Console.WriteLine("XnbTex deflate: " + n + " files");
		return 0;
	}

	static int Main(string[] a)
	{
		if (a.Length < 4) { Console.Error.WriteLine("usage: XnbTex.exe <FNA.dll> export <Images dir> <Fonts dir> <out dir> | deflate <in> <out>"); return 2; }
		Assembly fna = Assembly.LoadFrom(a[0]);
		lzxType = fna.GetType("Microsoft.Xna.Framework.Content.LzxDecoder");
		dxtType = fna.GetType("Microsoft.Xna.Framework.Graphics.DxtUtil");
		if (lzxType == null || dxtType == null) { Console.Error.WriteLine("ERROR: LzxDecoder/DxtUtil not found in " + a[0]); return 1; }
		lzxDecompress = lzxType.GetMethod("Decompress", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		BindingFlags sf = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		Type[] sig = { typeof(byte[]), typeof(int), typeof(int) };
		dxt[4] = dxtType.GetMethod("DecompressDxt1", sf, null, sig, null);
		dxt[5] = dxtType.GetMethod("DecompressDxt3", sf, null, sig, null);
		dxt[6] = dxtType.GetMethod("DecompressDxt5", sf, null, sig, null);
		if (a[1] == "deflate") return Deflate(a[2], a[3]);
		if (a[1] != "export" || a.Length != 5) { Console.Error.WriteLine("usage: XnbTex.exe <FNA.dll> export <Images dir> <Fonts dir> <out dir> | deflate <in> <out>"); return 2; }
		string outDir = a[4], rgbaDir = Path.Combine(outDir, "rgba");
		Directory.CreateDirectory(rgbaDir);
		var map = new List<string>();
		var written = new HashSet<string>();
		int files = 0, color = 0, dxtN = 0, mip = 0, other = 0, errors = 0;
		var list = new List<KeyValuePair<string, string>>();
		foreach (int k in new[] { 2, 3 })
		{
			string d = a[k].TrimEnd('/');
			if (!Directory.Exists(d)) { Console.Error.WriteLine("ERROR: missing folder " + d); return 1; }
			string[] f = Directory.GetFiles(d, "*.xnb", SearchOption.AllDirectories);
			Array.Sort(f, StringComparer.Ordinal);
			foreach (string x in f) list.Add(new KeyValuePair<string, string>(k == 2 ? "Images" : "Fonts", x.Substring(d.Length + 1)));
		}
		foreach (var item in list)
		{
			files += 1;
			string rel = item.Key + "/" + item.Value;
			try
			{
				byte[] file = File.ReadAllBytes(Path.Combine(item.Key == "Images" ? a[2] : a[3], item.Value));
				string key = "x" + Hash(file, 0, file.Length).ToString("x16") + "_" + file.Length;
				string kind;
				List<Tex> texs = ReadTextures(Decompress(file, rel), out kind);
				if (texs.Count == 0) { other += 1; continue; }
				foreach (Tex t in texs)
				{
					if (t.Levels != 1) { mip += 1; continue; }
					byte[] rgba; ulong h;
					if (t.Format == 0)
					{
						if (t.Size < t.W * t.H * 4) throw new Exception("short Color data");
						h = Hash(t.Buf, t.Off, t.W * t.H * 4);
						rgba = new byte[t.W * t.H * 4]; Array.Copy(t.Buf, t.Off, rgba, 0, rgba.Length);
						if (item.Key == "Images" && kind.EndsWith("Texture2DReader")) map.Add(key + "\t" + h.ToString("x16") + "\t" + t.W + "\t" + t.H);
						color += 1;
					}
					else if (dxt.ContainsKey(t.Format) && dxt[t.Format] != null)
					{
						byte[] raw = new byte[t.Size]; Array.Copy(t.Buf, t.Off, raw, 0, t.Size);
						h = Hash(raw, 0, raw.Length);
						rgba = (byte[]) dxt[t.Format].Invoke(null, new object[] { raw, t.W, t.H });
						dxtN += 1;
					}
					else { other += 1; continue; }
					string name = h.ToString("x16") + "_" + t.W + "x" + t.H;
					if (written.Add(name)) File.WriteAllBytes(Path.Combine(rgbaDir, name + ".rgba"), rgba);
				}
			}
			catch (Exception e)
			{
				errors += 1;
				Console.Error.WriteLine("ERROR: " + rel + ": " + (e is TargetInvocationException && e.InnerException != null ? e.InnerException.Message : e.Message));
			}
			if (files % 2000 == 0) Console.WriteLine("  " + files + "/" + list.Count + " files");
		}
		map.Sort(StringComparer.Ordinal);
		File.WriteAllLines(Path.Combine(outDir, "astcmap_raw.txt"), map.ToArray());
		string s = string.Format("files {0}, color {1}, dxt {2}, mipmapped {3}, other {4}, errors {5}, unique textures {6}, map lines {7}",
			files, color, dxtN, mip, other, errors, written.Count, map.Count);
		File.WriteAllText(Path.Combine(outDir, "summary.txt"), s + "\n");
		Console.WriteLine("XnbTex: " + s);
		return errors == 0 ? 0 : 1;
	}
}
