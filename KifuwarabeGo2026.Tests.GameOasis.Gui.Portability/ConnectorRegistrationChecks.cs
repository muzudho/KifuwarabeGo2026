namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Storage;
using KifuwarabeGo2026.LobbyGui.Application;

internal static class ConnectorRegistrationChecks
{
    public static void Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GameOasis-connector-check-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "connector-list.json");
        var store = new FileConnectorRegistrationStore(path);
        try
        {
            var catalog = new ConnectorRegistrationCatalog(store);
            Check(catalog.IsCgosRegistered && catalog.Registrations.Count == 1, "First use registers bundled CGOS");
            for (var i = 0; i < 20; i++)
            {
                catalog.AddBundledCgos();
                Check(catalog.Registrations.Count == 1, "Duplicate add is idempotent");
                catalog.Remove(ConnectorRegistrationCatalog.CgosId);
                catalog.Remove(ConnectorRegistrationCatalog.CgosId);
                catalog = new ConnectorRegistrationCatalog(store);
                Check(!catalog.IsCgosRegistered && catalog.Registrations.Count == 0, "Removal persists across restart");
                catalog.AddBundledCgos();
                catalog = new ConnectorRegistrationCatalog(store);
                Check(catalog.IsCgosRegistered && catalog.Registrations.Count == 1, "Re-add persists without duplicates");
            }
            var input = new LobbyHomeInputCoordinator(new LobbyNavigationController());
            input.SetCatalog(LobbyHomePresenter.Catalog.Where(item => item.Target != LobbyHomeTarget.OnlineMatch).ToArray());
            Check(input.Home.Catalog.Count == 3 && input.Activate(LobbyHomeTarget.OnlineMatch) == LobbyHomeAction.None,
                "Unregistered connector is hidden and cannot activate");
            input.SetCatalog(LobbyHomePresenter.Catalog);
            Check(input.Activate(LobbyHomeTarget.OnlineMatch) == LobbyHomeAction.OpenOnlineMatch, "Re-added connector opens existing CGOS flow");
            var failing = new ConnectorRegistrationCatalog(new FailingStore());
            try { failing.Remove(ConnectorRegistrationCatalog.CgosId); throw new Exception("Expected failed save"); }
            catch (IOException) { }
            Check(failing.IsCgosRegistered, "Failed save preserves current registration");
            var text = "{invalid";
            File.WriteAllText(path, text);
            try { _ = new ConnectorRegistrationCatalog(store); throw new Exception("Expected malformed document failure"); }
            catch (JsonException) { }
            Check(File.ReadAllText(path) == text, "Malformed existing catalog is not silently replaced");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    private static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException("Connector registration: " + message); }
    private sealed class FailingStore : IConnectorRegistrationStore
    {
        public IReadOnlyList<ConnectorRegistration>? Load() => new[] { ConnectorRegistrationCatalog.BundledCgos };
        public void Save(IReadOnlyList<ConnectorRegistration> registrations) => throw new IOException("fixture save failed");
    }
}
