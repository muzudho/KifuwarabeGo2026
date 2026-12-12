namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.ApplicationSettings;
using KifuwarabeGo2026.GameOasis.Storage;
using Microsoft.Xna.Framework;
using StationeryUI.Platform;
using global::GameOasis.Shared.LocalApplications;
using global::GameOasis.Shared.GameRecords;

public partial class Game1
{
    private readonly PlayRoomRecordFoldersScreen _recordFoldersScreen = new();
    private readonly PlayRoomRecordFolders _recordFolders =
        new(Path.Combine(LobbyDataDirectory.Root, GameRecordStorage.SettingsFileName));
    private IReadOnlyList<PlayRoomRecordFolderRow> _recordFolderRows = [];
    private int _recordFoldersPage;
    private bool _canEditRecordFolders;

    private void OpenRecordFolders()
    {
        _applicationSettingsPage = ApplicationSettingsPage.RecordFolders;
        _applicationSettingsMessage = "";
        _recordFoldersPage = 0;
        _recordFoldersScreen.Reset();
        _recordFolderRows = LoadRecordFolderRows();
        try
        {
            _recordFolders.Load();
            _canEditRecordFolders = true;
        }
        catch (Exception error) when (IsRecordFolderSettingsError(error))
        {
            _canEditRecordFolders = false;
            _applicationSettingsMessage = "設定を読み込めませんでした。 " + error.Message;
            ApplicationErrorLog.Write("RECORD FOLDERS", "Could not load the per-play-room record folders.", error);
        }
    }

    private IReadOnlyList<PlayRoomRecordFolderRow> LoadRecordFolderRows()
    {
        var commonSgf = ApplicationSettings.Current.SgfSaveDirectory;
        IReadOnlyList<GameRecordFolder> common = string.IsNullOrWhiteSpace(commonSgf)
            ? [] : [new("default", "プレイルーム設定", commonSgf)];
        var rows = new List<PlayRoomRecordFolderRow>
        {
            new("builtin.oasis-go.local-match", "Oasis Go ／ ローカル対局（SGF 保存対応版）", common, "Go"),
            new("builtin.oasis-go.cgos", "Oasis Go ／ CGOS", common, "Go"),
            new("builtin.oasis-go.review", "Oasis Go ／ 棋譜レビュー（新規保存時）", common, "Go"),
        };

        try
        {
            foreach (var app in LocalApplications.Load())
            {
                try
                {
                    var manifest = LocalApplicationManifest.Read(app.ManifestPath);
                    if (manifest.Id != app.Id)
                        continue;

                    if (manifest.GameRecordFolders is { } source)
                    {
                        AddReportedFolders(rows, "local-app", app.Id, app.Title, source, app.ManifestPath, manifest.GameRecordFolderKey);
                        continue;
                    }

                    if (manifest.GameRecordDirectory is not { } reported)
                    {
                        rows.Add(new("local-app:" + app.Id, app.Title, [], manifest.GameRecordFolderKey));
                        continue;
                    }

                    var folder = string.IsNullOrWhiteSpace(reported)
                        ? ""
                        : Path.GetFullPath(reported, Path.GetDirectoryName(Path.GetFullPath(app.ManifestPath))!);
                    rows.Add(new("local-app:" + app.Id, app.Title,
                        folder.Length == 0 ? [] : [new("default", "プレイルーム設定", folder)], manifest.GameRecordFolderKey));
                }
                catch (Exception error) when (IsRecordFolderSettingsError(error))
                {
                    GuiOperationLog.App("Could not read local application record folder", app.Id);
                }
            }
        }
        catch (Exception error) when (IsRecordFolderSettingsError(error))
        {
            ApplicationErrorLog.Write("RECORD FOLDERS", "Could not list registered local applications.", error);
        }

        foreach (var connector in _lobbyGuiController.Connectors?.Registrations ?? [])
        {
            if (string.IsNullOrEmpty(connector.ManifestPath))
                continue;

            try
            {
                var manifest = ConnectorManifestFile.LoadForExecutable(connector.ExecutablePath);
                if (manifest.Id != connector.Id || manifest.Protocol != connector.Protocol || manifest.Transport != connector.Transport)
                    continue;
                if (manifest.GameRecordFolders is { } source)
                    AddReportedFolders(rows, "connector", connector.Id, manifest.DisplayName, source, manifest.ManifestPath, manifest.GameRecordFolderKey);
                else
                    rows.Add(new("connector-record-folder:" + connector.Id + ":default", manifest.DisplayName, [], manifest.GameRecordFolderKey));
            }
            catch (Exception error) when (IsRecordFolderSettingsError(error))
            {
                GuiOperationLog.App("Could not read connector record folders", connector.Id);
            }
        }

        return rows.Select(row => row.GameFolder is null ? row :
            row with { LastUsedFolder = GameRecordStorage.LastUsedDirectory(row.Id) }).ToArray();
    }

    private static void AddReportedFolders(List<PlayRoomRecordFolderRow> rows,
        string kind, string registrationId, string name, GameRecordFolderSource source, string manifestPath, string? gameFolder)
    {
        var roomId = kind == "local-app" ? "local-app:" + registrationId :
            $"connector-record-folder:{Uri.EscapeDataString(registrationId)}:default";
        IReadOnlyList<GameRecordFolder> folders;
        try { folders = source.Read(manifestPath, LobbyDataDirectory.Root); }
        catch (Exception error) when (IsRecordFolderSettingsError(error))
        {
            GuiOperationLog.App("Could not read reported record folders", registrationId);
            folders = [];
        }
        rows.Add(new(roomId, name, folders, gameFolder));
    }

    private GameRecordStorage? ResolveRecordFolder(PlayRoomRecordFolderRow row) =>
        row.GameFolder is { } key && key.Length > 0 && key.All(char.IsAsciiLetterOrDigit)
            ? _recordFolders.Resolve(row.Id, key) : null;

    private void HandleRecordFoldersClick(Point point)
    {
        if (_recordFoldersScreen.HandleFolderMenuClick(point, _recordFolderRows, _recordFoldersPage))
            return;

        if (_recordFoldersScreen.Help.IsHit(point))
        {
            _recordFoldersScreen.IsHelpOpen = !_recordFoldersScreen.IsHelpOpen;
            return;
        }
        if (_recordFoldersScreen.IsHelpOpen)
        {
            _recordFoldersScreen.IsHelpOpen = false;
            return;
        }

        if (_recordFoldersScreen.Back.IsHit(point))
        {
            _applicationSettingsPage = ApplicationSettingsPage.Services;
            _applicationSettingsMessage = "";
            return;
        }

        if (_canEditRecordFolders && _recordFoldersScreen.CommonSgf.IsHit(point))
        {
            ChangeCommonSgfFolder();
            return;
        }

        if (TryOpenRecordFolder(point, PlayRoomRecordFoldersScreen.CommonFolderBounds,
                _recordFolders.PrimaryRoot))
            return;

        var pageSize = PlayRoomRecordFoldersScreen.PageSize;
        if (_recordFoldersPage > 0 && _recordFoldersScreen.Previous.IsHit(point))
        {
            _recordFoldersPage--;
            return;
        }

        if ((_recordFoldersPage + 1) * pageSize < _recordFolderRows.Count && _recordFoldersScreen.Next.IsHit(point))
        {
            _recordFoldersPage++;
            return;
        }

        var start = _recordFoldersPage * pageSize;
        for (var i = 0; i < pageSize && start + i < _recordFolderRows.Count; i++)
        {
            var row = _recordFolderRows[start + i];
            var storage = ResolveRecordFolder(row);
            var playRoomFolder = PlayRoomRecordFoldersScreen.ReportedFolderBounds(i);
            if (row.Folders.Count > 1 && playRoomFolder.Contains(point))
            {
                _recordFoldersScreen.OpenFolderMenu(row, i);
                return;
            }
            var linkBounds = row.Folders.Count > 1 ? _recordFoldersScreen.OpenFolder[i].Bounds : playRoomFolder;
            if (TryOpenRecordFolder(point, linkBounds, _recordFoldersScreen.SelectedFolder(row)?.Directory) ||
                TryOpenRecordFolder(point, _recordFoldersScreen.OpenLastUsed[i].Bounds, row.LastUsedFolder) ||
                TryOpenRecordFolder(point, PlayRoomRecordFoldersScreen.ConfiguredFolderBounds(i), storage?.PrimaryDirectory))
                return;

            if (!_canEditRecordFolders || storage is null)
                continue;

            if (_recordFoldersScreen.Browse[i].IsHit(point))
            {
                var selected = SelectRecordFolder(storage.PrimaryDirectory, row.Name + " の Game Oasis 保存場所を選択");
                if (selected is not null)
                    SavePlayRoomRecordFolder(row.Id, selected);
                return;
            }

            if (_recordFolders.GetFolder(row.Id) is not null && _recordFoldersScreen.Clear[i].IsHit(point))
            {
                SavePlayRoomRecordFolder(row.Id, null);
                return;
            }

            if (_recordFoldersScreen.Mode[i].IsHit(point))
            {
                try
                {
                    var next = storage.Mode switch
                    {
                        GameRecordStorageMode.PlayRoom when storage.PrimaryDirectory is not null => GameRecordStorageMode.GameOasis,
                        GameRecordStorageMode.GameOasis => GameRecordStorageMode.GameOasisWithFallback,
                        _ => GameRecordStorageMode.PlayRoom,
                    };
                    _recordFolders.SaveMode(row.Id, next);
                    RefreshSgfAutoSaveState();
                    _applicationSettingsMessage = storage.PrimaryDirectory is null ? "先にフォルダーを設定してください。" : "保存方法を変更しました。";
                }
                catch (Exception error) when (IsRecordFolderSettingsError(error))
                {
                    _applicationSettingsMessage = "保存できませんでした。 " + error.Message;
                }
                return;
            }
        }
    }

    private bool TryOpenRecordFolder(Point point, Rectangle bounds, string? folder)
    {
        if (!bounds.Contains(point) || string.IsNullOrWhiteSpace(folder))
            return false;

        try
        {
            if (Directory.Exists(folder))
            {
                _desktopInstaller.OpenDirectory(folder);
                _applicationSettingsMessage = "";
            }
            else
            {
                _applicationSettingsMessage = "フォルダーを確認できません。 " + folder;
            }
        }
        catch (Exception error) when (IsRecordFolderSettingsError(error) || error is Win32Exception or InvalidOperationException)
        {
            _applicationSettingsMessage = "フォルダーを開けませんでした。 " + error.Message;
            ApplicationErrorLog.Write("RECORD FOLDERS", "Could not open the record folder.", error);
        }

        return true;
    }

    private void ChangeCommonSgfFolder()
    {
        if (!_canEditRecordFolders) return;
        var selected = SelectRecordFolder(_recordFolders.PrimaryRoot, "ゲームオアシスの棋譜フォルダーを選択");
        if (selected is null)
            return;

        try
        {
            _recordFolders.SavePrimaryRoot(selected);
            RefreshSgfAutoSaveState();
            _recordFolderRows = LoadRecordFolderRows();
            _recordFoldersScreen.Reset();
            _applicationSettingsMessage = "ゲームオアシスの棋譜フォルダーを変更しました。";
        }
        catch (Exception error) when (IsRecordFolderSettingsError(error))
        {
            _applicationSettingsMessage = "保存できませんでした。 " + error.Message;
            ApplicationErrorLog.Write("SGF SETTINGS", "Could not save the shared SGF folder.", error);
        }
    }

    private string? SelectRecordFolder(string? current, string title) =>
        _fileDialogService.SelectFolder(new FolderDialogOptions
        {
            InitialDirectory = Directory.Exists(current)
                ? current
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Title = title,
        });

    private void SavePlayRoomRecordFolder(string id, string? selected)
    {
        try
        {
            _recordFolders.SaveFolder(id, selected);
            RefreshSgfAutoSaveState();
            _applicationSettingsMessage = selected is null ? "保存候補を解除しました。" : "保存候補を登録しました。";
        }
        catch (Exception error) when (IsRecordFolderSettingsError(error))
        {
            _applicationSettingsMessage = "保存できませんでした。 " + error.Message;
            ApplicationErrorLog.Write("RECORD FOLDERS", "Could not save the per-play-room record folder.", error);
        }
    }

    private static bool IsRecordFolderSettingsError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or FormatException or JsonException or NotSupportedException;
}
