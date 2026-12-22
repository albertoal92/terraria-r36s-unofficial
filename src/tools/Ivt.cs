using System; using System.Linq; using Mono.Cecil;
class I { static void Main(string[] a) { var m = ModuleDefinition.ReadModule(a[0]);
 var cor = m.TypeSystem.CoreLibrary; var at = new TypeReference("System.Runtime.CompilerServices", "InternalsVisibleToAttribute", m, cor);
 var c = new MethodReference(".ctor", m.TypeSystem.Void, at) { HasThis = true }; c.Parameters.Add(new ParameterDefinition(m.TypeSystem.String));
 foreach (string n in a.Skip(2)) { var x = new CustomAttribute(c); x.ConstructorArguments.Add(new CustomAttributeArgument(m.TypeSystem.String, n)); m.Assembly.CustomAttributes.Add(x); }
 m.Write(a[1]); Console.WriteLine("IVT OK " + a[1]); } }
