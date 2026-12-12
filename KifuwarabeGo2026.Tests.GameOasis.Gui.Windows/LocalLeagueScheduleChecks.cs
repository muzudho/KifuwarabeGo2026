namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Windows;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui;

internal static class LocalLeagueScheduleChecks
{
    internal static async Task Run()
    {
        var origin = DateTimeOffset.Parse("2026-12-13T12:00:00Z");
        var period = TimeSpan.FromMinutes(15);
        var jitter = TimeSpan.FromSeconds(30);
        Check(LocalLeagueRun.NextAfter(origin, origin.AddMinutes(36), period) == origin.AddMinutes(45),
            "a late match must skip expired slots");
        Check(LocalLeagueRun.WithJitter(origin, jitter, 0) == origin - jitter &&
            LocalLeagueRun.WithJitter(origin, jitter, .5) == origin &&
            LocalLeagueRun.WithJitter(origin, jitter, 1) == origin + jitter, "jitter stays inside its configured bounds");

        var directory = Path.Combine(Path.GetTempPath(), "game-oasis-league-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var previous = Environment.GetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable);
        Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, directory);
        try
        {
            var executable = Environment.ProcessPath!;
            if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                executable = Assembly.GetEntryAssembly()!.Location;
            LeaguePlayer Player(string id) => new(id, id, executable, "", null, new Dictionary<string, string>());
            var players = new[] { Player("first"), Player("second") };
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var now = DateTimeOffset.UtcNow;
            var go = new LeagueReservation(LeagueReservation.Version, Guid.NewGuid(), executable, "Go", "Go",
                players, true, TimeSpan.FromMilliseconds(1200), TimeSpan.Zero, now);
            var shogi = go with { Id = Guid.NewGuid(), GameKey = "Shogi", Game = "Shogi", Interval = period };
            LeagueEventStore.Save(go);
            LeagueEventStore.Save(shogi);
            using var shutdown = new CancellationTokenSource();
            var worker = LeagueScheduleWorker.RunAsync(shutdown.Token);
            try
            {
                await LeagueScheduleWorker.RunAsync(deadline.Token).WaitAsync(TimeSpan.FromSeconds(1));
                var active = LeagueEventStore.Listed();
                Check(active.Length == 2 && active.All(row => row.Status?.Phase == LeagueEventPhase.Waiting),
                    "both saved reservations are listed before either league plays");
                Check(!Directory.Exists(Path.Combine(directory, "Kifu")), "the first game must wait for the scheduled time");

                var sawPlaying = false;
                while (LeagueEventStore.Status(go.Id) is not { Completed: >= 3 })
                {
                    var state = LeagueEventStore.Status(go.Id);
                    Check(state?.Phase != LeagueEventPhase.Error, state?.Error ?? "the schedule worker failed");
                    sawPlaying |= state?.Phase == LeagueEventPhase.Playing;
                    await Task.Delay(30, deadline.Token);
                }
                Check(sawPlaying, "playing is visible in the persistent status");
                LeagueEventStore.Stop(go.Id);
                var records = Directory.GetFiles(Path.Combine(directory, "Kifu", "Go"), "match.txt", SearchOption.AllDirectories);
                Check(records.Length >= 3, "completed fixtures retain their records across rounds");
                Check(Directory.GetFiles(Path.Combine(directory, "Kifu", "Go"), "league.json", SearchOption.AllDirectories).Length >= 2,
                    "completing a round starts a new round");
                Check(LeagueEventStore.Listed().Single().Reservation.Id == shogi.Id, "stopping one leaves the other scheduled");
                Check(LeagueEventStore.Read(go.Id).Id == go.Id, "stopping keeps the saved reservation");
            }
            finally
            {
                shutdown.Cancel();
                await worker;
            }
            Check(LeagueEventStore.Listed().Single().Reservation.Id == shogi.Id,
                "a worker shutdown keeps pending reservations available for restart");
            using var restartStop = new CancellationTokenSource();
            var restart = LeagueScheduleWorker.RunAsync(restartStop.Token);
            try
            {
                Check(LeagueEventStore.Status(shogi.Id)?.Phase == LeagueEventPhase.Waiting, "the new worker resumes pending reservations");
                LeagueEventStore.Stop(shogi.Id);
                Check(LeagueEventStore.Listed().Length == 0, "stopping the final reservation clears the active list");
            }
            finally
            {
                restartStop.Cancel();
                await restart;
            }
            Console.WriteLine("PASS: persisted schedules, one worker, recurring rounds, restart and independent stop.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    internal static Task<LeagueGameResult> PlayFixture(LeagueGameRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(request.RecordDirectory);
        var path = Path.Combine(request.RecordDirectory, "match.txt");
        File.WriteAllText(path, request.First.EntryId + " " + request.Second.EntryId);
        return Task.FromResult(new LeagueGameResult(LeagueOutcome.FirstWin, path, null));
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
