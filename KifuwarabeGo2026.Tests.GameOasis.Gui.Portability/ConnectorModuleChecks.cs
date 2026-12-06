namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using global::GameOasis.Shared.Gui.Connectors;
using Microsoft.Xna.Framework;
using OasisGo.Connectors.Cgos.Gui;

internal static class ConnectorModuleChecks
{
    public static void Run(string? manifestPath = null)
    {
        var references = typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).Assembly.GetReferencedAssemblies();
        if (references.Any(a => a.Name!.StartsWith("OasisShogi", StringComparison.Ordinal) || a.Name == "OasisGo.Connectors.Cgos.Gui.Module"))
            throw new InvalidOperationException("The host has a static reference to a connector implementation.");

        var manifest = manifestPath ?? FindDevelopmentManifest();
        AssertUnloaded(VerifyModule(manifest));
        AssertUnloaded(VerifyModule(manifest));
        PortabilityChecks.VerifyCgosConnectorMigration();
        Console.WriteLine("PASS: dynamic CGOS GUI, existing control geometry, four routes, unload/reload and observation");
    }

    private static void AssertUnloaded(WeakReference context)
    {
        for (var attempt = 0; attempt < 10 && context.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        if (context.IsAlive) throw new InvalidOperationException("The CGOS GUI remained in memory after release.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference VerifyModule(string manifest)
    {
        using var handle = ConnectorGuiModuleLoader.LoadOwned(manifest, CgosGuiHost.SharedAssemblies)
            ?? throw new InvalidOperationException("CGOS presentation was not declared in the manifest.");
        var module = handle.Module;
        var context = AssemblyLoadContext.GetLoadContext(module.GetType().Assembly);
        if (module is not ICgosGuiPresentation presentation || context?.IsCollectible != true)
            throw new InvalidOperationException("Expected CGOS presentation in a collectible context.");
        if (module.GetType().Assembly.GetReferencedAssemblies().Any(a => a.Name == "KifuwarabeGo2026.GameOasis.Gui"))
            throw new InvalidOperationException("The module should not reference the host GUI.");

        var opened = false;
        ICgosGuiPresentation? drawn = null;
        (string Id, bool Watch) selection = default;
        var host = new CgosGuiHost(() => opened = true, (id, watch) => { selection = (id, watch); return true; }, () => false,
            (gui, _) => drawn = gui);
        module.Initialize(new ConnectorGuiContext
        {
            GetService = type => type == typeof(CgosGuiHost) ? host : null,
            Drawing = () => throw new InvalidOperationException("Headless check"), DrawBackground = () => { },
            Clipboard = null!, OpenFile = (_, _) => null, Engines = () => [], Entries = () => [], Identities = () => [],
            FindConnector = _ => null, OpenServerSelector = (_, _, _, _) => { }, ReturnToLobby = () => { },
            ShowMessage = (_, _) => { }, Log = (_, _) => { }, RegisterConnection = (_, _, _, _) => { },
            CanStart = _ => false, Started = (_, _) => { }
        });
        module.Open();
        if (!opened) throw new InvalidOperationException("The CGOS home entry was not routed to the loaded module.");
        module.Draw(Point.Zero);
        if (!ReferenceEquals(drawn, presentation)) throw new InvalidOperationException("The loaded module did not draw its own presentation.");
        foreach (var target in new[] { ("cgos-primary", false), ("cgos-practice", false), ("cgos-admin", false), ("cgos-primary", true) })
            if (!module.OpenConnection(target.Item1, target.Item2) || selection != target)
                throw new InvalidOperationException("A CGOS connection entry was not routed to the loaded module.");

        if (presentation.LoginPage.BlackConnectButton.Bounds != new Rectangle(304, 748, 396, 48) ||
            presentation.LoginPage.WhiteConnectButton.Bounds != new Rectangle(762, 748, 396, 48) ||
            presentation.LoginPage.AdminConnectButton.Bounds != new Rectangle(1220, 648, 396, 48) ||
            presentation.WatchPage.LeaveViewButton.Bounds != new Rectangle(1480, 120, 332, 52) ||
            presentation.SelectConnectionPage.SelectButton.Bounds != new Rectangle(1518, 156, 132, 48))
            throw new InvalidOperationException("The loaded CGOS controls do not match the established layout.");

        return new WeakReference(context);
    }

    private static string FindDevelopmentManifest()
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var manifest = Path.Combine(directory.FullName, "OasisGo.Connectors.Cgos.Gui.Module", "bin", configuration, "net8.0", "connector.json");
            if (File.Exists(manifest)) return manifest;
        }
        throw new FileNotFoundException("CGOS development module manifest was not built.");
    }
}
