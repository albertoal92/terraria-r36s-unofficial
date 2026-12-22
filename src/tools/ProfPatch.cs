using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// ProfPatch: wraps Terraria.Main.Update/Draw with R36SProf.Begin/End (frame timing, slow-frame log).
// Usage: ProfPatch.exe <in.exe> <FNA.dll with R36SProf> <search dir> <out.exe>
class ProfPatch
{
	static int Main(string[] a)
	{
		try { return Run(a); }
		catch (Exception e) { Console.Error.WriteLine("ERROR: ProfPatch: pattern not found (" + e.Message + "); nothing written."); return 1; }
	}
	static int Run(string[] a)
	{
		DefaultAssemblyResolver res = new DefaultAssemblyResolver();
		res.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(a[0])));
		res.AddSearchDirectory(a[2]);
		AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(a[0], new ReaderParameters { AssemblyResolver = res });
		AssemblyDefinition fna = AssemblyDefinition.ReadAssembly(a[1]);
		TypeDefinition prof = fna.MainModule.GetType("Microsoft.Xna.Framework.R36SProf");
		if (prof == null) { Console.Error.WriteLine("ERROR: R36SProf missing from FNA.dll"); return 1; }
		MethodReference begin = asm.MainModule.ImportReference(prof.Methods.First(m => m.Name == "Begin"));
		MethodReference end = asm.MainModule.ImportReference(prof.Methods.First(m => m.Name == "End"));
		TypeDefinition main = asm.MainModule.GetType("Terraria.Main");
		if (main == null) throw new Exception("Terraria.Main missing");
		Wrap(main.Methods.Single(m => m.Name == "Update" && m.Parameters.Count == 1 && !m.IsStatic), 0, begin, end);
		Wrap(main.Methods.Single(m => m.Name == "Draw" && m.Parameters.Count == 1 && !m.IsStatic), 1, begin, end);
		asm.Write(a[3]);
		Console.WriteLine("OK: Main.Update and Main.Draw timed");
		return 0;
	}

	static void Wrap(MethodDefinition m, int id, MethodReference begin, MethodReference end)
	{
		MethodBody body = m.Body;
		ILProcessor il = body.GetILProcessor();
		Instruction first = body.Instructions[0];
		il.InsertBefore(first, il.Create(OpCodes.Ldc_I4, id));
		il.InsertBefore(first, il.Create(OpCodes.Call, begin));
		foreach (Instruction r in body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
		{
			Instruction ld = il.Create(OpCodes.Ldc_I4, id);
			Instruction call = il.Create(OpCodes.Call, end);
			il.InsertBefore(r, ld);
			il.InsertBefore(r, call);
			foreach (Instruction ins in body.Instructions)
			{
				if (ins == ld || ins == call) continue;
				if (ins.Operand == r) ins.Operand = ld;
				Instruction[] arr = ins.Operand as Instruction[];
				if (arr != null)
					for (int k = 0; k < arr.Length; k += 1)
						if (arr[k] == r) arr[k] = ld;
			}
			foreach (ExceptionHandler h in body.ExceptionHandlers)
			{
				if (h.TryEnd == r) h.TryEnd = ld;
				if (h.HandlerEnd == r) h.HandlerEnd = ld;
			}
		}
		Console.WriteLine("  " + m.FullName + ": " + body.Instructions.Count(i => i.OpCode == OpCodes.Ret) + " exits");
	}
}
