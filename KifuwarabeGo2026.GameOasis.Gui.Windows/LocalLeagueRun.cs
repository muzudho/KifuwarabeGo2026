namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.GameRecords;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

internal sealed record LeagueGameProgress(LeagueEventStatus Event, string? Archive, long Round, int ActiveIndex,
    LeagueGameResult? Result = null);

internal static class LocalLeagueRun
{
    private sealed record CompletedGame(int Number, LeagueGameResult Result);

    internal static async Task RunAsync(string requestPath, string executable, string game, string gameName,
        IReadOnlyList<LeaguePlayer> players, IReadOnlyList<LeagueFixture> schedule, TimeSpan interval, TimeSpan jitter,
        Action<LeagueGameProgress> report, CancellationToken token, TimeProvider? clock = null)
    {
        if (interval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval));
        if (jitter < TimeSpan.Zero || jitter >= interval / 2) throw new ArgumentOutOfRangeException(nameof(jitter));
        if (schedule.Count == 0) throw new ArgumentException("A league requires at least one fixture.", nameof(schedule));
        clock ??= TimeProvider.System;
        using var process = Process.GetCurrentProcess();
        var eventPath = LeagueEventStore.CreatePath();
        var initial = new LeagueEventStatus(process.Id, process.StartTime.ToUniversalTime(), gameName, interval, jitter,
            LeagueEventPhase.Waiting, null, 0, "", "");
        var slot = clock.GetUtcNow() + interval;
        var round = 0L;
        var total = 0L;
        string? archive = null;
        try
        {
            while (true)
            {
                var completed = new List<CompletedGame>();
                string? roundArchive = null;
                for (var index = 0; index < schedule.Count; index++)
                {
                    token.ThrowIfCancellationRequested();
                    var fixture = schedule[index];
                    var next = initial with { Completed = total, First = fixture.First.Name, Second = fixture.Second.Name };
                    var due = WithJitter(slot, jitter, Random.Shared.NextDouble());
                    if (due <= clock.GetUtcNow())
                    {
                        slot = NextAfter(slot, clock.GetUtcNow(), interval);
                        due = WithJitter(slot, jitter, Random.Shared.NextDouble());
                        if (due <= clock.GetUtcNow())
                        {
                            slot += interval;
                            due = WithJitter(slot, jitter, Random.Shared.NextDouble());
                        }
                    }
                    var waiting = next with { NextAt = due };
                    LocalLeague.Write(eventPath, waiting);
                    report(new(waiting, archive, round, index));
                    await WaitUntilAsync(due, clock, token);
                    token.ThrowIfCancellationRequested();

                    if (roundArchive is null)
                    {
                        var roomId = "local-league:" + game.ToLowerInvariant();
                        var storage = GameRecordStorage.Read(roomId, game);
                        var root = storage.TryUsePrimary(out var primary) ? primary : Path.Combine(LobbyDataDirectory.Root, "Kifu", game);
                        roundArchive = Path.Combine(root, "LocalLeague",
                            clock.GetLocalNow().ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                        Directory.CreateDirectory(roundArchive);
                        GameRecordStorage.ReportUsedDirectory(roomId, root);
                        archive = roundArchive;
                        round++;
                    }
                    var summary = Path.Combine(roundArchive, "league.json");
                    var playing = next with { Phase = LeagueEventPhase.Playing };
                    LocalLeague.Write(eventPath, playing);
                    report(new(playing, archive, round, index));
                    var result = await PlayAsync(requestPath, executable, roundArchive, fixture, index + 1, token);
                    completed.Add(new(index + 1, result));
                    LocalLeague.Write(summary, new { schemaVersion = 1, game, players, schedule, completed });
                    if (result.Outcome is null) throw new IOException(result.Error ?? "対局結果を取得できませんでした。");
                    total++;
                    report(new(playing with { Completed = total }, archive, round, index, result));
                    slot = NextAfter(slot, clock.GetUtcNow(), interval);
                }
            }
        }
        finally { DeleteTemporary(eventPath); }
    }

    internal static DateTimeOffset WithJitter(DateTimeOffset slot, TimeSpan jitter, double sample) =>
        slot.AddTicks((long)(jitter.Ticks * (sample * 2 - 1)));

    internal static DateTimeOffset NextAfter(DateTimeOffset previous, DateTimeOffset now, TimeSpan interval)
    {
        var elapsed = now - previous;
        return previous + interval * (elapsed < TimeSpan.Zero ? 1 : (elapsed.Ticks / interval.Ticks) + 1);
    }

    private static async Task WaitUntilAsync(DateTimeOffset due, TimeProvider clock, CancellationToken token)
    {
        while (due - clock.GetUtcNow() is { } delay && delay > TimeSpan.Zero)
            await Task.Delay(delay, clock, token);
    }

    private static async Task<LeagueGameResult> PlayAsync(string requestPath, string executable, string archive,
        LeagueFixture fixture, int number, CancellationToken token)
    {
        var path = requestPath + "." + number + ".match.json";
        var resultPath = LocalLeague.ResultPath(path);
        var stopPath = LocalLeague.StopPath(path);
        LocalLeague.Write(path, new LeagueGameRequest(LeagueGameRequest.Version, Environment.ProcessId,
            fixture.First, fixture.Second, Path.Combine(archive, $"game-{number:D4}")));
        try
        {
            var startInfo = new ProcessStartInfo(executable)
            {
                WorkingDirectory = Path.GetDirectoryName(executable),
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            if (Path.GetExtension(executable).Equals(".dll", StringComparison.OrdinalIgnoreCase))
            {
                startInfo.FileName = "dotnet";
                startInfo.ArgumentList.Add(executable);
            }
            startInfo.ArgumentList.Add(LeagueGameRequest.Command);
            startInfo.ArgumentList.Add(path);
            using var worker = Process.Start(startInfo) ?? throw new IOException("対局サービスを起動できませんでした。");
            try { await worker.WaitForExitAsync(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                File.WriteAllText(stopPath, "");
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try { await worker.WaitForExitAsync(deadline.Token); }
                catch (OperationCanceledException)
                {
                    if (!worker.HasExited) worker.Kill(entireProcessTree: true);
                    await worker.WaitForExitAsync();
                }
                throw;
            }
            var result = File.Exists(resultPath) ? LocalLeague.Read<LeagueGameResult>(resultPath)
                : new(null, null, $"対局サービスが結果を返さず終了しました（終了コード {worker.ExitCode}）。");
            if (result.Outcome.HasValue && (worker.ExitCode != 0 || !File.Exists(result.RecordPath)))
                return new(null, result.RecordPath, "対局サービスが正常終了しなかったか、棋譜が見つかりません。");
            return result;
        }
        finally
        {
            DeleteTemporary(path);
            DeleteTemporary(resultPath);
            DeleteTemporary(stopPath);
        }
    }

    internal static void DeleteTemporary(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
