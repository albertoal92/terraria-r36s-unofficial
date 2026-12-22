using System; using System.IO; using System.Linq; using Mono.Cecil; using Mono.Cecil.Cil;
// HookPatch: inserts the R36SHook calls into Terraria.exe (Mono.Cecil).
//   HookPatch.exe public <search dirs> <in.exe> <out.exe>             step 1: a few members made public for R36SHook
//   HookPatch.exe hook   <search dirs> <in.exe> <out.exe> <R36SHook>  step 2: the hook calls
// Every patch point looks for an exact IL pattern. If one is not found, nothing is written and the error names the point.
class HookPatch
{
	static ModuleDefinition M; static TypeDefinition H; static int failed;
	static void P(string name, Action a)
	{
		try { a(); Console.WriteLine("  ok    " + name); }
		catch (Exception e) { failed += 1; Console.Error.WriteLine("  FAIL  " + name + ": pattern not found (" + e.Message + ")"); }
	}
	static MethodReference R(string n) { return M.ImportReference(H.Methods.Single(x => x.Name == n)); }
	static MethodDefinition F(string t, string m, int pc)
	{
		TypeDefinition td = M.GetType(t); if (td == null) throw new Exception("type " + t + " missing");
		MethodDefinition[] f = td.Methods.Where(x => x.Name == m && x.Parameters.Count == pc).ToArray();
		if (f.Length != 1) throw new Exception(t + "." + m + "(" + pc + " args): found " + f.Length);
		return f[0];
	}
	static int Done(string outFile)
	{
		if (failed > 0) { Console.Error.WriteLine("ERROR: " + failed + " patch point(s) did not match this Terraria.exe; nothing written."); return 1; }
		M.Write(outFile); return 0;
	}
	static int Main(string[] a)
	{
		if (a.Length < 4 || (a[0] != "public" && a[0] != "hook") || (a[0] == "hook" && a.Length < 5)) { Console.Error.WriteLine("usage: HookPatch.exe public|hook <dirs> <in.exe> <out.exe> [R36SHook.dll]"); return 2; }
		DefaultAssemblyResolver res = new DefaultAssemblyResolver();
		foreach (string d in a[1].Split(':')) if (d != "") res.AddSearchDirectory(d);
		M = ModuleDefinition.ReadModule(a[2], new ReaderParameters { AssemblyResolver = res });
		if (a[0] == "public")
		{
			Console.WriteLine("HookPatch public: " + a[2]);
			P("public: TimeLogger and TimeLogData", () => {
				TypeDefinition t = M.GetType("Terraria.TimeLogger"); if (t == null) throw new Exception("Terraria.TimeLogger missing"); t.IsPublic = true;
				TypeDefinition[] n = t.NestedTypes.Where(x => x.Name == "TimeLogData").ToArray(); if (n.Length != 1) throw new Exception("TimeLogData: found " + n.Length);
				n[0].IsNestedPublic = true; foreach (FieldDefinition f in n[0].Fields) f.IsPublic = true; });
			P("public: Main render targets and render methods", () => {
				TypeDefinition mn = M.GetType("Terraria.Main");
				foreach (string n in new[] { "backWaterTarget", "waterTarget", "tileTarget", "tile2Target", "wallTarget", "backgroundTarget", "backgroundTargetSwap", "backgroundTargetSwapPending" }) mn.Fields.Single(x => x.Name == n).IsPublic = true;
				foreach (string n in new[] { "RenderWater", "RenderBackgroundWater", "RenderBackground", "RenderWallsAndBlacks", "RenderTiles", "RenderTiles2", "ApplyPendingBackgroundTargetSwap", "InitTargets" }) mn.Methods.Single(x => x.Name == n && x.Parameters.Count == 0).IsPublic = true; });
			return Done(a[3]);
		}
		H = ModuleDefinition.ReadModule(a[4], new ReaderParameters { AssemblyResolver = res }).GetType("R36S.Hook");
		if (H == null) { Console.Error.WriteLine("ERROR: R36S.Hook not found in " + a[4]); return 1; }
		Console.WriteLine("HookPatch hook: " + a[2]);
		P("1 developer statistics off (TimeLogger)", () => {
			MethodDefinition m = F("Terraria.TimeLogger/DataSeries", "StartNextFrame", 0);
			MethodDefinition ad = F("Terraria.TimeLogger/TimeLogData", "Add", 1);
			Pre(m, il => new[] { il.Create(OpCodes.Call, R("SkipStats")), il.Create(OpCodes.Brfalse, m.Body.Instructions[0]), il.Create(OpCodes.Ret) });
			Pre(ad, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, R("AddStat")), il.Create(OpCodes.Brfalse, ad.Body.Instructions[0]), il.Create(OpCodes.Ret) }); });
		P("2 end of frame (Main.EndDraw)", () => { MethodDefinition ed = F("Terraria.Main", "EndDraw", 0); Pre(ed, il => new[] { il.Create(OpCodes.Call, R("EndDraw")) }); });
		P("3 controls after TriggersSet.CopyInto (Player.Update)", () => {
			MethodDefinition pu = F("Terraria.Player", "Update", 1);
			Instruction c = pu.Body.Instructions.Single(i => i.OpCode.FlowControl == FlowControl.Call && i.Operand is MethodReference && ((MethodReference) i.Operand).Name == "CopyInto" && ((MethodReference) i.Operand).DeclaringType.Name == "TriggersSet");
			ILProcessor p = pu.Body.GetILProcessor();
			Instruction k = p.Create(OpCodes.Call, R("Controls")); p.InsertAfter(c, k); p.InsertBefore(k, p.Create(OpCodes.Ldarg_0)); });
		P("4 map arrays sized to the world (WorldGen.clearWorld)", () => {
			MethodDefinition cw = F("Terraria.WorldGen", "clearWorld", 0);
			Instruction st = cw.Body.Instructions.Single(i => i.OpCode == OpCodes.Stsfld && ((FieldReference) i.Operand).Name == "lastMaxTilesX");
			Instruction ld = st.Previous; // ldsfld maxTilesX is a jump target: turn it into the call and put ldsfld back after it
			if (ld.OpCode != OpCodes.Ldsfld || ((FieldReference) ld.Operand).Name != "maxTilesX") throw new Exception("expected ldsfld maxTilesX before lastMaxTilesX");
			ILProcessor q = cw.Body.GetILProcessor();
			object mx = ld.Operand; ld.OpCode = OpCodes.Call; ld.Operand = R("FitWorld");
			q.InsertAfter(ld, q.Create(OpCodes.Ldsfld, (FieldReference) mx)); });
		P("5 tiles cached in targets in Retro lighting (Lighting.UpdateEveryFrame)", () => {
			MethodDefinition ue = F("Terraria.Lighting", "get_UpdateEveryFrame", 0);
			Pre(ue, il => new[] { il.Create(OpCodes.Call, R("CacheTiles")), il.Create(OpCodes.Brfalse, ue.Body.Instructions[0]), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) }); });
		P("6 init at the end of the Main static constructor", () => {
			MethodDefinition cc = F("Terraria.Main", ".cctor", 0);
			Instruction rt = cc.Body.Instructions.Last(); if (rt.OpCode != OpCodes.Ret) throw new Exception("Main..cctor does not end with ret");
			rt.OpCode = OpCodes.Call; rt.Operand = R("Init"); cc.Body.Instructions.Add(Instruction.Create(OpCodes.Ret)); });
		P("7a menu UI scale (Main.PreDrawMenu)", () => Arg("PreDrawMenu", 2, i => i.OpCode.FlowControl == FlowControl.Call && i.Operand is MethodReference && ((MethodReference) i.Operand).Name == "set_UIScale", "MenuScale"));
		P("7b default UI scale (Main.TryPickingDefaultUIScale)", () => Arg("TryPickingDefaultUIScale", 1, i => i.OpCode == OpCodes.Stsfld && ((FieldReference) i.Operand).Name == "newDefaultUIScale", "DefaultScale"));
		P("8 .NET: skip ForceLoadThread (Program.StartForceLoad)", () => {
			MethodDefinition fl = F("Terraria.Program", "StartForceLoad", 0); FieldDefinition le = M.GetType("Terraria.Program").Fields.Single(x => x.Name == "LoadedEverything");
			Pre(fl, il => new[] { il.Create(OpCodes.Call, R("SkipForce")), il.Create(OpCodes.Brfalse, fl.Body.Instructions[0]), il.Create(OpCodes.Ldc_I4_1), il.Create(OpCodes.Stsfld, le), il.Create(OpCodes.Ret) }); });
		P("9 .NET: no Windows registry lookup on Linux (Main.HasCollectorsEditionRegistry)", () => {
			MethodDefinition cr = F("Terraria.Main", "HasCollectorsEditionRegistry", 0);
			Pre(cr, il => new[] { il.Create(OpCodes.Call, R("SkipForce")), il.Create(OpCodes.Brfalse, cr.Body.Instructions[0]), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) }); });
		P("10 UI layer timers (GameInterfaceLayer.Draw)", () => {
			MethodDefinition ld2 = F("Terraria.UI.GameInterfaceLayer", "Draw", 0); VariableDefinition t0 = new VariableDefinition(M.TypeSystem.Int64); ld2.Body.Variables.Add(t0);
			ILProcessor lp = ld2.Body.GetILProcessor();
			foreach (Instruction r in ld2.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
			{
				Instruction i1 = lp.Create(OpCodes.Ldarg_0); lp.InsertBefore(r, i1); lp.InsertBefore(r, lp.Create(OpCodes.Ldloc, t0)); lp.InsertBefore(r, lp.Create(OpCodes.Call, R("UiT1")));
				foreach (Instruction j in ld2.Body.Instructions) if (j.Operand == r && j != r) j.Operand = i1;
				foreach (ExceptionHandler h in ld2.Body.ExceptionHandlers) { if (h.HandlerEnd == r) h.HandlerEnd = i1; if (h.TryEnd == r) h.TryEnd = i1; }
			}
			Pre(ld2, il => new[] { il.Create(OpCodes.Call, R("UiT0")), il.Create(OpCodes.Stloc, t0) }); });
		P("11 render targets split over frames (Main.RenderToTargets)", () => {
			MethodDefinition rt2 = F("Terraria.Main", "RenderToTargets", 0);
			Pre(rt2, il => new[] { il.Create(OpCodes.Call, R("Targets")), il.Create(OpCodes.Brfalse, rt2.Body.Instructions[0]), il.Create(OpCodes.Ret) }); });
		P("12 off-screen target margin (Main.InitTargets offScreenRange = 192)", () => Cst(F("Terraria.Main", "InitTargets", 0), 192, "offScreenRange", "Margin"));
		P("13 Retro lighting off-screen area (LegacyLighting.ProcessArea 23/18)", () => {
			MethodDefinition pa = F("Terraria.Graphics.Light.LegacyLighting", "ProcessArea", 1);
			Cst(pa, 23, "OffScreenTiles", "LightMargin"); Cst(pa, 18, "_offScreenTiles2", "LightMargin2"); });
		P("14 stars sorted by texture (Main.DrawStarsInBackground)", () => Pre(F("Terraria.Main", "DrawStarsInBackground", 2), il => new[] { il.Create(OpCodes.Call, R("Stars")) }));
		P("15 sound effects loaded on first use (LegacySoundPlayer)", () => {
			TypeDefinition lsp = M.GetType("Terraria.Audio.LegacySoundPlayer"); if (lsp == null) throw new Exception("LegacySoundPlayer missing");
			MethodDefinition sl = lsp.Methods.Single(x => x.Name == "Load" && x.Parameters.Count == 1);
			Instruction rq = sl.Body.Instructions.Single(i => i.OpCode == OpCodes.Callvirt && ((MethodReference) i.Operand).Name == "Request");
			if (rq.Previous.OpCode != OpCodes.Ldc_I4_2) throw new Exception("LegacySoundPlayer.Load: expected AsyncLoad (2)");
			int nv = 0;
			foreach (MethodDefinition md in lsp.Methods.Where(x => x.HasBody))
				foreach (Instruction i in md.Body.Instructions)
					if ((i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) && i.Operand is MethodReference mr && mr.Name == "get_Value"
						&& mr.DeclaringType is GenericInstanceType gt && gt.ElementType.FullName == "ReLogic.Content.Asset`1"
						&& gt.GenericArguments[0].FullName == "Microsoft.Xna.Framework.Audio.SoundEffect")
						nv++;
			if (nv < 20) throw new Exception("LegacySoundPlayer: only " + nv + " Asset<SoundEffect>.Value uses");
			sl.Body.GetILProcessor().InsertBefore(rq, Instruction.Create(OpCodes.Call, R("SndMode")));
			foreach (MethodDefinition md in lsp.Methods.Where(x => x.HasBody))
				foreach (Instruction i in md.Body.Instructions)
					if ((i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) && i.Operand is MethodReference mr && mr.Name == "get_Value"
						&& mr.DeclaringType is GenericInstanceType gt && gt.ElementType.FullName == "ReLogic.Content.Asset`1"
						&& gt.GenericArguments[0].FullName == "Microsoft.Xna.Framework.Audio.SoundEffect")
					{ i.OpCode = OpCodes.Call; i.Operand = R("Snd"); } });
		P("16 memory compaction on the loading screen (WorldGen.playWorldCallBack)", () => {
			MethodDefinition pw = F("Terraria.WorldGen", "playWorldCallBack", 1);
			Instruction ro = pw.Body.Instructions.Last(i => i.OpCode == OpCodes.Call && ((MethodReference) i.Operand).Name == "RunOnMainThread");
			pw.Body.GetILProcessor().InsertBefore(ro, Instruction.Create(OpCodes.Call, R("PreEnter"))); });
		P("17 recipe list only recomputed on change (Main.DrawInventory)", () => {
			MethodDefinition di = F("Terraria.Main", "DrawInventory", 0);
			Instruction ur = di.Body.Instructions.Single(i => i.OpCode == OpCodes.Call && ((MethodReference) i.Operand).Name == "UpdateRecipeList" && ((MethodReference) i.Operand).DeclaringType.Name == "Recipe");
			ur.Operand = R("Recipes"); });
		int rc = Done(a[3]); if (rc == 0) Console.WriteLine("OK: hooks inserted"); return rc;
	}
	// constanta v scrisa in campul f trece prin carlig: ldc v; [call hook]; st(s)fld f
	static void Cst(MethodDefinition d, int v, string f, string hook)
	{
		Instruction t = d.Body.Instructions.Single(i => (i.OpCode == OpCodes.Stsfld || i.OpCode == OpCodes.Stfld) && ((FieldReference) i.Operand).Name == f && i.Previous.OpCode.Code.ToString().StartsWith("Ldc_I4") && Convert.ToInt32(i.Previous.Operand ?? 0) == v);
		ILProcessor il = d.Body.GetILProcessor(); il.InsertBefore(t, il.Create(OpCodes.Call, R(hook)));
	}
	// trece valoarea de pe stiva prin carlig, chiar inainte de instructiunea gasita
	static void Arg(string m, int pc, Func<Instruction, bool> w, string hook)
	{
		MethodDefinition d = F("Terraria.Main", m, pc); Instruction t = d.Body.Instructions.Single(w);
		if (d.Body.Instructions.Any(i => i.Operand == (object) t)) throw new Exception(m + ": tinta de salt");
		ILProcessor il = d.Body.GetILProcessor(); il.InsertBefore(t, il.Create(OpCodes.Call, R(hook)));
	}
	static void Pre(MethodDefinition m, Func<ILProcessor, Instruction[]> f)
	{
		ILProcessor il = m.Body.GetILProcessor(); Instruction first = m.Body.Instructions[0];
		foreach (Instruction i in f(il)) il.InsertBefore(first, i);
	}
}
