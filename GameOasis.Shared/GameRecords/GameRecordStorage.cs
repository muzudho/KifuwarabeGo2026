namespace GameOasis.Shared.GameRecords;

using System.Text.Json;

public enum GameRecordStorageMode
{
    PlayRoom,
    GameOasis,
    GameOasisWithFallback,
}

public sealed record GameRecordStorageSettings(
    int SchemaVersion,
    Dictionary<string, string> Folders,
    string? PrimaryRoot = null,
    Dictionary<string, GameRecordStorageMode>? Modes = null);

public sealed record GameRecordStorage(string? PrimaryDirectory, GameRecordStorageMode Mode)
{
    public const string SettingsFileName = "record-storage.local.json";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string? LastUsedDirectory(string roomId)
    {
        try
        {
            var path = Path.Combine(DataRoot, ReportPath(roomId));
            if (!File.Exists(path) || new FileInfo(path).Length > 16384)
                return null;
            var report = JsonSerializer.Deserialize<UsageReport>(File.ReadAllText(path), Json);
            return report is { SchemaVersion: 1, Directory: { } directory } && Path.IsPathFullyQualified(directory)
                ? directory : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    public static void ReportUsedDirectory(string roomId, string directory)
    {
        string? temporary = null;
        try
        {
            var path = Path.Combine(DataRoot, ReportPath(roomId));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new UsageReport(1, Path.GetFullPath(directory)), Json));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Reporting must not affect a match or a successful save.
        }
        finally
        {
            if (temporary is not null)
            {
                try { File.Delete(temporary); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static string ReportPath(string roomId) =>
        Path.Combine("reports", "record-storage", Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(roomId))) + ".json");

    private sealed record UsageReport(int SchemaVersion, string Directory);

    public static GameRecordStorage Read(string roomId, string gameFolder)
    {
        try
        {
            var path = Path.Combine(DataRoot, SettingsFileName);
            if (!File.Exists(path))
                return new(null, GameRecordStorageMode.PlayRoom);

            var settings = JsonSerializer.Deserialize<GameRecordStorageSettings>(File.ReadAllText(path), Json);
            if (settings is not { SchemaVersion: 2, Folders: not null })
                return new(null, GameRecordStorageMode.PlayRoom);

            return Resolve(settings, roomId, gameFolder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return new(null, GameRecordStorageMode.PlayRoom);
        }
    }

    public static GameRecordStorage Resolve(GameRecordStorageSettings settings, string roomId, string gameFolder)
    {
        if (string.IsNullOrWhiteSpace(gameFolder) || !gameFolder.All(char.IsAsciiLetterOrDigit))
            return new(null, GameRecordStorageMode.PlayRoom);

        var folder = settings.Folders.GetValueOrDefault(roomId);
        if (folder is null && !string.IsNullOrWhiteSpace(settings.PrimaryRoot))
            folder = Path.Combine(settings.PrimaryRoot, gameFolder);

        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))
            folder = null;

        var mode = settings.Modes?.GetValueOrDefault(roomId,
            folder is null ? GameRecordStorageMode.PlayRoom : GameRecordStorageMode.GameOasisWithFallback)
            ?? (folder is null ? GameRecordStorageMode.PlayRoom : GameRecordStorageMode.GameOasisWithFallback);
        return new(folder, Enum.IsDefined(mode) ? mode : GameRecordStorageMode.PlayRoom);
    }

    public IEnumerable<string> Candidates(params string[] playRoomDirectories)
    {
        if (Mode != GameRecordStorageMode.PlayRoom && PrimaryDirectory is { } primary)
            yield return primary;

        if (Mode == GameRecordStorageMode.GameOasis)
            yield break;

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var path in playRoomDirectories)
            if (!string.IsNullOrWhiteSpace(path) &&
                (Mode == GameRecordStorageMode.PlayRoom || !string.Equals(path, PrimaryDirectory, comparison)))
                yield return path;
    }

    // Prefer the lobby folder at the start of an archive or session, leaving the fallback to its owner.
    public bool TryUsePrimary(out string directory)
    {
        directory = PrimaryDirectory ?? "";
        if (Mode == GameRecordStorageMode.PlayRoom)
            return false;

        try
        {
            if (directory.Length == 0)
                throw new IOException("Game Oasis の棋譜フォルダーが未設定です。");

            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, ".game-oasis-" + Guid.NewGuid().ToString("N") + ".tmp");
            using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            stream.WriteByte(0);
            stream.Flush();
            return true;
        }
        catch (Exception error) when (Mode == GameRecordStorageMode.GameOasisWithFallback &&
            error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    public static string DataRoot =>
        Environment.GetEnvironmentVariable("GAMEOASIS_DATA_DIRECTORY") is { Length: > 0 } root
            ? Path.GetFullPath(root)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KifuwarabeGo2026");
}
