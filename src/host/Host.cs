// porneste Terraria.exe (net40) pe .NET 8: gaseste dll-urile jocului, inlocuieste ce lipseste, traduce numele bibliotecilor native
using System; using System.Collections.Generic; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Runtime.Loader; using System.Threading; using System.Diagnostics.Tracing;
// R36S_JITLOG=ms : scrie metodele compilate in timpul jocului care au durat cel putin atat (doar banc)
sealed class JitLog : EventListener
{
	readonly int min; readonly Dictionary<(ulong, long), (DateTime, uint)> open = new(); readonly DateTime t0 = DateTime.UtcNow; int n; double sum;
	public JitLog(int m) { min = m; if (file != null) new Thread(Dump) { IsBackground = true }.Start(); foreach (EventSource e in EventSource.GetSources()) OnEventSourceCreated(e); }
	protected override void OnEventSourceCreated(EventSource e) { if (e.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(e, EventLevel.Verbose, (EventKeywords) 0x10); }
	// R36S_JITFILE=fisier : toate compilarile, scrise dupa 35 s (scrierea pe loc ar declansa alte compilari)
	static readonly string file = Environment.GetEnvironmentVariable("R36S_JITFILE");
	readonly List<(DateTime, double, uint, uint, bool, string, string, string)> all = new(20000);
	void Dump()
	{
		Thread.Sleep(int.Parse(Environment.GetEnvironmentVariable("R36S_JITSEC") ?? "35") * 1000);
		(DateTime, double, uint, uint, bool, string, string, string)[] a; lock (open) a = all.ToArray();
		using (StreamWriter w = new StreamWriter(file + ".tmp")) foreach (var x in a) w.WriteLine($"{(x.Item1 - t0).TotalSeconds:F2}\t{x.Item2:F2}\t{x.Item3}\t{x.Item4}\t{(x.Item5 ? "P" : "f")}\t{x.Item6}.{x.Item7}\t{x.Item8}");
		File.Move(file + ".tmp", file, true);
	}
	static string Rss() { foreach (string l in File.ReadLines("/proc/self/status")) if (l.StartsWith("RssAnon")) return l.Substring(8).Trim(); return "?"; }
	protected override void OnEventWritten(EventWrittenEventArgs e)
	{
		if (open == null || e.EventName == null) return;
		if (e.EventName.StartsWith("MethodJittingStarted")) { lock (open) open[((ulong) e.Payload[0], e.OSThreadId)] = (e.TimeStamp, (uint) e.Payload[3]); return; }
		if (!e.EventName.StartsWith("MethodLoadVerbose")) return;
		lock (open)
		{
			if (!open.Remove(((ulong) e.Payload[0], e.OSThreadId), out var v)) return;
			double ms = (e.TimeStamp - v.Item1).TotalMilliseconds; n += 1; sum += ms;
			if (file != null) { all.Add((v.Item1, ms, v.Item2, ((uint) e.Payload[5] >> 7) & 7, e.OSThreadId == Environment.ProcessId, (string) e.Payload[6], (string) e.Payload[7], (string) e.Payload[8])); return; }
			if (ms < min) return;
			Console.WriteLine($"R36S JIT t={(e.TimeStamp - t0).TotalSeconds:F1} {ms:F0} ms IL={v.Item2} nivel={((uint) e.Payload[5] >> 7) & 7} fir={(e.OSThreadId == Environment.ProcessId ? "PRINCIPAL" : "fundal")} {Rss()} {e.Payload[6]}.{e.Payload[7]} | total {n} in {sum:F0} ms");
		}
	}
}
static class Host
{
	static JitLog jit;
	static string dir, native;
	static readonly Dictionary<string, string> map = new Dictionary<string, string> {
		{"SDL3","libSDL3.so.0"},{"SDL2","libSDL2-2.0.so.0"},{"FNA3D","libFNA3D.so.0"},{"FAudio","libFAudio.so.0"},{"dav1dfile","libdav1dfile.so.0"},{"nfd","libnfd.so"} };
	static IntPtr Nat(string name, Assembly a, DllImportSearchPath? p)
	{
		string k = name.EndsWith(".dll") ? name.Substring(0, name.Length - 4) : name; string t; IntPtr h;
		if (!map.TryGetValue(k, out t)) t = k;
		if (NativeLibrary.TryLoad(Path.Combine(native, t), out h) || NativeLibrary.TryLoad(t, out h)) return h;
		return IntPtr.Zero;
	}
	static int stopping;
	[DllImport("libc")] static extern void _exit(int code);
	static int Main(string[] args)
	{
		dir = Environment.GetEnvironmentVariable("R36S_GAME") ?? Directory.GetCurrentDirectory();
		AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", Path.GetFullPath(dir).TrimEnd('/') + "/"); // resursele se cauta langa joc, nu langa gazda
		native = Environment.GetEnvironmentVariable("R36S_NATIVE") ?? Path.Combine(dir, "lib64");
		string jl = Environment.GetEnvironmentVariable("R36S_JITLOG"); if (!string.IsNullOrEmpty(jl)) jit = new JitLog(int.Parse(jl));
		string extra = Environment.GetEnvironmentVariable("R36S_DLLS") ?? "";
		AppDomain.CurrentDomain.AssemblyLoad += (s, e) => { if (!e.LoadedAssembly.IsDynamic) try { NativeLibrary.SetDllImportResolver(e.LoadedAssembly, Nat); } catch (InvalidOperationException) { } };
		AssemblyLoadContext.Default.Resolving += (c, n) =>
		{
			foreach (string d in extra.Split(':')) { if (d == "") continue; string f = Path.Combine(d, n.Name + ".dll"); if (File.Exists(f)) return c.LoadFromAssemblyPath(Path.GetFullPath(f)); }
			return null;
		};
		Assembly g = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Environment.GetEnvironmentVariable("R36S_EXE") ?? Path.Combine(dir, "Terraria.exe")));
		// gptokeyb opreste jocul cu SIGTERM (pkill -f) si dupa 3 s cu SIGKILL daca mai gaseste procesul dupa nume (pgrep):
		// schimb numele ca salvarea sa aiba timp; cel mult 90 s, apoi iesire fortata
		using PosixSignalRegistration term = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c =>
		{
			c.Cancel = true; if (Interlocked.Exchange(ref stopping, 1) != 0) return;
			Console.WriteLine("R36S IESIRE: cerere de oprire");
			try { File.WriteAllText("/proc/self/comm", "Terraria-iese"); } catch (Exception e) { Console.WriteLine("R36S IESIRE: nume " + e.Message); }
			new Thread(() => { Thread.Sleep(90000); Console.WriteLine("R36S IESIRE: prea mult, fortez"); _exit(3); }) { IsBackground = true }.Start();
			try { AssemblyLoadContext.Default.LoadFromAssemblyName(new AssemblyName("R36SHook")).GetType("R36S.Hook").GetField("ExitReq").SetValue(null, true); }
			catch (Exception e) { Console.WriteLine("R36S IESIRE: " + e); _exit(4); }
		});
		MethodInfo m = g.EntryPoint; Console.WriteLine("R36S NET " + Environment.Version + " intrare " + m.DeclaringType.FullName);
		m.Invoke(null, BindingFlags.DoNotWrapExceptions, null, m.GetParameters().Length == 0 ? null : new object[] { args }, null);
		return 0;
	}
}
