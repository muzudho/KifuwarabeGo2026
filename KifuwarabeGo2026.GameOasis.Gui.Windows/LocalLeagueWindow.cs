namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using global::GameOasis.Shared.GameRecords;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

internal sealed class LocalLeagueWindow : Form
{
    private sealed record Game(string Key, string Name, string Protocol, string First, string Second)
    {
        public override string ToString() => Name;
    }

    private sealed record Provider(Game Game, string Executable)
    {
        public override string ToString() => Game.Name;
    }

    private sealed record Participant(LeaguePlayer Player)
    {
        public override string ToString() => Player.Name;
    }

    private sealed record CompletedGame(int Number, LeagueGameResult Result);

    private static readonly Game[] Games =
    [
        new("Go", "囲碁", "GTP", "黒", "白"),
        new("Shogi", "将棋", "USI", "先手", "後手"),
        new("Renju", "連珠", "renju-json-v1", "黒", "白"),
        new("Chess", "チェス", "UCI", "白", "黒"),
    ];

    private readonly LocalApplicationRequest request;
    private readonly string requestPath;
    private readonly Button create = new() { Text = "リーグを作成する", AutoSize = true };
    private readonly ComboBox games = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    private readonly CheckedListBox entries = new() { Dock = DockStyle.Fill, CheckOnClick = true };
    private readonly CheckBox reverse = new() { Text = "先後を入れ替えて各組２局", Checked = true, AutoSize = true };
    private readonly ListBox fixtures = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };
    private readonly Button start = new() { Text = "開始", AutoSize = true };
    private readonly Button stop = new() { Text = "中断", AutoSize = true, Enabled = false };
    private readonly Button showRecords = new() { Text = "棋譜フォルダーを開く", AutoSize = true, Enabled = false };
    private readonly Label status = new() { AutoSize = true, Padding = new(3, 7, 3, 0) };
    private readonly Label standings = new() { AutoSize = true, Padding = new(4) };
    private readonly TableLayoutPanel setup = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Visible = false };
    private CancellationTokenSource? cancellation;
    private bool closeWhenStopped;
    private string? archive;

    private LocalLeagueWindow(string requestPath, LocalApplicationRequest request)
    {
        this.requestPath = requestPath;
        this.request = request;
        Text = "Game Oasis — ローカルリーグ";
        ClientSize = new(810, 570);
        MinimumSize = new(660, 470);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new(12) };
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.Controls.Add(new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Controls = { create, status } }, 0, 0);
        layout.Controls.Add(setup, 0, 1);
        Controls.Add(layout);

        setup.ColumnStyles.Add(new(SizeType.Percent, 37));
        setup.ColumnStyles.Add(new(SizeType.Percent, 63));
        setup.RowStyles.Add(new(SizeType.AutoSize));
        setup.RowStyles.Add(new(SizeType.AutoSize));
        setup.RowStyles.Add(new(SizeType.Percent, 100));
        setup.RowStyles.Add(new(SizeType.AutoSize));
        setup.RowStyles.Add(new(SizeType.AutoSize));
        var settings = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Controls = { games, reverse } };
        setup.Controls.Add(settings, 0, 0);
        setup.SetColumnSpan(settings, 2);
        setup.Controls.Add(new Label { Text = "エントリー", AutoSize = true, Padding = new(4) }, 0, 1);
        setup.Controls.Add(new Label { Text = "対局予定", AutoSize = true, Padding = new(4) }, 1, 1);
        setup.Controls.Add(entries, 0, 2);
        setup.Controls.Add(fixtures, 1, 2);
        setup.Controls.Add(standings, 0, 3);
        setup.SetColumnSpan(standings, 2);
        var commands = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Controls = { start, stop, showRecords } };
        setup.Controls.Add(commands, 0, 4);
        setup.SetColumnSpan(commands, 2);

        create.Click += (_, _) => CreateLeague();
        games.SelectedIndexChanged += (_, _) => LoadEntries();
        reverse.CheckedChanged += (_, _) => Preview();
        entries.ItemCheck += (_, _) => BeginInvoke((Action)Preview);
        start.Click += async (_, _) => await RunLeague();
        stop.Click += (_, _) => cancellation?.Cancel();
        showRecords.Click += (_, _) =>
        {
            if (archive is null) return;
            try { Process.Start(new ProcessStartInfo(archive) { UseShellExecute = true }); }
            catch (Exception error) when (error is not OutOfMemoryException) { status.Text = error.Message; }
        };
        FormClosing += (_, eventArgs) =>
        {
            if (cancellation is null) return;
            eventArgs.Cancel = true;
            closeWhenStopped = true;
            cancellation.Cancel();
        };
    }

    internal static void Run(string path)
    {
        try
        {
            System.Windows.Forms.Application.EnableVisualStyles();
            using var window = new LocalLeagueWindow(path, LocalApplicationRequest.Read(path));
            System.Windows.Forms.Application.Run(window);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            MessageBox.Show(error.Message, "ローカルリーグ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            DeleteTemporary(path);
            DeleteTemporary(LocalLeague.InstancePath(path));
        }
    }

    private void CreateLeague()
    {
        setup.Visible = true;
        games.Items.Clear();
        var catalog = new LocalApplicationCatalog(Path.Combine(LobbyDataDirectory.Root, "local-applications.local.json"));
        var providers = new Dictionary<string, Provider>();
        var executable = Environment.ProcessPath;
        if (executable is not null)
        {
            if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                executable = System.Reflection.Assembly.GetEntryAssembly()!.Location;
            var go = Games.Single(game => game.Key == "Go");
            providers.Add(go.Key, new(go, executable));
        }
        try
        {
            foreach (var registration in catalog.Load())
            {
                try
                {
                    var manifest = LocalApplicationManifest.Read(registration.ManifestPath);
                    var game = Games.FirstOrDefault(value => value.Key == manifest.LocalLeagueGame);
                    if (manifest.Id == registration.Id && game is not null)
                        providers.TryAdd(game.Key, new(game, manifest.ExecutablePath(registration.ManifestPath)));
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or FormatException or System.Text.Json.JsonException) { }
            }
            foreach (var game in Games)
                if (providers.TryGetValue(game.Key, out var provider)) games.Items.Add(provider);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            status.Text = error.Message;
            return;
        }
        if (games.Items.Count > 0) games.SelectedIndex = 0;
        else status.Text = "対応する対局サービスの local-app.json を登録してください。";
        Preview();
    }

    private void LoadEntries()
    {
        entries.Items.Clear();
        if (games.SelectedItem is not Provider provider) return;
        try { LocalLeague.Write(LocalLeague.InstancePath(requestPath), provider.Game.Name); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        foreach (var entry in request.Entries)
        {
            var engine = request.Engines.FirstOrDefault(e => e.Id == entry.EngineId &&
                e.ConfirmedProtocols.Any(protocol => protocol.Equals(provider.Game.Protocol, StringComparison.OrdinalIgnoreCase)));
            if (engine is not null)
                entries.Items.Add(new Participant(new(entry.Id, entry.Name, engine.Executable, engine.Arguments,
                    engine.WorkingDirectory, entry.Options)));
        }
        Preview();
    }

    private LeaguePlayer[] SelectedPlayers() =>
        entries.CheckedItems.Cast<Participant>().Select(p => p.Player).ToArray();

    private void Preview()
    {
        if (cancellation is not null || games.SelectedItem is not Provider provider) return;
        var schedule = LocalLeague.RoundRobin(SelectedPlayers(), reverse.Checked).ToArray();
        fixtures.Items.Clear();
        foreach (var fixture in schedule)
            fixtures.Items.Add(FixtureLabel(provider.Game, fixture));
        status.Text = schedule.Length == 0 ? "エントリーを２件以上選んでください。" : $"{schedule.Length} 局";
        start.Enabled = schedule.Length > 0;
    }

    private static string FixtureLabel(Game game, LeagueFixture fixture) =>
        $"{game.First} {fixture.First.Name} — {game.Second} {fixture.Second.Name}";

    private async Task RunLeague()
    {
        if (cancellation is not null || games.SelectedItem is not Provider provider) return;
        var players = SelectedPlayers();
        var schedule = LocalLeague.RoundRobin(players, reverse.Checked).ToArray();
        if (schedule.Length == 0) return;
        var played = new List<CompletedGame>();
        var scores = players.ToDictionary(player => player.EntryId, _ => 0d);
        using var source = new CancellationTokenSource();
        cancellation = source;
        SetRunning(true);
        standings.Text = "";
        archive = null;
        showRecords.Enabled = false;
        try
        {
            var roomId = "local-league:" + provider.Game.Key.ToLowerInvariant();
            var storage = GameRecordStorage.Read(roomId, provider.Game.Key);
            var root = storage.TryUsePrimary(out var primary) ? primary : Path.Combine(LobbyDataDirectory.Root, "Kifu", provider.Game.Key);
            archive = Path.Combine(root, "LocalLeague", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(archive);
            GameRecordStorage.ReportUsedDirectory(roomId, root);
            showRecords.Enabled = true;
            var summary = Path.Combine(archive, "league.json");
            void Save() => LocalLeague.Write(summary, new { schemaVersion = 1, game = provider.Game.Key, players, schedule, completed = played });
            Save();
            for (var index = 0; index < schedule.Length; index++)
            {
                source.Token.ThrowIfCancellationRequested();
                var fixture = schedule[index];
                status.Text = $"対局中 {index + 1} / {schedule.Length}";
                fixtures.SelectedIndex = index;
                var result = await Play(provider, fixture, index + 1, source.Token);
                played.Add(new(index + 1, result));
                Save();
                if (result.Outcome is null) throw new IOException(result.Error ?? "対局結果を取得できませんでした。");
                fixtures.Items[index] = $"{FixtureLabel(provider.Game, fixture)} · {OutcomeLabel(provider.Game, result.Outcome.Value)}";
                if (result.Outcome == LeagueOutcome.Draw)
                {
                    scores[fixture.First.EntryId] += .5;
                    scores[fixture.Second.EntryId] += .5;
                }
                else scores[result.Outcome == LeagueOutcome.FirstWin ? fixture.First.EntryId : fixture.Second.EntryId]++;
                standings.Text = string.Join("   ", players.OrderByDescending(player => scores[player.EntryId])
                    .Select(player => $"{player.Name} {scores[player.EntryId]:0.0}"));
            }
            status.Text = $"全 {schedule.Length} 局が完了しました。";
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { status.Text = $"中断しました（結果保存 {played.Count} 局）。"; }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            status.Text = "リーグを停止しました。";
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            cancellation = null;
            SetRunning(false);
            if (closeWhenStopped) Close();
        }
    }

    private async Task<LeagueGameResult> Play(Provider provider, LeagueFixture fixture, int number, CancellationToken token)
    {
        var path = requestPath + "." + number + ".match.json";
        var resultPath = LocalLeague.ResultPath(path);
        var stopPath = LocalLeague.StopPath(path);
        LocalLeague.Write(path, new LeagueGameRequest(LeagueGameRequest.Version, Environment.ProcessId,
            fixture.First, fixture.Second, Path.Combine(archive!, $"game-{number:D4}")));
        try
        {
            var startInfo = new ProcessStartInfo(provider.Executable)
            {
                WorkingDirectory = Path.GetDirectoryName(provider.Executable),
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            if (Path.GetExtension(provider.Executable).Equals(".dll", StringComparison.OrdinalIgnoreCase))
            {
                startInfo.FileName = "dotnet";
                startInfo.ArgumentList.Add(provider.Executable);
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

    private static string OutcomeLabel(Game game, LeagueOutcome result) => result switch
    {
        LeagueOutcome.FirstWin => game.First + "勝ち",
        LeagueOutcome.SecondWin => game.Second + "勝ち",
        _ => "引き分け",
    };

    private void SetRunning(bool running)
    {
        create.Enabled = games.Enabled = entries.Enabled = reverse.Enabled = start.Enabled = !running;
        stop.Enabled = running;
    }

    private static void DeleteTemporary(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
