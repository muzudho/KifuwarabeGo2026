namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Gui.Application;

internal static class EngineRegistrationChecks
{
    public static void Run(string? externalExecutable = null)
    {
        var marker = Path.Combine(Path.GetTempPath(), "engine-registration-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            var executable = externalExecutable is null ? Environment.ProcessPath! : Path.GetFullPath(externalExecutable);
            Check(File.Exists(executable), "Engine executable must exist");
            var args = executable.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase)
                ? "\"" + typeof(EngineRegistrationChecks).Assembly.Location + "\" " : "";
            var engine = new GtpEngineProfile { Id = "usi-engine", DisplayName = "Shogi Engine", ExecutablePath = executable,
                Arguments = externalExecutable is null ? args + "--registration-probe-fixture \"" + marker + "\"" : "" };
            var session = new GoAppSession(); session.SetGtpEngineProfiles([engine]);
            session.SetGtpEngineAppCompatibilities([new(GtpEngineAppCompatibilityKind.CheckFailed, "Not GTP")]);
            session.OpenGtpEngineManagementDialog(); session.OpenGtpEngineEditPanel();
            session.OpenGtpEngineGuiOptionsDialog();
            Check(!session.IsGtpEngineGuiOptionsDialogOpen && !File.Exists(marker), "Registration must not launch or negotiate with an executable");
            session.SetGtpEngineEditField(GtpEngineProfileEditField.DisplayName, "Registered USI", 0);
            session.SaveGtpEngineEditDraft(session.GtpEngineEditDraft); session.CloseGtpEngineEditPanel();
            Check(session.GtpEngineProfiles[0].GuiOptions.Count == 0 && !File.Exists(marker), "Saving must not attach Go defaults or execute an engine");
            session.SetEntryProfiles([new EntryProfile { Id = "shogi-entry", Kind = EntryProfileKind.Computer, EngineProfileId = engine.Id }]);
            session.OpenEntryProfileManagementDialog(); Check(session.OpenSelectedPlayerEditPanel(), "Entry editor opens");
            session.OpenPlayerEditGtpEngineSelectionDialog(); session.SelectGtpEngineDialogItem(0);
            Check(session.CanCommitGtpEngineSelection, "Entry registration must allow USI engines without GTP compatibility");
            session.CommitGtpEngineSelectionDialog(); session.OpenEntryEngineOptionsDialog();
            Check(!session.IsGtpEngineGuiOptionsDialogOpen && !File.Exists(marker), "Entry registration must not negotiate engine options");

            var json = GtpEngineCatalogDocumentCodec.Serialize(session.GtpEngineProfiles, Path.GetTempPath());
            using var document = JsonDocument.Parse(json);
            var registration = document.RootElement.GetProperty("engines")[0];
            Check(registration.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(
                new[] { "id", "displayName", "executablePath", "workingDirectory", "arguments" }.Order()), "Stored registration must contain only launch identity");
            Check(!document.RootElement.GetProperty("gtpParticipationDefaults").EnumerateObject().Any(), "A new engine must have no GTP participation defaults");

            var legacy = engine.Clone(); legacy.GuiOptions["Threads"] = "3"; legacy.EnableGtpLog = false;
            legacy.DefaultCgosLoginName = "fixture-login"; legacy.DefaultCgosPlainTextPassword = "fixture-only";
            legacy.InitialPositionProfileId = "gnugo";
            var old = JsonSerializer.Serialize(new { gtpEngines = new[] { legacy } });
            var store = new MemoryStore();
            var path = Path.Combine(Path.GetTempPath(), "engines.json");
            store.WriteAllText(path, old);
            var catalog = GtpEngineCatalog.Load(store, path); catalog.Save(catalog.Profiles); catalog.Save(catalog.Profiles);
            Check(store.ReadAllText(path + ".before-neutral-registration.bak") == old, "Migration must preserve the original document once");
            var migrated = GtpEngineCatalogDocumentCodec.Deserialize(old, Path.GetTempPath());
            var roundtrip = GtpEngineCatalogDocumentCodec.Deserialize(GtpEngineCatalogDocumentCodec.Serialize(migrated.Profiles, Path.GetTempPath()), Path.GetTempPath()).Profiles.Single();
            Check(roundtrip.Id == legacy.Id && roundtrip.Arguments == legacy.Arguments && roundtrip.GuiOptions["Threads"] == "3" &&
                !roundtrip.EnableGtpLog && roundtrip.InitialPositionProfileId == "gnugo" && roundtrip.DefaultCgosPlainTextPassword == "fixture-only",
                "Legacy Go defaults and stable IDs must survive the neutral catalog round trip");
            Console.WriteLine("PASS: neutral executable registration, no process launch, USI entry selection, legacy settings migration");
        }
        finally { if (File.Exists(marker)) File.Delete(marker); }
    }

    private sealed class MemoryStore : ICatalogDocumentStore
    {
        private readonly Dictionary<string, string> _files = new();
        public bool Exists(string path) => _files.ContainsKey(path);
        public string ReadAllText(string path) => _files[path];
        public void WriteAllText(string path, string content) => _files[path] = content;
    }

    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
