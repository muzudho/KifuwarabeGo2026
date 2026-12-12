namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.GameRecords;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

internal static class LocalLeagueRun
{
    internal static async Task RunAsync(Guid id, CancellationToken token, TimeProvider? clock = null, SemaphoreSlim? rotation = null)
    {
        clock ??= TimeProvider.System;
        var reservation = LeagueEventStore.Read(id);
        var state = LeagueEventStore.Status(id) ??
            new LeagueEventStatus(reservation.RotatingHour
                ? LeagueHourRotation.NextSlot(reservation.GameKey, TimeZoneInfo.ConvertTime(reservation.CreatedAt, clock.LocalTimeZone))
                : reservation.CreatedAt + reservation.Interval, null, LeagueEventPhase.Queued, 0, 0, null, []);

        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (!LeagueEventStore.IsRequested(id)) return;
            var scheduledAt = state.Slot;
            var due = reservation.RotatingHour ? scheduledAt : state.Phase == LeagueEventPhase.Waiting && state.NextAt is { } savedDue
                ? savedDue : WithJitter(scheduledAt, reservation.Jitter, Random.Shared.NextDouble());
            var now = clock.GetUtcNow();
            if (reservation.RotatingHour && due + LeagueHourRotation.Window <= now)
                scheduledAt = due = LeagueHourRotation.NextSlot(reservation.GameKey, clock.GetLocalNow());
            if (!reservation.RotatingHour && due < now && (state.Phase != LeagueEventPhase.Waiting || now - due >= reservation.Interval))
            {
                scheduledAt = NextAfter(scheduledAt, now, reservation.Interval);
                due = WithJitter(scheduledAt, reservation.Jitter, Random.Shared.NextDouble());
                if (due <= now)
                {
                    scheduledAt += reservation.Interval;
                    due = WithJitter(scheduledAt, reservation.Jitter, Random.Shared.NextDouble());
                }
            }
            state = state with { Slot = scheduledAt, NextAt = due, Phase = LeagueEventPhase.Waiting, Error = null };
            LeagueEventStore.Update(id, state);
            await WaitUntilAsync(due, clock, token);
            token.ThrowIfCancellationRequested();
            if (!LeagueEventStore.IsRequested(id)) return;

            var gate = reservation.RotatingHour ? rotation : null;
            if (gate is not null)
            {
                var remaining = due + LeagueHourRotation.Window - clock.GetUtcNow();
                if (remaining <= TimeSpan.Zero || !await gate.WaitAsync(remaining, token)) continue;
            }
            try
            {
                token.ThrowIfCancellationRequested();
                if (!LeagueEventStore.IsRequested(id)) return;
                if (reservation.RotatingHour && clock.GetUtcNow() >= due + LeagueHourRotation.Window) continue;

                // Read the saved reservation at dispatch, independently of any editor window.
                reservation = LeagueEventStore.Read(id);
                var schedule = LocalLeague.RoundRobin(reservation.Players, reservation.Reverse).ToArray();
                var index = (int)(state.Completed % schedule.Length);
                if (index == 0 || state.Archive is null)
                {
                    state = state with { Archive = CreateArchive(reservation.GameKey, clock.GetLocalNow()), Results = [] };
                }

                state = state with { Phase = LeagueEventPhase.Playing, NextAt = null, ActiveIndex = index };
                LeagueEventStore.Update(id, state);
                var path = LeagueEventStore.MatchPath(id);
                var result = await PlayAsync(path, reservation.Executable, state.Archive!, schedule[index], index + 1, token);
                state = state with { Results = [.. state.Results, new LeagueCompletedGame(index + 1, result)] };
                if (result.Outcome is null)
                    state = state with { Phase = LeagueEventPhase.Error, Error = result.Error ?? "対局結果を取得できませんでした。" };
                else
                    state = state with
                    {
                        Completed = state.Completed + 1,
                        Phase = reservation.RotatingHour && state.Completed + 1 == schedule.Length
                            ? LeagueEventPhase.Finished : LeagueEventPhase.Queued,
                        Slot = NextAfter(scheduledAt, clock.GetUtcNow(), reservation.Interval),
                        ActiveIndex = (index + 1) % schedule.Length,
                    };
                LeagueEventStore.Update(id, state);
                LocalLeague.Write(Path.Combine(state.Archive!, "league.json"), new
                {
                    schemaVersion = 1, game = reservation.GameKey, players = reservation.Players, schedule, completed = state.Results,
                });
                if (state.Phase is LeagueEventPhase.Error or LeagueEventPhase.Finished) return;
            }
            finally { gate?.Release(); }
        }
    }

    private static string CreateArchive(string game, DateTimeOffset now)
    {
        var roomId = "local-league:" + game.ToLowerInvariant();
        var storage = GameRecordStorage.Read(roomId, game);
        var root = storage.TryUsePrimary(out var primary) ? primary : Path.Combine(LobbyDataDirectory.Root, "Kifu", game);
        var archive = Path.Combine(root, "LocalLeague", now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(archive);
        GameRecordStorage.ReportUsedDirectory(roomId, root);
        return archive;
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

    private static async Task<LeagueGameResult> PlayAsync(string path, string executable, string archive,
        LeagueFixture fixture, int number, CancellationToken token)
    {
        var resultPath = LocalLeague.ResultPath(path);
        var stopPath = LocalLeague.StopPath(path);
        LocalLeague.Write(path, new LeagueGameRequest(LeagueGameRequest.Version, Environment.ProcessId,
            fixture.First, fixture.Second, Path.Combine(archive, $"game-{number:D4}-{Guid.NewGuid():N}")));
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
