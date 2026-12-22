// ExtractRes: writes every .dll embedded in Terraria.exe to <out dir>/<assembly name>.dll
// (Terraria loads them from its resources at runtime; .NET and crossgen2 need them as files).
// Nothing is assumed about which libraries exist (a build may or may not embed Steamworks.NET, RailSDK, ...).
// Libraries that .NET 8 / the host already provide (Newtonsoft.Json, System.ValueTuple) are skipped.
// Usage: mono ExtractRes.exe <Terraria.exe> <out dir>
using System;
using System.IO;
using Mono.Cecil;

class ExtractRes
{
	static int Main(string[] a)
	{
		if (a.Length != 2) { Console.Error.WriteLine("usage: ExtractRes.exe <Terraria.exe> <out dir>"); return 2; }
		var asm = AssemblyDefinition.ReadAssembly(a[0]);
		Directory.CreateDirectory(a[1]);
		int n = 0;
		bool relogic = false;
		foreach (var r in asm.MainModule.Resources)
		{
			var er = r as EmbeddedResource;
			if (er == null || !er.Name.EndsWith(".dll")) continue;
			byte[] data = er.GetResourceData();
			string name;
			try { name = AssemblyDefinition.ReadAssembly(new MemoryStream(data)).Name.Name; }
			catch (Exception e) { Console.Error.WriteLine("ERROR: embedded " + er.Name + " is not a .NET assembly: " + e.Message); return 1; }
			if (name == "Newtonsoft.Json" || name == "System.ValueTuple") { Console.WriteLine("  skipped  " + name + " (provided by .NET 8 / the host)"); continue; }
			string path = Path.Combine(a[1], name + ".dll");
			if (File.Exists(path)) { Console.Error.WriteLine("ERROR: two embedded resources are named " + name); return 1; }
			File.WriteAllBytes(path, data);
			Console.WriteLine("{0,10}  {1}.dll", data.Length, name);
			relogic |= name == "ReLogic";
			n += 1;
		}
		if (!relogic) { Console.Error.WriteLine("ERROR: ReLogic.dll is not embedded in " + a[0]); return 1; }
		return 0;
	}
}
