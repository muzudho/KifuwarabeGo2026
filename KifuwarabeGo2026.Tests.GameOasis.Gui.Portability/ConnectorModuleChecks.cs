namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.Linq;
internal static class ConnectorModuleChecks { public static void Run() {
 var gui = typeof(OasisGo.Connectors.Cgos.Gui.CgosLoginRenderer).Assembly;
 var app = typeof(OasisGo.Connectors.Cgos.Application.CgosConnectionProfile).Assembly;
 if(typeof(KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.OnlineMatch.Cgos.Watch.CgosWatchPage).Assembly != gui ||
    typeof(KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Connect.CgosConnectionProcess).Assembly != app)
     throw new Exception("CGOS match UI or process is outside its connector assembly");
 if(new[] { gui, app }.SelectMany(assembly => assembly.GetReferencedAssemblies()).Any(a=>a.Name=="KifuwarabeGo2026.GameOasis.Gui"))
     throw new Exception("CGOS module depends on host GUI");
 if(typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).Assembly.GetReferencedAssemblies().Any(a=>a.Name!.StartsWith("OasisShogi",StringComparison.Ordinal)))throw new Exception("Platform depends on Shogi module");
 PortabilityChecks.VerifyCgosConnectorMigration();
 Console.WriteLine("PASS: bundled connector boundary; platform has no Shogi assembly dependency");
} }
