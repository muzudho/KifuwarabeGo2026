namespace GameOasis.Shared.GameRecords;

using System.Text.Json;

/// <summary>Opt-in pointer from a registered manifest to a JSON document containing record folders.</summary>
public sealed record GameRecordFolderSource(string File, string RelativeTo = "manifest")
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const int MaxDocumentBytes = 64 * 1024;

    public IReadOnlyList<GameRecordFolder> Read(string manifestPath, string lobbyDataDirectory)
    {
        var directory = RelativeTo switch
        {
            "manifest" => Path.GetDirectoryName(Path.GetFullPath(manifestPath))!,
            "lobbyData" => Path.GetFullPath(lobbyDataDirectory),
            _ => throw new InvalidDataException("Unsupported record-folder document base directory."),
        };

        if (string.IsNullOrWhiteSpace(File) || Path.IsPathRooted(File) ||
            !string.Equals(Path.GetExtension(File), ".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The record-folder document must be a relative JSON path.");

        var path = Path.GetFullPath(File, directory);
        var relativePath = Path.GetRelativePath(directory, path);
        if (relativePath == ".." || relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relativePath))
            throw new InvalidDataException("The record-folder document must stay inside its base directory.");

        using var stream = System.IO.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length > MaxDocumentBytes)
            throw new InvalidDataException("The record-folder document is too large.");

        var document = JsonSerializer.Deserialize<GameRecordFolderDocument>(stream, Json);
        if (document is not { SchemaVersion: 1, Folders: not null })
            throw new InvalidDataException("Unsupported record-folder document.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var folders = new List<GameRecordFolder>(document.Folders.Length);
        foreach (var folder in document.Folders)
        {
            if (folder is null || !IsValidId(folder.Id) || !ids.Add(folder.Id) ||
                string.IsNullOrWhiteSpace(folder.Label) || folder.Label.Length > 120 ||
                folder.Label.Any(char.IsControl) || string.IsNullOrWhiteSpace(folder.Directory) ||
                folder.Directory.Any(char.IsControl) ||
                (Path.IsPathRooted(folder.Directory) && !Path.IsPathFullyQualified(folder.Directory)))
                throw new InvalidDataException("Invalid or duplicate record-folder entry.");

            folders.Add(folder with { Directory = Path.GetFullPath(folder.Directory, Path.GetDirectoryName(path)!) });
        }

        return folders;
    }

    private static bool IsValidId(string? value) =>
        value is { Length: > 0 and <= 80 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}

public sealed record GameRecordFolder(string Id, string Label, string Directory);

public sealed record GameRecordFolderDocument(int SchemaVersion, GameRecordFolder[] Folders);
