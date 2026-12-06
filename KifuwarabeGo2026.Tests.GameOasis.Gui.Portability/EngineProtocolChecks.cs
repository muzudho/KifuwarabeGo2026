namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using global::GameOasis.Shared.EngineSelector;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using OasisGo.Connectors.Cgos.Application;

internal static class EngineProtocolChecks
{
    public static async Task Run()
    {
        var marker = Path.Combine(Path.GetTempPath(), "game-oasis-protocol-" + Guid.NewGuid().ToString("N"));
        var directory = Path.GetDirectoryName(marker)!;
        try
        {
            var confirmed = MakeProfile("confirmed", "gtp");
            var failure = MakeProfile("failure", "usi");
            var unknown = MakeProfile("unknown", "unknown");
            var fingerprint = confirmed.GetLaunchConfiguration().GetFingerprint()!;
            var catalogJson = GtpEngineCatalogDocumentCodec.Serialize([failure, unknown, confirmed], directory);
            var oldProfiles = GtpEngineCatalogDocumentCodec.Deserialize(catalogJson, directory).Profiles;
            Check(oldProfiles.All(profile => profile.GetConfirmedProtocols().Count == 0), "Existing catalog entries begin unverified");

            var verified = await CgosEngineProtocol.CheckAsync(confirmed.GetLaunchConfiguration());
            Check(verified.Confirmed && File.ReadAllLines(marker).Single() == directory, "Probe uses the selected engine, arguments and working directory");
            confirmed.VerifiedEngineProtocols = new() { [CgosEngineProtocol.Id] = fingerprint };
            var profiles = GtpEngineCatalogDocumentCodec.Deserialize(
                GtpEngineCatalogDocumentCodec.Serialize([failure, unknown, confirmed], directory), directory).Profiles;
            Check(profiles[2].GetConfirmedProtocols().SequenceEqual(new[] { "gtp" }), "Confirmed GTP survives a catalog round trip");

            var session = new GoAppSession();
            session.SetGtpEngineProfiles(profiles);
            session.SetEntryProfiles(profiles.Select(profile => new EntryProfile
            {
                Id = profile.Id, EngineProfileId = profile.Id, Kind = EntryProfileKind.Computer
            }).ToArray());
            session.OpenCgosPlayerSelectionDialog(GoStone.Black);
            session.OpenCgosGtpEngineSelectionDialog(GoStone.Black);
            Check(session.GetEngineSelector().Entries.First().Id == "confirmed" &&
                session.EntryProfiles[session.PlayerSelectionOrder[0]].Id == "confirmed", "CGOS puts verified engines first in both selectors");
            Check(File.ReadAllLines(marker).Length == 1, "Opening either selector launches no processes");

            var failureLaunch = failure.GetLaunchConfiguration();
            var rejected = await CgosEngineProtocol.CheckAsync(failureLaunch);
            Check(!rejected.Confirmed, "USI-only output does not count as GTP");
            session.RecordCgosEngineProtocol(failureLaunch.GetFingerprint()!, rejected);
            var choices = session.GetEngineSelector().Entries;
            Check(choices.Last().Id == "failure" && choices.Last().CanSelect, "A failed engine stays selectable at the bottom");
            var failedCatalogIndex = session.GetEngineCatalogIndex(choices.Count - 1);
            session.SelectGtpEngineDialogItem(failedCatalogIndex);
            Check(session.GetEngineSelector().Selected?.Id == "failure" &&
                session.GetEngineSelector().IsEnabled(EngineSelectorCommand.CheckProtocol), "Sorted selection still targets the correct engine");
            session.RecordCgosEngineProtocol(failureLaunch.GetFingerprint()!, verified);
            Check(session.GetEngineSelector().Selected?.Id == "failure" &&
                session.GetEngineSelector().Entries.First().Id == "failure", "Successful retry promotes the selected engine");

            var changed = profiles[2].Clone();
            changed.Arguments += " --new";
            Check(changed.GetConfirmedProtocols().Count == 0, "Changing launch arguments expires the saved result");
            Console.WriteLine("PASS: GTP protocol probe, catalog persistence, CGOS ordering in both selectors, and retry");
        }
        finally { File.Delete(marker); }

        GtpEngineProfile MakeProfile(string id, string reply) => new()
        {
            Id = id, DisplayName = id, ExecutablePath = typeof(EngineProtocolChecks).Assembly.Location,
            WorkingDirectoryStr = directory, Arguments = $"--engine-protocol-fixture \"{marker}\" {reply}"
        };
    }

    public static int Fixture(string marker, string reply)
    {
        File.AppendAllLines(marker, [Environment.CurrentDirectory]);
        if (Console.ReadLine() == "protocol_version")
        {
            Console.WriteLine(reply == "gtp" ? "= 2\n" : "usiok");
            Console.Out.Flush();
        }
        return 0;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
