namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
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
        new(Path.Combine(LobbyDataDirectory.Root, "play-room-record-folders.local.json"));
    private IReadOnlyList<PlayRoomRecordFolderRow> _recordFolderRows = [];
    private int _recordFoldersPage;
    private bool _canEditRecordFolders;

    private void OpenRecordFolders()
    {
        _applicationSettingsPage = ApplicationSettingsPage.RecordFolders;
        _applicationSettingsMessage = "";
        _recordFoldersPage = 0;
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
        var rows = new List<PlayRoomRecordFolderRow>
        {
            new("builtin.oasis-go.local-match", "Oasis Go ／ ローカル対局（SGF 保存対応版）", commonSgf),
            new("builtin.oasis-go.cgos", "Oasis Go ／ CGOS", commonSgf),
            new("builtin.oasis-go.review", "Oasis Go ／ 棋譜レビュー（新規保存時）", commonSgf),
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
                        AddReportedFolders(rows, "local-app", app.Id, app.Title, source, app.ManifestPath);
                        continue;
                    }

                    if (manifest.GameRecordDirectory is not { } reported)
                        continue;

                    var folder = string.IsNullOrWhiteSpace(reported)
                        ? ""
                        : Path.GetFullPath(reported, Path.GetDirectoryName(Path.GetFullPath(app.ManifestPath))!);
                    rows.Add(new("local-app:" + app.Id, app.Title, folder));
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
                if (manifest.Id == connector.Id && manifest.Protocol == connector.Protocol &&
                    manifest.Transport == connector.Transport && manifest.GameRecordFolders is { } source)
                {
                    AddReportedFolders(rows, "connector", connector.Id, manifest.DisplayName, source, manifest.ManifestPath);
                }
            }
            catch (Exception error) when (IsRecordFolderSettingsError(error))
            {
                GuiOperationLog.App("Could not read connector record folders", connector.Id);
            }
        }

        return rows;
    }

    private static void AddReportedFolders(List<PlayRoomRecordFolderRow> rows,
        string kind, string registrationId, string name, GameRecordFolderSource source, string manifestPath)
    {
        foreach (var folder in source.Read(manifestPath, LobbyDataDirectory.Root))
        {
            var id = kind == "local-app" && folder.Id == "default"
                ? "local-app:" + registrationId // Keep any existing lobby preference for this app's main folder.
                : $"{kind}-record-folder:{Uri.EscapeDataString(registrationId)}:{folder.Id}";
            rows.Add(new(id, $"{name} ／ {folder.Label}", folder.Directory));
        }
    }

    private void HandleRecordFoldersClick(Point point)
    {
        if (_recordFoldersScreen.Back.IsHit(point))
        {
            _applicationSettingsPage = ApplicationSettingsPage.OtherFolders;
            _applicationSettingsMessage = "";
            return;
        }

        if (_recordFoldersScreen.CommonSgf.IsHit(point))
        {
            ChangeCommonSgfFolder();
            return;
        }

        if (TryOpenRecordFolder(point, PlayRoomRecordFoldersScreen.CommonFolderBounds,
                ApplicationSettings.Current.SgfSaveDirectory))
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
            var current = _recordFolders.GetFolder(row.Id);
            if (TryOpenRecordFolder(point, PlayRoomRecordFoldersScreen.ReportedFolderBounds(i), row.ReportedFolder) ||
                TryOpenRecordFolder(point, PlayRoomRecordFoldersScreen.ConfiguredFolderBounds(i), current))
                return;

            if (!_canEditRecordFolders)
                continue;

            if (_recordFoldersScreen.Browse[i].IsHit(point))
            {
                var selected = SelectRecordFolder(current, row.Name + " の Game Oasis 保存候補を選択");
                if (selected is not null)
                    SavePlayRoomRecordFolder(row.Id, selected);
                return;
            }

            if (current is not null && _recordFoldersScreen.Clear[i].IsHit(point))
            {
                SavePlayRoomRecordFolder(row.Id, null);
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
        var selected = SelectRecordFolder(ApplicationSettings.Current.SgfSaveDirectory, "共通 SGF フォルダーを選択");
        if (selected is null)
            return;

        try
        {
            ApplicationSettings.SaveSgfDirectory(selected);
            RefreshSgfAutoSaveState();
            _recordFolderRows = LoadRecordFolderRows();
            _applicationSettingsMessage = "共通 SGF フォルダーを変更しました。";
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
