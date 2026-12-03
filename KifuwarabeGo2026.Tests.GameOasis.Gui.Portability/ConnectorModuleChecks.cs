namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.Linq;
internal static class ConnectorModuleChecks { public static void Run() {
 if(typeof(OasisGo.Connectors.Cgos.Gui.CgosLoginRenderer).Assembly.GetReferencedAssemblies().Any(a=>a.Name=="KifuwarabeGo2026.GameOasis.Gui"))throw new Exception("Bundled module depends on host GUI");
 if(typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).Assembly.GetReferencedAssemblies().Any(a=>a.Name!.StartsWith("OasisShogi",StringComparison.Ordinal)))throw new Exception("Platform depends on Shogi module");
 Console.WriteLine("PASS: bundled connector boundary; platform has no Shogi assembly dependency");
} }
