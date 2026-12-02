namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Microsoft.Xna.Framework;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Domain;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.CgosMatchNotification;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Connect;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connections;
using KifuwarabeGo2026.Reference.PlayDomain.Go;

public partial class Game1
{
    private readonly RemoteConnectionRegistry _remoteConnections = new();
    private bool _isConnectionsOpen;
    private string _selectedConnection = "";
    private (string Id, string RunId)? _connectionToStop;
    private string _connectionsMessage = "";
    private const string CgosPrimary = "cgos-primary", CgosPractice = "cgos-practice", CgosAdmin = "cgos-admin", Csa = "csa";

    private void InitializeRemoteConnections()
    {
        _remoteConnections.Register(CgosPrimary, () => CgosActivity(_cgosBlackConnectionProcess, false),
            () => StopCgosPlayerConnectionProcessAsync(GoStone.Black, _cgosBlackConnectionProcess), _cgosBlackConnectionProcess.Dispose);
        _remoteConnections.Register(CgosPractice, () => CgosActivity(_cgosWhiteConnectionProcess, true),
            () => StopCgosPlayerConnectionProcessAsync(GoStone.White, _cgosWhiteConnectionProcess), _cgosWhiteConnectionProcess.Dispose);
        _remoteConnections.Register(CgosAdmin, () => new(_cgosAdminProcess.IsRunning,
            _cgosAdminProcess.IsRunning ? RemoteConnectionPhase.Waiting : RemoteConnectionPhase.Disconnected, _session.CgosAdminStatusMessage),
            () => _cgosAdminProcess.StopAsync(), _cgosAdminProcess.Dispose);
        _remoteConnections.Register(Csa, CsaActivity, async () =>
        {
            _csaConnectorProcess.Stop(); while (_csaConnectorProcess.IsRunning) await Task.Delay(40).ConfigureAwait(false);
        }, _csaConnectorProcess.Dispose);
    }
    private RemoteConnectionActivity CgosActivity(CgosConnectionProcess process, bool practice)
    {
        var observation = practice ? _cgosPracticeUnexpectedGame : _cgosGameObservation;
        var status = practice ? _session.CgosWhiteConnectionStatusMessage : _session.CgosBlackConnectionStatusMessage;
        var phase = process.IsStopping ? RemoteConnectionPhase.Stopping : status.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase) ? RemoteConnectionPhase.Error :
            process.IsRunning ? observation.IsStarted && !observation.IsFinished ? RemoteConnectionPhase.Playing : RemoteConnectionPhase.Waiting :
            observation.IsFinished ? RemoteConnectionPhase.Finished : RemoteConnectionPhase.Disconnected;
        return new(process.IsRunning, phase, status, observation.MoveCount, !practice && observation.IsStarted);
    }
    private RemoteConnectionActivity CsaActivity()
    {
        var running = _csaConnectorProcess.IsRunning; var status = _csaConnectorProcess.Status;
        var moves = 0; var finished = false; var error = status.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase);
        var state = _csaConnectorProcess.State;
        if (state is { ValueKind: JsonValueKind.Object } value)
        {
            if (value.TryGetProperty("moveNumber", out var number) && number.ValueKind == JsonValueKind.Number) number.TryGetInt32(out moves);
            if (value.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object)
            { finished = true; error |= result.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String && code.GetString() == "error"; }
        }
        var phase = error ? RemoteConnectionPhase.Error : running && _csaConnectorProcess.WaitingForNext ? RemoteConnectionPhase.Waiting : finished ? RemoteConnectionPhase.Finished :
            running ? state is null ? RemoteConnectionPhase.Waiting : RemoteConnectionPhase.Playing : RemoteConnectionPhase.Disconnected;
        return new(running, phase, status, moves, state is not null);
    }
    private void RecordCgosStart(GoStone? stone)
    {
        var profile = _session.SelectedCgosConnectionProfile;
        var entry = stone == GoStone.Black ? _session.SelectedCgosBlackEntryProfile?.DisplayName :
            stone == GoStone.White ? _session.SelectedCgosWhiteEntryProfile?.DisplayName : "管理接続";
        if (stone == GoStone.Black) _cgosGameObservation.Reset();
        if (stone == GoStone.White) _cgosPracticeUnexpectedGame.Reset();
        _remoteConnections.Started(stone == GoStone.Black ? CgosPrimary : stone == GoStone.White ? CgosPractice : CgosAdmin,
            new(stone is null ? "CGOS 管理" : stone == GoStone.Black ? "CGOS" : "CGOS 練習", "囲碁", $"{profile.DisplayName} ({profile.Host}:{profile.Port})", entry ?? "エントリー未指定"));
    }
    private void TickRemoteConnections()
    {
        if (_session.UseKind == GoAppUseKind.CgosClient || _cgosBlackConnectionProcess.IsRunning || _cgosWhiteConnectionProcess.IsRunning || _cgosAdminProcess.IsRunning || _remoteConnections.Snapshots().Any(row => row.Id != Csa))
        {
            UpdateCgosConnectionProcessStatus(); UpdateCgosAdminProcessStatus(); UpdateCgosGameObservation();
            if (_session.UseKind == GoAppUseKind.CgosClient) UpdateCgosMatchNotification();
        }
    }
    private void ReturnToLobbyWithConnections()
    {
        _gameServerSelector=null;_gameServerReadOnly=null;
        EndCsaField(); _csaWatching = false; _isCsaConnectorOpen = false; _isConnectionsOpen = false;
        _connectionToStop = null; _cgosMatchNotificationMode = CgosMatchNotificationMode.None;
        _session.ReturnToLobbyKeepingConnections(); _lobbyInput.OpenHome();
        GuiOperationLog.User("Returned to lobby with connections running");
    }
    private void OpenConnections()
    {
        _isCsaConnectorOpen = false; _isConnectionsOpen = true; _connectionToStop = null; _connectionsMessage = "";
        var rows = _remoteConnections.Snapshots(); if (!rows.Any(row => row.Id == _selectedConnection)) _selectedConnection = rows.FirstOrDefault()?.Id ?? "";
    }
    private void OpenConnectionView(string id, bool watch)
    {
        _isConnectionsOpen = false; _connectionToStop = null;
        if (id == Csa)
        {
            OpenCsaConnector(false); _csaUi?.EnterConnection(); _csaWatching = watch;
        }
        else
        {
            _session.SelectUseKind(GoAppUseKind.CgosClient);
            if (watch && id == CgosPrimary) _session.OpenCgosWatchingScreen();
            else
            {
                if (_session.CurrentMode.Kind == GoAppModeKind.Reviewing) _session.ReturnFromReviewingToResting();
                _session.ReturnToCgosConnectionScreen();
            }
        }
        GuiOperationLog.User("Opened connection view", id + (watch ? "/watch" : "/connection"));
    }
    private void HandleConnectionsClick(Point point)
    {
        var rows = _remoteConnections.Snapshots();
        if (ConnectionSessionsScreen.Back.IsHit(point)) { ReturnToLobbyWithConnections(); return; }
        if (_connectionToStop is { } pending)
        {
            if (ConnectionSessionsScreen.Cancel.IsHit(point)) _connectionToStop = null;
            else if (ConnectionSessionsScreen.Confirm.IsHit(point)) { _connectionToStop = null; _ = StopListedConnection(pending.Id, pending.RunId); }
            return;
        }
        for (var i = 0; i < rows.Count; i++) if (ConnectionSessionsScreen.Row(i).Contains(point)) { _selectedConnection = rows[i].Id; return; }
        var selected = rows.FirstOrDefault(row => row.Id == _selectedConnection); if (selected is null) return;
        if (ConnectionSessionsScreen.Open.IsHit(point)) OpenConnectionView(selected.Id, false);
        else if (ConnectionSessionsScreen.Watch.IsHit(point) && selected.Activity.CanWatch) OpenConnectionView(selected.Id, true);
        else if (ConnectionSessionsScreen.Stop.IsHit(point) && selected.Activity.IsRunning) _connectionToStop = (selected.Id, selected.RunId);
    }
    private async Task StopListedConnection(string id, string runId)
    {
        var stopped = await _remoteConnections.StopAsync(id, runId);
        _connectionsMessage = stopped ? "指定した接続を終了しました。他の接続は続行しています。" : "接続が変更されたか、切断できませんでした。状態を確認してください。";
        GuiOperationLog.User("Requested connection stop", id);
    }
    private void DrawConnections(Point mouse) => ConnectionSessionsScreen.Draw(_presentationServices!.Stationery, mouse,
        _remoteConnections.Snapshots(), _selectedConnection, _connectionToStop is not null, _connectionsMessage,
        "PID " + Environment.ProcessId + (LobbyDataDirectory.IsIsolated ? " / 別設定" : " / 標準設定"));
    private void StartAnotherLobby()
    {
        if (IsCatalogSaveInProgress) { ShowMessage("設定を保存しています。完了後にもう一度開いてください。", "別のロビー"); return; }
        try { var directory = LobbyProcessLauncher.StartNewLobby(); GuiOperationLog.User("Started independent lobby", directory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception or JsonException)
        { ShowMessage(error.Message, "別のロビー"); }
    }
}
