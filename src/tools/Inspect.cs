// Inspect: read-only facts about a Terraria.exe / FNA.dll, printed as key=value lines (no game data is copied).
// Usage: mono Inspect.exe <Terraria.exe> [FNA.dll]
//   terraria_version  assembly version (prepare.sh accepts only 1.4.6.2)
//   social_client     social mode the game picks on the client: None (GOG build), Steam, or unknown
//   embedded_dll      one line per .dll embedded in the exe: name size sha256
//   fna_version       assembly version of the game's FNA.dll (informational: the port uses its own FNA 26.03)
using System; using System.IO; using System.Linq; using System.Security.Cryptography; using Mono.Cecil; using Mono.Cecil.Cil;
static class Inspect
{
	static string Sha(byte[] b) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
	static int Main(string[] a)
	{
		if (a.Length < 1) { Console.Error.WriteLine("usage: Inspect.exe <Terraria.exe> [FNA.dll]"); return 2; }
		AssemblyDefinition asm;
		try { asm = AssemblyDefinition.ReadAssembly(a[0]); }
		catch (Exception e) { Console.WriteLine("error=not a .NET assembly: " + e.Message); return 1; }
		Console.WriteLine("assembly_name=" + asm.Name.Name);
		Console.WriteLine("terraria_version=" + asm.Name.Version);
		Console.WriteLine("social_client=" + Social(asm.MainModule));
		foreach (EmbeddedResource r in asm.MainModule.Resources.OfType<EmbeddedResource>().Where(x => x.Name.EndsWith(".dll")).OrderBy(x => x.Name, StringComparer.Ordinal))
		{ byte[] d = r.GetResourceData(); Console.WriteLine("embedded_dll=" + r.Name + " " + d.Length + " " + Sha(d)); }
		if (a.Length > 1)
			try { Console.WriteLine("fna_version=" + AssemblyDefinition.ReadAssembly(a[1]).Name.Version); }
			catch (Exception e) { Console.WriteLine("fna_version=unreadable (" + e.Message + ")"); }
		return 0;
	}
	// SocialAPI.Initialize(SocialMode?): "if (Main.dedServ) {...} else mode = X". Reads X; changes nothing.
	static string Social(ModuleDefinition m)
	{
		TypeDefinition t = m.GetType("Terraria.Social.SocialAPI"); if (t == null) return "unknown (SocialAPI missing)";
		MethodDefinition init = t.Methods.FirstOrDefault(x => x.Name == "Initialize" && x.Parameters.Count == 1 && x.HasBody); if (init == null) return "unknown (Initialize missing)";
		var ins = init.Body.Instructions;
		var ded = ins.Where(i => i.OpCode == OpCodes.Ldsfld && i.Operand is FieldReference f && f.Name == "dedServ" && f.DeclaringType.FullName == "Terraria.Main").ToList();
		if (ded.Count != 1) return "unknown (dedServ " + ded.Count + ")";
		Instruction br = ded[0].Next;
		if (br.OpCode != OpCodes.Brfalse && br.OpCode != OpCodes.Brfalse_S) return "unknown (no client branch)";
		Instruction c = (Instruction) br.Operand;
		for (int k = 0; k < 4 && c != null; k += 1, c = c.Next)
		{
			int v = c.OpCode == OpCodes.Ldc_I4_0 ? 0 : c.OpCode == OpCodes.Ldc_I4_1 ? 1 : c.OpCode == OpCodes.Ldc_I4_2 ? 2 : -1;
			if (v >= 0 && c.Next != null && c.Next.Operand is MethodReference mr && mr.Name == ".ctor" && mr.DeclaringType.FullName.StartsWith("System.Nullable`1"))
				return v == 0 ? "None" : v == 1 ? "Steam" : "WeGame";
		}
		return "unknown (pattern)";
	}
}
