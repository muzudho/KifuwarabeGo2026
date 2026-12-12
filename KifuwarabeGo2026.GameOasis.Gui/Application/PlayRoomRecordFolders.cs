namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Storage;

internal sealed class PlayRoomRecordFolders(string filePath)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly FileCatalogDocumentStore _documents = new();
    private Dictionary<string, string> _folders = new(StringComparer.Ordinal);

    public string? GetFolder(string playRoomId) => _folders.GetValueOrDefault(playRoomId);

    public void Load()
    {
        _folders.Clear();
        if (!_documents.Exists(filePath))
            return;

        var document = JsonSerializer.Deserialize<Settings>(_documents.ReadAllText(filePath), Json);
        if (document is not { SchemaVersion: 1, Folders: not null })
            throw new InvalidDataException("プレイルーム別の棋譜保存場所の設定形式を読み取れません。");

        foreach (var (id, path) in document.Folders)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                throw new InvalidDataException("プレイルーム別の棋譜保存場所の設定に無効なパスがあります。");
        }

        _folders = document.Folders;
    }

    public void SaveFolder(string playRoomId, string? folder)
    {
        var updated = new Dictionary<string, string>(_folders, StringComparer.Ordinal);
        if (folder is null)
            updated.Remove(playRoomId);
        else
            updated[playRoomId] = Path.GetFullPath(folder);

        _documents.WriteAllText(filePath, JsonSerializer.Serialize(new Settings(1, updated), Json));
        _folders = updated;
    }

    private sealed record Settings(int SchemaVersion, Dictionary<string, string> Folders);
}
