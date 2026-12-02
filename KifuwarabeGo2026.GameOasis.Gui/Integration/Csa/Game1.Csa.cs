namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OasisShogi.Connectors.Csa.Application;
using OasisShogi.Connectors.Csa.Gui;
using StationeryUI.MonoGame.Controls;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;

public partial class Game1
{
    private readonly CsaConnectorProcess _csaConnectorProcess = new();
    private bool _isCsaConnectorOpen;
    private bool _csaWatching;
    private CsaConnectionSession? _csaUi;
    private readonly TextBoxController _csaText = new(4096);
    private KeyboardState _previousCsaKeyboard;
    private bool _csaDeletePending;
    private string? _csaRunConfiguration;
    private static string CsaSessionDirectory => Path.Combine(Path.GetDirectoryName(CsaConnectionCatalog.DefaultPath)!, "Sessions", KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.InstanceId);

    private void OpenCsaConnector(bool selectServer=true)
    {
        try
        {
            _csaUi ??= new CsaConnectionSession(); RefreshCsaRegistrations();
            if(selectServer)OpenCsaGameServerSelector();else _isCsaConnectorOpen = true;
            GuiOperationLog.User("Opened CSA connector", _csaUi.IsConnection ? "connection" : "destinations");
        }
        catch (Exception error) when (CsaUiError(error)) { ShowMessage(error.Message, "CSA 接続先"); }
    }

    private void RefreshCsaRegistrations()
    { if (!_csaConnectorProcess.IsRunning) _csaUi?.SetRegistrations(_session.EntryProfiles, _session.GtpEngineProfiles, _session.ClientIdentityProfiles); }

    private void HandleCsaConnectorClick(Point point)
    {
        if (_csaUi is not { } state) return;
        if (_csaWatching)
        {
            if (CsaLiveBoardScreen.Lobby.IsHit(point)) ReturnToLobbyWithConnections();
            else if (CsaLiveBoardScreen.Back.IsHit(point)) _csaWatching = false;
            return;
        }
        RefreshCsaRegistrations();
        if (state.IsEditing)
        {
            var field = global::GameOasis.Shared.Gui.UniversalForms.UniversalFormEditor.Hit(
                OasisShogi.Connectors.Csa.Application.UniversalForms.CsaDestinationForm.Definition,
                i=>new(default,CsaConnectorScreens.Field(i)),point);
            if (field is { } selected) { BeginCsaField(selected); return; }
        }
        EndCsaField();
        try
        {
            if (!state.IsConnection && !state.IsEditing && !_csaConnectorProcess.IsRunning && !_csaDeletePending)
                for (var row = 0; row < 5; row++) if (CsaConnectorScreens.Row(row).Contains(point)) { state.Select(state.Page * 5 + row); return; }
            var command = CsaConnectorScreens.Hit(point, state, _csaConnectorProcess.IsRunning, _csaDeletePending);
            switch (command)
            {
                case CsaCommand.Lobby: ReturnToLobbyWithConnections(); break;
                case CsaCommand.Watch:
                    if (_csaConnectorProcess.State is not null) _csaWatching = true;
                    else state.Message = "対局データを待っています。接続・対局の開始後に表示できます。";
                    break;
                case CsaCommand.Back:
                    if (state.IsConnection) {state.Back();OpenCsaGameServerSelector();} else if(state.IsEditing)state.Back();else _isCsaConnectorOpen = false;
                    break;
                case CsaCommand.Add: state.BeginEdit(true); break;
                case CsaCommand.Edit: state.BeginEdit(false); break;
                case CsaCommand.Duplicate: state.BeginEdit(false, true); break;
                case CsaCommand.Delete: _csaDeletePending = state.Selected is not null; break;
                case CsaCommand.ConfirmDelete: state.Delete(); _csaDeletePending = false; break;
                case CsaCommand.CancelDelete: _csaDeletePending = false; break;
                case CsaCommand.Save: state.SaveEdit(); break;
                case CsaCommand.Discard: state.Back(); break;
                case CsaCommand.Previous: state.ChangePage(-1); break;
                case CsaCommand.Next: state.ChangePage(1); break;
                case CsaCommand.Connect: state.EnterConnection(); break;
                case CsaCommand.PreviousEntry: state.CycleEntry(-1); break;
                case CsaCommand.NextEntry: state.CycleEntry(1); break;
                case CsaCommand.Identity: state.CycleIdentity(); break;
                case CsaCommand.Stop: _csaConnectorProcess.Stop(); break;
                case CsaCommand.Check: StartCsaOperation(false); break;
                case CsaCommand.Play: StartCsaOperation(true); break;
                case CsaCommand.Import:
                    var path = _fileDialogService.OpenFile(new KifuwarabeGo2026.GameOasis.Gui.Application.OpenFileDialogOptions
                    { Title = "Import CSA configuration", Filters = [new KifuwarabeGo2026.GameOasis.Gui.Application.FileDialogFilter("Local configuration", ["*.local.json"])], CheckFileExists = true });
                    if (path is not null) state.Import(path);
                    break;
            }
            if (command != CsaCommand.None) GuiOperationLog.User("CSA connector action", command.ToString());
        }
        catch (Exception error) when (CsaUiError(error)) { state.Message = error.Message; GuiOperationLog.App("CSA connector action failed", error.GetType().Name); }
    }

    private void StartCsaOperation(bool play)
    {
        if (_csaUi is not { } state || !_remoteConnections.CanStart(Csa)) return;
        var registered = _lobbyGuiController.Connectors!.Csa ?? throw new InvalidOperationException("CSA コネクターが登録されていません。");
        var current = KifuwarabeGo2026.GameOasis.Storage.ConnectorManifestFile.LoadForExecutable(registered.ExecutablePath);
        if (current.Id != registered.Id || current.Transport != registered.Transport) throw new InvalidDataException("コネクターが変更されています。再登録してください。");
        var settings = state.CreateRunConfiguration(play);
        if (settings.RequiresLaunchSettings)
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(current.ManifestPath));
            if (!manifest.RootElement.TryGetProperty("capabilities", out var capabilities) ||
                !capabilities.EnumerateArray().Any(value => value.GetString() == "engine-launch-settings"))
                throw new InvalidDataException("引数・独自の作業フォルダー・USI オプションを使うには CSA Connector 1.1.0 以降へ更新してください。");
        }
        using var metadata = JsonDocument.Parse(File.ReadAllText(current.ManifestPath));
        var continuous = play && metadata.RootElement.TryGetProperty("capabilities", out var supported) &&
            supported.EnumerateArray().Any(value => value.GetString() == "continuous-play");
        CleanupCsaRunConfiguration();
        _csaRunConfiguration = settings.SaveTemporary(CsaSessionDirectory);
        try
        {
            state.Message = play && !continuous ? "単発対局：連続対局には対応版のコネクターへ更新してください。" : "";
            _csaConnectorProcess.Start(current, _csaRunConfiguration, continuous ? "play-continuous" : play ? "play" : "check");
            _remoteConnections.Started(Csa, new("CSA", "将棋", $"{state.Selected!.DisplayName} ({settings.Host}:{settings.Port})", state.EntryLabel));
        }
        catch { CleanupCsaRunConfiguration(); throw; }
    }

    private void CleanupCsaRunConfiguration()
    {
        if (_csaRunConfiguration is not { } path || _csaConnectorProcess.IsRunning) return;
        // Only a file created by this UI session may be removed.
        var root = Path.GetFullPath(CsaSessionDirectory) + Path.DirectorySeparatorChar;
        if (Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        _csaRunConfiguration = null;
    }

    private void BeginCsaField(int field)
    {
        EndCsaField(); if (_csaUi is not { IsEditing: true } state) return;
        state.ActiveField = field; _csaText.Begin(state.Draft[field]);
    }
    private void EndCsaField()
    {
        if (_csaUi?.ActiveField is { } field) { _csaUi.Draft[field] = _csaText.Text; _csaUi.ActiveField = null; }
        _csaText.Clear();
    }
    private void UpdateCsaConnectorKeyboard(KeyboardState keyboard, GameTime time, bool acceptsInput)
    {
        CleanupCsaRunConfiguration();
        if (!_isCsaConnectorOpen || _csaUi is not { } state || !acceptsInput) { _previousCsaKeyboard = keyboard; return; }
        if (keyboard.IsKeyDown(Keys.Escape) && _previousCsaKeyboard.IsKeyUp(Keys.Escape))
        {
            if (_csaWatching) _csaWatching = false;
            else if (state.ActiveField is not null) EndCsaField();
            else if (_csaDeletePending) _csaDeletePending = false;
            else if(state.IsConnection){state.Back();OpenCsaGameServerSelector();} else if(state.IsEditing)state.Back();else _isCsaConnectorOpen = false;
        }
        else if (state.IsEditing && keyboard.IsKeyDown(Keys.Tab) && _previousCsaKeyboard.IsKeyUp(Keys.Tab))
        { var field = state.ActiveField ?? -1; BeginCsaField((field + (IsShiftDown(keyboard) ? 7 : 1) + 8) % 8); }
        else if (state.ActiveField is { } field)
        {
            var action = _csaText.HandleKeyboard(keyboard, _previousCsaKeyboard, time, _clipboardService, allowClipboardExport: field != 4);
            state.Draft[field] = _csaText.Text;
            if (action is TextBoxKeyboardAction.Commit or TextBoxKeyboardAction.Cancel) EndCsaField();
        }
        _previousCsaKeyboard = keyboard;
    }
    private bool TryInputCsaCharacter(char value)
    {
        if (!_isCsaConnectorOpen || _csaUi?.ActiveField is not { } field) return false;
        _csaText.TryInputCharacter(value); _csaUi.Draft[field] = _csaText.Text; return true;
    }
    private void DrawCsaConnector(Point mouse)
    {
        if (_csaWatching) { CsaLiveBoardScreen.Draw(_presentationServices!.Stationery, mouse, _csaConnectorProcess.State, _csaConnectorProcess.Status); return; }
        if (_csaUi is { } state) CsaConnectorScreens.Draw(_presentationServices!.Stationery, mouse, state,
            _csaConnectorProcess.IsRunning, _csaConnectorProcess.Status, _csaDeletePending, _csaText.CaretIndex, _csaConnectorProcess.LastRecordPath);
    }
    private static bool CsaUiError(Exception error) => error is InvalidDataException or IOException or UnauthorizedAccessException or
        InvalidOperationException or ArgumentException or FormatException or JsonException;
}
