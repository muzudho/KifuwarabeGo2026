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

internal sealed record LeagueGameProgress(string Archive, int ActiveIndex, LeagueGameResult? Result = null);

internal static class LocalLeagueRun
{
    private sealed record CompletedGame(int Number, LeagueGameResult Result);

    internal static async Task RunAsync(string requestPath, string executable, string game,
        IReadOnlyList<LeaguePlayer> players, IReadOnlyList<LeagueFixture> schedule,
        Action<LeagueGameProgress> report, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var roomId = "local-league:" + game.ToLowerInvariant();
        var storage = GameRecordStorage.Read(roomId, game);
        var root = storage.TryUsePrimary(out var primary) ? primary : Path.Combine(LobbyDataDirectory.Root, "Kifu", game);
        var archive = Path.Combine(root, "LocalLeague", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(archive);
        GameRecordStorage.ReportUsedDirectory(roomId, root);
        var summary = Path.Combine(archive, "league.json");
        var completed = new List<CompletedGame>();

        void Save() => LocalLeague.Write(summary, new { schemaVersion = 1, game, players, schedule, completed });
        Save();
        for (var index = 0; index < schedule.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            report(new(archive, index));
            var result = await PlayAsync(requestPath, executable, archive, schedule[index], index + 1, token);
            completed.Add(new(index + 1, result));
            Save();
            if (result.Outcome is null) throw new IOException(result.Error ?? "対局結果を取得できませんでした。");
            report(new(archive, index, result));
        }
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
