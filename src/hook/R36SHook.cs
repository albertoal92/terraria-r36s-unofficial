/* R36S: carlige apelate din Terraria.exe (inserate de HookPatch.cs) */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Terraria;

namespace R36S
{
	public static class Hook
	{
		static bool On(string n, bool def)
		{
			string v = Environment.GetEnvironmentVariable(n);
			return string.IsNullOrEmpty(v) ? def : v != "0";
		}
		// optimizari (implicit pornite; =0 le opreste pentru comparatie)
		static readonly bool noStats = On("R36S_NOSTATS", true);
		static readonly bool fitWorld = On("R36S_FITWORLD", true);
		// doar pentru banc / diagnostic
		static readonly bool prof = On("R36S_STAGES", false);
		static readonly string bot = Environment.GetEnvironmentVariable("R36S_BOT");

		// blocurile tinute in texturi si in modul Retro (altfel redesenate la fiecare cadru)
		static readonly bool cacheTiles = On("R36S_CACHETILES", false);
		public static bool CacheTiles() { return cacheTiles; }

		// sfarsitul lui Main..cctor: rezolutia minima (jocul cere 800x600)
		public static void Init()
		{
			string r = Environment.GetEnvironmentVariable("R36S_MINRES");
			int w, h; string[] p = (r ?? "").Split('x');
			if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w >= 320 && h >= 240)
			{
				Main.minScreenW = w; Main.minScreenH = h;
			}
		}

		// interfata jocului e gandita pentru minim 800x600: pe ecrane mai mici se micsoreaza cat sa incapa
		static readonly bool uiFit = On("R36S_UIFIT", true);
		static float Fit()
		{
			return Math.Min(1f, Math.Min(Terraria.GameInput.PlayerInput.RealScreenWidth / 800f, Terraria.GameInput.PlayerInput.RealScreenHeight / 600f));
		}
		// Main.PreDrawMenu: scara meniului
		public static float MenuScale(float v) { float f = uiFit ? Fit() : 1f; return f < 1f ? f : v; }
		// Main.TryPickingDefaultUIScale: scara aleasa automat la prima pornire (original 480/1080*1.1 = 0.49)
		public static float DefaultScale(float v) { return uiFit ? Math.Max(v, Fit()) : v; }

		// tur foto prin ecrane (doar banc): R36S_TOUR=director, R36S_MENUS=lista de meniuri
		static readonly string tour = Environment.GetEnvironmentVariable("R36S_TOUR");
		static readonly string capDir = Environment.GetEnvironmentVariable("R36S_FAZECAP") ?? tour; // capturi la fiecare faza (doar banc)
		static int tf, mi, qf; static string[] menus; static bool saving;
		static readonly int step = int.Parse(Environment.GetEnvironmentVariable("R36S_TOURSTEP") ?? "100"); // cadre intre capturi
		static readonly bool quit = On("R36S_QUIT", false);
		static void Cap(string f)
		{
			Microsoft.Xna.Framework.Graphics.GraphicsDevice g = Main.instance.GraphicsDevice;
			int w = g.PresentationParameters.BackBufferWidth, h = g.PresentationParameters.BackBufferHeight;
			Microsoft.Xna.Framework.Color[] c = new Microsoft.Xna.Framework.Color[w * h];
			g.GetBackBufferData(c);
			for (int i = 0; i < c.Length; i += 1) c[i].A = 255;
			using (Microsoft.Xna.Framework.Graphics.Texture2D t = new Microsoft.Xna.Framework.Graphics.Texture2D(g, w, h))
			using (System.IO.FileStream o = System.IO.File.Create(System.IO.Path.Combine(capDir, f + ".png"))) { t.SetData(c); t.SaveAsPng(o, w, h); }
			Console.WriteLine("R36S TUR " + f + " scara " + Main.UIScale);
		}
		static void Done() { System.IO.File.WriteAllText(System.IO.Path.Combine(tour, "gata"), "ok"); }
		static void Tour()
		{
			if (!Terraria.GameInput.PlayerInput.UsingGamepad) Terraria.GameInput.PlayerInput.CurrentInputMode = Terraria.GameInput.InputMode.XBoxGamepad;
			if (saving) // dupa SaveAndQuit: asteapta meniul principal, apoi iesire normala
			{
				if (Main.gameMenu && Main.menuMode == 0 && ++qf > Math.Min(30, step)) { saving = false; Done(); Main.instance.Exit(); }
				return;
			}
			string ml = Environment.GetEnvironmentVariable("R36S_MENUS");
			if (Main.gameMenu)
			{
				if (string.IsNullOrEmpty(ml)) return;
				if (menus == null) { if (Main.showSplash || Main.menuMode != 0) return; menus = ml.Split(','); }
				if (mi >= menus.Length) return;
				tf += 1;
				int m = int.Parse(menus[mi]);
				if (tf == 1) { if (m == -1) Main.OpenCharacterSelectUI(); else if (m == -2) Main.OpenWorldSelectUI(); else Main.menuMode = m; }
				if (tf < 60) return;
				Cap("meniu" + m); tf = 0; mi += 1;
				if (mi >= menus.Length) Done();
				return;
			}
			Player p = Main.LocalPlayer;
			if (p.dead) { p.respawnTimer = 1; return; }
			tf += 1;
			if (tf == 2 * step) Cap("lume");
			if (tf == 2 * step + 1) Main.playerInventory = true;
			if (tf == 3 * step) Cap("inventar");
			if (tf == 3 * step + 1) { Main.playerInventory = false; IngameOptions.Open(); }
			if (tf == 4 * step) { Cap("setari"); if (!quit) Done(); else { IngameOptions.Close(); saving = true; WorldGen.SaveAndQuit(); } }
		}

		// captura de control (doar banc)
		static readonly string shot = Environment.GetEnvironmentVariable("R36S_SHOT");
		static int worldFrames;
		static void Shot()
		{
			worldFrames += 1;
			if (shot == null || worldFrames != 200) return;
			Microsoft.Xna.Framework.Graphics.GraphicsDevice g = Main.instance.GraphicsDevice;
			int w = g.PresentationParameters.BackBufferWidth, h = g.PresentationParameters.BackBufferHeight;
			Microsoft.Xna.Framework.Color[] c = new Microsoft.Xna.Framework.Color[w * h];
			g.GetBackBufferData(c);
			for (int i = 0; i < c.Length; i += 1) c[i].A = 255;
			using (Microsoft.Xna.Framework.Graphics.Texture2D t = new Microsoft.Xna.Framework.Graphics.Texture2D(g, w, h))
			using (System.IO.FileStream f = System.IO.File.Create(shot)) { t.SetData(c); t.SaveAsPng(f, w, h); }
		}

		// TimeLogger.DataSeries.StartNextFrame: true = sari peste sortari
		public static bool SkipStats() { return noStats; }

		class Acc { public long t; public int n; }
		static readonly Dictionary<TimeLogger.TimeLogData, Acc> acc = new Dictionary<TimeLogger.TimeLogData, Acc>();

		// TimeLogData.Add: true = nu mai pastra istoricul
		public static bool AddStat(TimeLogger.TimeLogData d, int ticks)
		{
			if (prof && !Main.gameMenu)
			{
				Acc a;
				lock (acc)
				{
					if (!acc.TryGetValue(d, out a)) acc[d] = a = new Acc();
					a.t += ticks; a.n += 1;
				}
			}
			return noStats;
		}

		// .NET 8: fara precompilarea fortata a tuturor claselor (unele exista doar pe Windows)
		static readonly bool net = Type.GetType("Mono.Runtime") == null;
		public static bool SkipForce() { return net; }
		// .NET 8: dupa incarcarea lumii, memoria eliberata se da inapoi sistemului (3 = GCCollectionMode.Aggressive)
		static readonly bool compact = On("R36S_COMPACT", true);
		// pe firul care incarca lumea, chiar inainte sa apara (WorldGen.playWorldCallBack): pauza compactarii cade pe ecranul de
		// incarcare, nu in lume
		static bool compacted;
		public static void PreEnter() { SlimPlayers(); Compact(); compacted = net && compact; }

		// single player: din cei 256 de jucatori (fiecare ~600 de Item, ~250 KB) e activ doar cel local; 255 e "lumea".
		// Sloturile inactive 0..254 (in afara de cel local) primesc acelasi jucator gol => ~65 MB mai putin. R36S_JUCATORI=0 opreste.
		static Player dummy;
		static void SlimPlayers()
		{
			if (!On("R36S_JUCATORI", true) || Main.netMode != 0) return;
			if (dummy == null) { dummy = new Player(); dummy.whoAmI = 254; }
			int n = 0;
			for (int i = 0; i < 255; i++)
			{
				if (i == Main.myPlayer || Main.player[i] == dummy) continue;
				if (Main.player[i] != null && Main.player[i].active) continue;
				Main.player[i] = dummy; n++;
			}
			Console.WriteLine("R36S JUCATORI: " + n + " sloturi inactive impart un singur jucator gol");
		}
		static void Compact()
		{
			if (!net || !compact) return;
			System.Reflection.MethodInfo m = typeof(GC).GetMethod("Collect", new Type[] { typeof(int), typeof(GCCollectionMode), typeof(bool), typeof(bool) });
			if (m == null) return;
			Stopwatch w = Stopwatch.StartNew();
			m.Invoke(null, new object[] { 2, (GCCollectionMode) 3, true, true });
			Console.WriteLine("R36S COMPACTARE " + w.ElapsedMilliseconds + " ms, heap " + GC.GetTotalMemory(false) / 1048576 + " MB");
		}

		// oprire din butoane (SIGTERM, anuntat de Host.cs): salveaza lumea si personajul, apoi iesire normala
		public static volatile bool ExitReq;
		static int exitStep;
		static void Leave()
		{
			if (Main.gameMenu && Main.menuMode == 10) return; // se incarca sau se salveaza: asteapta
			if (exitStep == 0 && !Main.gameMenu)
			{
				exitStep = 1; TexInv("iesire"); PreLearn("iesire"); Console.WriteLine("R36S IESIRE: salvez"); WorldGen.SaveAndQuit(); return;
			}
			if (exitStep == 2) return;
			Console.WriteLine(exitStep == 1 ? "R36S IESIRE: salvat" : "R36S IESIRE: din meniu");
			exitStep = 2; Main.instance.Exit();
		}

		// timpul fiecarui strat al interfetei (GameInterfaceLayer.Draw), afisat cu "UI:" in liniile ETAPE
		static readonly Dictionary<string, Acc> ui = new Dictionary<string, Acc>();
		public static long UiT0() { return prof ? Stopwatch.GetTimestamp() : 0; }
		public static void UiT1(Terraria.UI.GameInterfaceLayer l, long t0)
		{
			if (t0 == 0 || Main.gameMenu) return;
			long d = Stopwatch.GetTimestamp() - t0; Acc a;
			if (!ui.TryGetValue(l.Name, out a)) ui[l.Name] = a = new Acc();
			a.t += d; a.n += 1;
		}

		// Main.RenderToTargets: true = facut aici. Cu "split", peretii, blocurile si blocurile2 se redeseneaza in 3 cadre
		// diferite (renderCount 3, 4, 5) in loc de unul singur (cadrul acela costa ~26 ms pe consola fata de ~11 ms)
		static bool split = On("R36S_SPLIT", false);
		public static bool Split() { return split; }

		// stelele au 4 texturi alese la intamplare: SpriteBatch face cate un apel GL la fiecare schimbare (~400/cadru noaptea,
		// ~5 ms pe Mali). Ordonate dupa textura raman 4 apeluri. Ordinea nu se vede (stele mici, rar suprapuse).
		static readonly bool stele = On("R36S_STELE", true);
		// Main.DrawInventory recalcula lista de retete la FIECARE cadru (inventar + cuferele din jur + conditii de mediu).
		// Acum: imediat ce se schimba inventarul / obiectul din mana / filtrul / cufarul deschis, altfel o data la 10 cadre.
		// Crafting-ul verifica oricum ingredientele cand fabrica (CraftingRequests.CanCraftLocally). R36S_RETETE=0 opreste.
		static readonly bool recRar = On("R36S_RETETE", true);
		static int recFrames, recSig;
		public static void Recipes()
		{
			Player p = Main.LocalPlayer;
			if (!recRar || p == null || p.chest != -1) { recFrames = 0; Recipe.UpdateRecipeList(); return; }
			int h = 17;
			Item[] inv = p.inventory;
			for (int i = 0; i < 58 && i < inv.Length; i += 1)
			{
				Item it = inv[i];
				h = h * 31 + it.type; h = h * 31 + it.stack;
			}
			h = h * 31 + Main.mouseItem.type; h = h * 31 + Main.mouseItem.stack;
			h = h * 31 + Main.guideItem.type; h = h * 31 + Main.guideItem.stack;
			object f = Terraria.UI.CraftingUI.RecipeFilterHack;
			h = h * 31 + (f == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(f));
			h = h * 31 + (Terraria.GameContent.CraftingRequests.HasPendingRequests ? 1 : 0);
			if (h != recSig || ++recFrames >= 10 || recFrames < 0)
			{
				recSig = h; recFrames = 0;
				Recipe.UpdateRecipeList();
			}
		}

		public static void Stars()
		{
			if (!stele) return;
			Star[] s = Main.star; int n = Math.Min(Main.numStars, s.Length);
			for (int i = 1; i < n; i++)
			{
				if (Ty(s[i - 1]) <= Ty(s[i])) continue;
				for (int k = i; k < n; k++)   // sortare prin insertie, stabila; aproape mereu deja ordonat
				{
					Star x = s[k]; int t = Ty(x), j = k - 1;
					while (j >= 0 && Ty(s[j]) > t) { s[j + 1] = s[j]; j--; }
					s[j + 1] = x;
				}
				return;
			}
		}
		static int Ty(Star x) { return x == null ? int.MaxValue : x.type; }

		// efectele sonore (863, ~185 MB) se incarcau toate la pornire; pe consola memoria in plus ajungea in swap (sacadari).
		// Acum: cerute fara incarcare (LegacySoundPlayer.Load), incarcate la prima folosire (orice .Value din LegacySoundPlayer).
		static readonly bool sndLazy = On("R36S_SUNET_LENES", true);
		static int sndN; static long sndT;
		public static int SndMode(int mode) { return sndLazy ? 0 : mode; }   // 0 = DoNotLoad
		// inventar: texturile incarcate din depozitul ReLogic, pe grupe (Images/Item_12 -> Item), in megapixeli
		// inventarul texturilor (diagnostic ASTC): parcurge toate cele ~22000 de resurse prin reflectie => doar cu R36S_TEXINV=1
		static readonly bool texInvOn = On("R36S_TEXINV", false);
		public static void TexInv(string unde)
		{
			if (!texInvOn) return;
			long t0 = Stopwatch.GetTimestamp();
			try { TexInv2(unde); } finally { Console.WriteLine("R36S TEXTURI " + unde + ": inventar in " + ((Stopwatch.GetTimestamp() - t0) * 1000 / Stopwatch.Frequency) + " ms"); }
		}
		static void TexInv2(string unde)
		{
			try
			{
				object rep = Main.Assets;
				var fi = rep.GetType().GetField("_assets", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
				var dict = (System.Collections.IDictionary) fi.GetValue(rep);
				var g = new Dictionary<string, double[]>(); int n = 0, ne = 0; double tot = 0;
				foreach (System.Collections.DictionaryEntry e in dict)
				{
					object a = e.Value; var pv = a.GetType().GetProperty("Value"); var pl = a.GetType().GetProperty("IsLoaded");
					if (pv == null || pl == null || !(bool) pl.GetValue(a)) { ne++; continue; }
					var t = pv.GetValue(a) as Microsoft.Xna.Framework.Graphics.Texture2D; if (t == null) continue;
					string k = (string) e.Key; int s = k.LastIndexOfAny(new[] { '/', '\\' }); string b = s >= 0 ? k.Substring(s + 1) : k;
					int u = b.IndexOf('_'); string grp = (s >= 0 ? k.Substring(0, s) + "/" : "") + (u > 0 ? b.Substring(0, u) : b);
					double mp = (double) t.Width * t.Height / 1e6; n++; tot += mp;
					if (!g.TryGetValue(grp, out var v)) g[grp] = v = new double[2]; v[0] += 1; v[1] += mp;
				}
				var sb = new StringBuilder("R36S TEXTURI " + unde + ": " + n + " incarcate, " + tot.ToString("0.0") + " MPix (" + ne + " neincarcate) |");
				var l = new List<KeyValuePair<string, double[]>>(g); l.Sort((x, y) => y.Value[1].CompareTo(x.Value[1]));
				for (int i = 0; i < l.Count && i < 14; i++) sb.Append(" " + l[i].Key + " " + l[i].Value[0] + "/" + l[i].Value[1].ToString("0.0"));
				Console.WriteLine(sb.ToString());
			}
			catch (Exception e) { Console.WriteLine("R36S TEXTURI: " + e.Message); }
		}
		// doar pe PC (R36S_TEXTOT=1): incarca o data toate texturile din Content/Images, ca FNA3D (TEXDUMP) sa le salveze si
		// FNA (R36S_MAPFILE) sa scrie harta completa pentru cache-ul ASTC; ContentManager separat, golit la 100 de texturi
		public static void TexTot()
		{
			string[] f = System.IO.Directory.GetFiles("Content/Images", "*.xnb", System.IO.SearchOption.AllDirectories);
			Array.Sort(f, StringComparer.Ordinal);
			Console.WriteLine("R36S TEXTOT: " + f.Length + " fisiere");
			var cm = new Microsoft.Xna.Framework.Content.ContentManager(Main.instance.Content.ServiceProvider, "Content");
			int ok = 0, bad = 0;
			for (int i = 0; i < f.Length; i++)
			{
				string n = f[i].Substring("Content/".Length); n = n.Substring(0, n.Length - 4).Replace('\\', '/');
				try { cm.Load<Microsoft.Xna.Framework.Graphics.Texture2D>(n); ok++; } catch { bad++; }
				if ((i + 1) % 100 == 0) { cm.Unload(); cm = new Microsoft.Xna.Framework.Content.ContentManager(Main.instance.Content.ServiceProvider, "Content"); }
				if ((i + 1) % 1000 == 0) Console.WriteLine("R36S TEXTOT: " + (i + 1) + " (ok " + ok + ", altele " + bad + ")");
			}
			cm.Unload();
			Console.WriteLine("R36S TEXTOT gata: ok " + ok + ", altele " + bad);
		}
		class RefEq : IEqualityComparer<object>
		{
			bool IEqualityComparer<object>.Equals(object x, object y) { return ReferenceEquals(x, y); }
			int IEqualityComparer<object>.GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
		}
		// inventar memorie (R36S_MEMINV=1, doar pe PC): cele mai mari tablouri tinute de campuri statice din Terraria.exe
		// (si de campurile obiectelor tinute static, un nivel); marime aproximativa = elemente x marimea elementului
		public static void MemInv()
		{
			var BF = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
			var res = new List<KeyValuePair<string, long>>(); var seen = new HashSet<object>(new RefEq());
			Func<Array, long> sz = a =>
			{
				Type e = a.GetType().GetElementType(); long es = 8;
				if (e.IsValueType) { try { es = System.Runtime.InteropServices.Marshal.SizeOf(e.IsEnum ? Enum.GetUnderlyingType(e) : e); } catch { es = 8; } }
				return a.LongLength * es;
			};
			Action<string, object, int> visit = null;
			visit = (name, v, depth) =>
			{
				if (v == null || v is string || v is Type || !seen.Add(v)) return;
				Array arr = v as Array; if (arr != null) { long b = sz(arr); if (b > 1000000) res.Add(new KeyValuePair<string, long>(name + " " + arr.GetType().Name + "[" + arr.LongLength + "]", b)); return; }
				if (depth == 0) return;
				Type t = v.GetType(); if (t.Assembly != typeof(Main).Assembly) return;
				foreach (var f in t.GetFields(BF & ~System.Reflection.BindingFlags.Static)) { try { visit(name + "." + f.Name, f.GetValue(v), depth - 1); } catch { } }
			};
			foreach (Type t in typeof(Main).Assembly.GetTypes())
			{
				if (t.ContainsGenericParameters) continue;
				foreach (var f in t.GetFields(BF & ~System.Reflection.BindingFlags.Instance))
				{ if (f.IsLiteral) continue; try { visit(t.Name + "." + f.Name, f.GetValue(null), 2); } catch { } }
			}
			res.Sort((a, b) => b.Value.CompareTo(a.Value)); long tot = 0; foreach (var r in res) tot += r.Value;
			var sb = new StringBuilder("R36S MEMORIE: tablouri mari " + (tot >> 20) + " MB, heap " + (GC.GetTotalMemory(false) >> 20) + " MB |");
			for (int i = 0; i < res.Count && i < 30; i++) sb.Append(" " + res[i].Key + " " + (res[i].Value >> 20) + "MB;");
			Console.WriteLine(sb.ToString());
		}
		public static Microsoft.Xna.Framework.Audio.SoundEffect Snd(ReLogic.Content.Asset<Microsoft.Xna.Framework.Audio.SoundEffect> a)
		{
			if (a != null && a.State == ReLogic.Content.AssetState.NotLoaded && a.Name.Length > 0)
			{
				long t0 = Stopwatch.GetTimestamp();
				try { Main.Assets.Request<Microsoft.Xna.Framework.Audio.SoundEffect>(a.Name, ReLogic.Content.AssetRequestMode.ImmediateLoad); }
				catch (Exception e) { Console.WriteLine("R36S SUNET: nu pot incarca " + a.Name + ": " + e.Message); }
				sndT += Stopwatch.GetTimestamp() - t0; sndN++;
				if (sndN <= 3 || (sndN & 31) == 0) Console.WriteLine("R36S SUNET: " + sndN + " efecte incarcate la cerere (ultimul " + a.Name + ", " + (a.IsLoaded ? "ok" : "ESEC") + "), total " + (sndT * 1000 / Stopwatch.Frequency) + " ms");
			}
			return a.Value;
		}
		static Action rWater, rBackWater, rBack, rWalls, rTiles, rTiles2;
		public static bool Targets()
		{
			if (!split) return false;
			Main m = Main.instance;
			if (rWater == null) { rWater = m.RenderWater; rBackWater = m.RenderBackgroundWater; rBack = m.RenderBackground; rWalls = m.RenderWallsAndBlacks; rTiles = m.RenderTiles; rTiles2 = m.RenderTiles2; }
			if (!Main.render) return true;
			int c = Main.renderCount; bool now = Main.renderNow;
			if (now || c == 1) Main.waterTarget.UpdateContent(rWater);
			if (now || c == 2) { Main.backWaterTarget.UpdateContent(rBackWater); Main.backgroundTargetSwap.UpdateContent(rBack); Main.backgroundTargetSwapPending = true; }
			if (now || c == 3) Main.wallTarget.UpdateContent(rWalls);
			if (now || c == 4) Main.tileTarget.UpdateContent(rTiles);
			if (now || c == 5) Main.tile2Target.UpdateContent(rTiles2);
			if (Main.tileTarget.IsPartiallyOffscreen) Main.tileTarget.UpdateContent(rTiles);
			if (Main.tile2Target.IsPartiallyOffscreen) Main.tile2Target.UpdateContent(rTiles2);
			if (Main.backWaterTarget.IsPartiallyOffscreen) Main.backWaterTarget.UpdateContent(rBackWater);
			if (Main.backgroundTarget.IsPartiallyOffscreen) { m.ApplyPendingBackgroundTargetSwap(); if (Main.backgroundTarget.IsPartiallyOffscreen) Main.backgroundTarget.UpdateContent(rBack); }
			if (Main.wallTarget.IsPartiallyOffscreen) Main.wallTarget.UpdateContent(rWalls);
			if (Main.waterTarget.IsPartiallyOffscreen) Main.waterTarget.UpdateContent(rWater);
			return true;
		}

		// R36S_FAZE="0,S": in lume, schimba la 10 s variantele si scrie "R36S FAZA" (S = split). Ca sa le compare consola intr-o singura sesiune
		static readonly string[] faze = (Environment.GetEnvironmentVariable("R36S_FAZE") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
		static int fz, fzN, fzLent, fzCap; static long fzT, fzLast, fzMax;
		static void Faze()
		{
			long now = Stopwatch.GetTimestamp(), f = Stopwatch.Frequency;
			if (fzT == 0) { fzT = fzLast = now; Aplica(); return; }
			long d = now - fzLast; fzLast = now; fzN += 1; if (d > fzMax) fzMax = d; if (d * 1000 > f * 25) fzLent += 1;
			if (capDir != null && fzN == 150) Cap("faza" + (++fzCap) + "-" + faze[fz]);
			if (now - fzT < f * 10) return;
			Console.WriteLine("R36S FAZA " + faze[fz] + ": " + (fzN * (double) f / (now - fzT)).ToString("F1") + " FPS, cadru max " + (fzMax * 1000.0 / f).ToString("F0") + " ms, peste 25 ms: " + fzLent);
			fz = (fz + 1) % faze.Length; fzN = fzLent = 0; fzMax = 0; fzT = now; Aplica();
		}
		// marginea tintelor (implicit 192 px) si a iluminarii Retro (23 / 18 patratele); R36S_MARGINE / R36S_LUMINA, sau fazele M / L
		static readonly int margEnv = int.Parse(Environment.GetEnvironmentVariable("R36S_MARGINE") ?? "0"), lumEnv = int.Parse(Environment.GetEnvironmentVariable("R36S_LUMINA") ?? "0");
		static int marg = margEnv, lum = lumEnv;
		public static int Margin(int v) { return marg > 0 ? marg : v; }
		public static int LightMargin(int v) { return lum > 0 ? lum : v; }
		public static int LightMargin2(int v) { return lum > 0 ? Math.Max(1, lum - 5) : v; }
		static void Aplica()
		{
			string p = faze[fz]; split = p.Contains("S"); lum = p.Contains("L") ? (lumEnv > 0 ? lumEnv : 14) : 0;
			int m = p.Contains("M") ? (margEnv > 0 ? margEnv : 96) : 0;
			if (m != marg) { marg = m; Main.instance.InitTargets(); }
		}

		static bool wasMenu = true;
		static int frames;
		static long last;

		// timp de la pornirea procesului (pornirea pe consola: "R36S CEAS meniu/lume")
		static bool meniuVazut;
		static void Ceas(string ce)
		{
			try { Console.WriteLine("R36S CEAS " + ce + ": " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds.ToString("0.0") + " s de la pornire"); } catch { }
		}
		// Incalzire: metodele pe care .NET le compila pe firul principal in joc (instante generice pe tipuri din Terraria, nepregatite
		// de ReadyToRun) sunt compilate dinainte, pe un fir de fundal, cat sta jucatorul in meniu. Lista: net8/incalzire.txt
		// (patcher/incalzire_lista.py, din bancul cu R36S_JITLOG=0). R36S_INCALZIRE=0 opreste; altfel calea listei.
		static void Warm()
		{
			string f = Environment.GetEnvironmentVariable("R36S_INCALZIRE");
			if (string.IsNullOrEmpty(f) || f == "0" || !System.IO.File.Exists(f)) return;
			System.Threading.Thread th = new System.Threading.Thread(() =>
			{
				long t0 = Stopwatch.GetTimestamp(); int ok = 0, fara = 0, err = 0;
				try
				{
					foreach (string l in System.IO.File.ReadAllLines(f))
					{
						int tab = l.IndexOf('\t'); if (tab <= 0) continue;
						Type t = null;
						try { t = WarmType(l.Substring(0, tab)); } catch (Exception) { t = null; }
						if (t == null) { fara += 1; continue; }
						string m = l.Substring(tab + 1);
						System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
							| System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
						List<System.Reflection.MethodBase> ms = new List<System.Reflection.MethodBase>();
						if (m == ".ctor") ms.AddRange(t.GetConstructors(bf));
						else foreach (System.Reflection.MethodInfo mi in t.GetMethods(bf)) if (mi.Name == m && !mi.IsGenericMethodDefinition && !mi.IsAbstract) ms.Add(mi);
						if (ms.Count == 0) { fara += 1; continue; }
						foreach (System.Reflection.MethodBase mb in ms)
						{
							try
							{
								if (t.IsGenericType)
								{
									Type[] ga = t.GetGenericArguments(); RuntimeTypeHandle[] h = new RuntimeTypeHandle[ga.Length];
									for (int i = 0; i < ga.Length; i += 1) h[i] = ga[i].TypeHandle;
									System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(mb.MethodHandle, h);
								}
								else System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(mb.MethodHandle);
								ok += 1;
							}
							catch (Exception) { err += 1; }
						}
					}
				}
				catch (Exception e) { Console.WriteLine("R36S INCALZIRE: eroare " + e.Message); }
				Console.WriteLine("R36S INCALZIRE: " + ok + " metode pregatite, " + fara + " negasite, " + err + " esuate, in "
					+ ((Stopwatch.GetTimestamp() - t0) * 1000 / Stopwatch.Frequency) + " ms (fir de fundal)");
			});
			th.IsBackground = true; th.Priority = System.Threading.ThreadPriority.BelowNormal; th.Name = "R36S incalzire";
			th.Start();
		}
		static Type WarmType(string s)
		{
			int b = s.IndexOf('[');
			if (b < 0) return WarmFind(s == "System.__Canon" ? "System.Object" : s);
			Type g = WarmFind(s.Substring(0, b)); if (g == null || !s.EndsWith("]")) return null;
			List<string> args = new List<string>(); int d = 0, st = b + 1;
			for (int i = b + 1; i < s.Length - 1; i += 1)
			{
				char c = s[i];
				if (c == '[') d += 1; else if (c == ']') d -= 1;
				else if (c == ',' && d == 0) { args.Add(s.Substring(st, i - st)); st = i + 1; }
			}
			args.Add(s.Substring(st, s.Length - 1 - st));
			Type[] a = new Type[args.Count];
			for (int i = 0; i < a.Length; i += 1) { a[i] = WarmType(args[i].Trim()); if (a[i] == null) return null; }
			return g.MakeGenericType(a);
		}
		static readonly Dictionary<string, Type> warmTypes = new Dictionary<string, Type>();
		static Type WarmFind(string n)
		{
			Type t;
			if (warmTypes.TryGetValue(n, out t)) return t;
			foreach (System.Reflection.Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
			{
				try { t = asm.GetType(n, false); } catch (Exception) { t = null; }
				if (t != null) break;
			}
			warmTypes[n] = t;
			return t;
		}

		// Preincarcare invatata: texturile incarcate in lume (fundaluri, rasarit/apus, iconite din inventar...) costa 10-35 ms fiecare
		// pe consola la prima folosire => sacadari. La iesire se noteaza in R36S_PREINCARCARE (savedata/preincarcare.txt) cele aparute
		// dupa meniu; data viitoare se incarca dinainte pe firul principal: in meniu ~4 ms pe cadru, in ecranul de incarcare ~12 ms.
		static readonly string preFile = Environment.GetEnvironmentVariable("R36S_PREINCARCARE");
		static readonly bool preOn = !string.IsNullOrEmpty(preFile) && preFile != "0";
		static HashSet<string> preMenu; static List<string> preQ; static int preIdx, preOk; static long preTicks; static bool preDone;
		static System.Collections.IDictionary AssetDict()
		{
			object rep = Main.Assets;
			var fi = rep.GetType().GetField("_assets", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			return (System.Collections.IDictionary) fi.GetValue(rep);
		}
		static HashSet<string> LoadedTextures()
		{
			HashSet<string> h = new HashSet<string>();
			object rep = Main.Assets;
			object lk = rep.GetType().GetField("_requestLock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(rep);
			lock (lk)
				foreach (System.Collections.DictionaryEntry e in AssetDict())
				{
					ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D> a = e.Value as ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D>;
					if (a != null && a.IsLoaded) h.Add((string) e.Key);
				}
			return h;
		}
		static void PreLearn(string unde)
		{
			if (!preOn || preMenu == null) return;
			try
			{
				long t0 = Stopwatch.GetTimestamp();
				List<string> order = new List<string>(); HashSet<string> set = new HashSet<string>();
				if (System.IO.File.Exists(preFile)) foreach (string l in System.IO.File.ReadAllLines(preFile)) if (l.Length > 0 && set.Add(l)) order.Add(l);
				int nou = 0;
				foreach (string k in LoadedTextures()) if (!preMenu.Contains(k) && set.Add(k)) { order.Add(k); nou += 1; }
				if (order.Count > 1200) order = order.GetRange(order.Count - 1200, 1200);
				System.IO.File.WriteAllLines(preFile + ".nou", order.ToArray());
				System.IO.File.Copy(preFile + ".nou", preFile, true); System.IO.File.Delete(preFile + ".nou");
				Console.WriteLine("R36S PREINCARCARE: " + unde + ": " + nou + " texturi noi invatate, " + order.Count + " in lista ("
					+ ((Stopwatch.GetTimestamp() - t0) * 1000 / Stopwatch.Frequency) + " ms)");
			}
			catch (Exception e) { Console.WriteLine("R36S PREINCARCARE: eroare la invatare: " + e.Message); }
		}
		static void PreStep()
		{
			if (!preOn || preDone) return;
			if (!Main.gameMenu)
			{
				if (preQ != null) Console.WriteLine("R36S PREINCARCARE: " + preOk + " din " + preQ.Count + " incarcate inainte de lume ("
					+ preIdx + " incercate, " + (preTicks * 1000 / Stopwatch.Frequency) + " ms in total)");
				preDone = true; return;
			}
			if (Main.showSplash) return;
			if (preQ == null)
			{
				try { preMenu = LoadedTextures(); }
				catch (Exception e) { Console.WriteLine("R36S PREINCARCARE: oprita: " + e.Message); preDone = true; return; }
				preQ = new List<string>();
				try { if (System.IO.File.Exists(preFile)) foreach (string l in System.IO.File.ReadAllLines(preFile)) if (l.Length > 0 && !preMenu.Contains(l)) preQ.Add(l); }
				catch (Exception) { }
				Console.WriteLine("R36S PREINCARCARE: " + preQ.Count + " texturi de incarcat (" + preMenu.Count + " deja incarcate in meniu)");
				return;
			}
			if (preIdx >= preQ.Count) return;
			long budget = Stopwatch.Frequency * (Main.menuMode == 10 ? 12 : 4) / 1000;
			long t0 = Stopwatch.GetTimestamp();
			while (preIdx < preQ.Count && Stopwatch.GetTimestamp() - t0 < budget)
			{
				string n = preQ[preIdx++];
				try { if (Main.Assets.Request<Microsoft.Xna.Framework.Graphics.Texture2D>(n, ReLogic.Content.AssetRequestMode.ImmediateLoad).IsLoaded) preOk += 1; }
				catch (Exception) { }
			}
			preTicks += Stopwatch.GetTimestamp() - t0;
		}

		// eticheta pentru jurnalul de cadre lente din FNA (R36SProf.Mark, prin reflectie: carligul se compileaza cu FNA-ul vechi)
		static Action<string> markFn; static bool markInit;
		static void Mark(string s)
		{
			if (!markInit)
			{
				markInit = true;
				try
				{
					Type t = typeof(Microsoft.Xna.Framework.Game).Assembly.GetType("Microsoft.Xna.Framework.R36SProf");
					System.Reflection.MethodInfo m = t == null ? null : t.GetMethod("Mark");
					if (m != null) markFn = (Action<string>) Delegate.CreateDelegate(typeof(Action<string>), m);
				}
				catch (Exception) { markFn = null; }
			}
			if (markFn != null) markFn(s);
		}
		static bool invWas, mapWas, optWas;

		public static void EndDraw()
		{
			PreStep();
			if (!Main.gameMenu)
			{
				if (Main.playerInventory != invWas) { invWas = Main.playerInventory; Mark(invWas ? "inventar deschis" : "inventar inchis"); }
				if (Main.mapFullscreen != mapWas) { mapWas = Main.mapFullscreen; if (mapWas) Mark("harta"); }
				if (Main.ingameOptionsWindow != optWas) { optWas = Main.ingameOptionsWindow; if (optWas) Mark("setari"); }
			}
			if (!meniuVazut && Main.gameMenu && !Main.showSplash) { meniuVazut = true; Ceas("meniu"); Warm(); TexInv("meniu"); if (On("R36S_TEXTOT", false)) TexTot(); }
			if (Main.gameMenu != wasMenu)
			{
				if (wasMenu) Ceas("lume");
				Mark(wasMenu ? "intrare in lume" : "iesire in meniu");
				if (!wasMenu) { PreLearn("meniu"); preDone = false; preQ = null; preIdx = 0; preOk = 0; preTicks = 0; }
				wasMenu = Main.gameMenu;
				Console.WriteLine(wasMenu ? "R36S MENIU" : "R36S LUME " + Main.maxTilesX + "x" + Main.maxTilesY
					+ " ecran " + Main.screenWidth + "x" + Main.screenHeight
					+ " tile[" + Main.tile.GetLength(0) + "," + Main.tile.GetLength(1) + "]");
				if (!wasMenu) { if (!compacted) Compact(); compacted = false; TexInv("lume"); if (On("R36S_MEMINV", false)) MemInv(); }
				last = Stopwatch.GetTimestamp(); frames = 0; fzT = 0;
				lock (acc) acc.Clear();
				ui.Clear();
			}
			if (ExitReq) { Leave(); return; }
			if (tour != null) Tour();
			if (!wasMenu) Shot();
			if (!wasMenu && faze.Length > 0) Faze();
			if (!prof || wasMenu) return;
			frames += 1;
			long now = Stopwatch.GetTimestamp();
			if (now - last < Stopwatch.Frequency * 5) return;
			StringBuilder sb = new StringBuilder("R36S ETAPE us/cadru (" + frames + " cadre):");
			lock (acc)
			{
				List<KeyValuePair<TimeLogger.TimeLogData, Acc>> l = new List<KeyValuePair<TimeLogger.TimeLogData, Acc>>(acc);
				l.Sort((x, y) => y.Value.t.CompareTo(x.Value.t));
				for (int i = 0; i < l.Count && i < 32; i += 1)
				{
					bool cnt = l[i].Key.name.IndexOf("Draw Calls") >= 0;
					double v = l[i].Value.t / (double) frames;
					if (!cnt) v = v * 1000000.0 / Stopwatch.Frequency;
					sb.Append(" | ").Append(l[i].Key.name).Append(cnt ? " #" : " ").Append(v.ToString("F1"));
				}
				acc.Clear();
			}
			List<KeyValuePair<string, Acc>> u = new List<KeyValuePair<string, Acc>>(ui); u.Sort((x, y) => y.Value.t.CompareTo(x.Value.t));
			for (int i = 0; i < u.Count && i < 12; i += 1) sb.Append(" | UI:").Append(u[i].Key.Replace("Vanilla: ", "")).Append(' ').Append((u[i].Value.t / (double) frames * 1000000.0 / Stopwatch.Frequency).ToString("F1"));
			ui.Clear();
			Console.WriteLine(sb.ToString());
			last = now; frames = 0;
		}

		static int tick;
		static readonly bool noapte = On("R36S_NOAPTE", false);
		// Player.Update, imediat dupa citirea controalelor
		public static void Controls(Player p)
		{
			if (bot == null || p.whoAmI != Main.myPlayer) return;
			tick += 1;
			p.statLife = p.statLifeMax2; p.immune = true; p.immuneTime = 60;
			if (noapte) { Main.dayTime = false; Main.time = 16200.0; } else { Main.dayTime = true; Main.time = 27000.0; }   // R36S_NOAPTE: miezul noptii (stele)
			if (bot != "mers") return;
			bool right = (tick / 360) % 2 == 0;
			p.controlRight = right; p.controlLeft = !right;
			p.controlJump = (tick % 50) < 25;
		}

		// WorldGen.clearWorld, dupa golirea lumii vechi si inainte de crearea blocurilor
		public static void FitWorld()
		{
			if (!fitWorld) return;
			int w = Main.maxTilesX + 1, h = Main.maxTilesY + 1;
			if (Main.tile.GetLength(0) == w && Main.tile.GetLength(1) == h) return;
			Main.tile = new Tile[w, h];
			Main.Map = new Terraria.Map.WorldMap(w, h);
		}
	}
}
