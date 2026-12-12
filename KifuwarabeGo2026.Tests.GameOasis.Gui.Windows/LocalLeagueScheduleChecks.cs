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
            var fixtures = LocalLeague.RoundRobin(players, true).ToArray();
            using var repeat = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            using var waiting = new CancellationTokenSource();
            var finished = new List<LeagueGameProgress>();
            var playingSeenInStore = false;
            var otherRequest = Path.Combine(directory, "other.json");
            var other = LocalLeagueRun.RunAsync(otherRequest, executable, "Shogi", "Shogi",
                players, fixtures, period, TimeSpan.Zero, _ => { }, waiting.Token);
            var request = Path.Combine(directory, "league.json");
            var recurring = LocalLeagueRun.RunAsync(request, executable, "Go", "Go",
                players, fixtures, TimeSpan.FromMilliseconds(700), TimeSpan.Zero, update =>
                {
                    if (update.Event.Phase == LeagueEventPhase.Playing)
                        playingSeenInStore |= LeagueEventStore.Active().Any(row => row.Game == "Go" && row.Phase == LeagueEventPhase.Playing);
                    if (update.Result is null) return;
                    finished.Add(update);
                    if (finished.Count == 3) repeat.Cancel();
                }, repeat.Token);
            try
            {
                var active = LeagueEventStore.Active();
                Check(active.Length == 2 && active.All(row => row.Phase == LeagueEventPhase.Waiting && row.NextAt.HasValue),
                    "both instances are listed before either league plays");
                Check(!Directory.Exists(Path.Combine(directory, "Kifu")), "the first game must wait for the scheduled time");
                await WaitForCancellation(recurring);
                Check(playingSeenInStore, "playing is visible across processes");
                Check(finished.Count == 3 && finished[0].Round == 1 && finished[1].Round == 1 && finished[2].Round == 2,
                    "the completed round robin must start another round automatically");
                Check(finished.Select(item => item.Result!.RecordPath).All(File.Exists), "every completed match retains its record");
                Check(LeagueEventStore.Active().Single().Game == "Shogi", "stopping one schedule leaves the other running");
            }
            finally
            {
                repeat.Cancel();
                waiting.Cancel();
                await WaitForCancellation(other);
            }
            Check(LeagueEventStore.Active().Length == 0, "stopping the final schedule removes it from the list");
            Console.WriteLine("PASS: interval, bounded jitter, recurring rounds, active event states and independent cancellation.");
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

    private static async Task WaitForCancellation(Task run)
    {
        try { await run; throw new InvalidOperationException("League unexpectedly completed."); }
        catch (OperationCanceledException) when (run.IsCanceled) { }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
