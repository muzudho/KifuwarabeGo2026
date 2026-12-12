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
        var games = new[] { "Go", "Shogi", "Renju", "Chess" };
        Check(games.Select(game => LeagueHourRotation.NextSlot(game, origin))
                .SequenceEqual(Enumerable.Range(0, 4).Select(index => origin.AddMinutes(index * 15))),
            "the hour rotation must allocate the four consecutive quarter-hour windows");
        Check(LeagueHourRotation.NextSlot("Shogi", origin.AddMinutes(31)) == origin.AddMinutes(75),
            "a missed window must advance to that game's slot in the next hour");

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
            var unsupported = go with { Id = Guid.NewGuid(), SchemaVersion = 99 };
            LocalLeague.Write(Path.Combine(LeagueEventStore.DirectoryPath, $"{unsupported.Id:N}.reservation.json"), unsupported);
            Check(LeagueEventStore.Listed().Length == 2, "an unsupported reservation must not hide other schedules or crash the monitor");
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

            var participants = Enumerable.Range(1, 6).Select(index => Player(index.ToString())).ToArray();
            Check(LocalLeague.RoundRobin(participants, true).Count() == 30, "six players with both sides produce thirty fixtures");
            var rotating = go with
            {
                Id = Guid.NewGuid(), SchemaVersion = LeagueReservation.RotatingVersion, Players = participants,
                Interval = LeagueHourRotation.Interval, CreatedAt = origin.AddHours(-1), RotatingHour = true,
            };
            LeagueEventStore.Save(rotating);
            LeagueEventStore.Update(rotating.Id, new(origin, origin, LeagueEventPhase.Waiting, 29, 29, null, []));
            using var rotation = new SemaphoreSlim(0, 1);
            using var roundDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var finalFixture = LocalLeagueRun.RunAsync(rotating.Id, roundDeadline.Token, new FixedClock(origin.AddMinutes(1)), rotation);
            Check(!finalFixture.IsCompleted && LeagueEventStore.Status(rotating.Id)?.Phase == LeagueEventPhase.Waiting,
                "a rotation fixture must wait while the shared match slot is occupied");
            rotation.Release();
            await finalFixture;
            Check(LeagueEventStore.Status(rotating.Id) is { Phase: LeagueEventPhase.Finished, Completed: 30 } &&
                  !LeagueEventStore.Listed().Single().IsActive, "the rotation must stop after completing one round");
            Console.WriteLine("PASS: persisted schedules, recurring rounds, independent stop, and exclusive hourly rotation.");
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

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
