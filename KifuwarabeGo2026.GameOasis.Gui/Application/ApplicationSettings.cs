using OasisGo.TournamentRules;
namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.ConnectionTarget;
using KifuwarabeGo2026.GameOasis.Gui.Application.Local.Resting.TournamentRule;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using KifuwarabeGo2026.InstallerEngine;
using global::GameOasis.Shared.GameRecords;

public sealed class ApplicationSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public ApplicationSettings()
    {
        TournamentRules = ReleaseDefaultSettings.Current.TournamentRuleSettings.TournamentRules
            .Select(rule => rule.Clone())
            .ToList();
        CgosConnections = ReleaseDefaultSettings.Current.CgosConnectionSettings.CgosConnections
            .ToList();
    }

    public static string FilePath { get; } = KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated
        ? Path.Combine(KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "application-settings.json") : SharedGuiSettings.FilePath;
    private static readonly KifuwarabeGo2026.GameOasis.Storage.FileCatalogDocumentStore Documents = new();

    public static ApplicationSettings Current { get; private set; } = Load();

    public string LogRootDirectory { get; set; } = GetDefaultLogRootDirectory();

    public string SgfSaveDirectory { get; set; } = "";

    public string ScreenshotSaveDirectory { get; set; } = GetDefaultScreenshotSaveDirectory();

    public bool IsSgfAutoSaveEnabled { get; set; }

    public List<TournamentRules> TournamentRules { get; set; }

    public List<CgosConnectionProfile> CgosConnections { get; set; }

    public Dictionary<string, string> LastSelectedAppProviderEnginePaths { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static void Save(string logRootDirectory)
    {
        var fullPath = Path.GetFullPath(logRootDirectory.Trim());
        Directory.CreateDirectory(fullPath);
        Current.LogRootDirectory = fullPath;
        WriteCurrent();
    }

    public static void SaveTournamentRules(IEnumerable<TournamentRules> rules)
    {
        Current.TournamentRules = rules.Select(rule => rule.Clone()).ToList();
        WriteCurrent();
    }

    public static void SaveCgosConnections(IEnumerable<CgosConnectionProfile> profiles)
    {
        Current.CgosConnections = profiles.ToList();
        WriteCurrent();
    }

    public static void SaveSgfDirectory(string directory)
    {
        var fullPath = Path.GetFullPath(directory.Trim());
        Directory.CreateDirectory(fullPath);
        var previousDirectory = Current.SgfSaveDirectory;
        Current.SgfSaveDirectory = fullPath;
        try
        {
            WriteCurrent();
        }
        catch
        {
            Current.SgfSaveDirectory = previousDirectory;
            throw;
        }
        PublishSgfFolders();
    }

    internal static void PublishSgfFolders()
    {
        var directory = Current.SgfSaveDirectory;
        RecordFolderReportWriter.TryPublish("reports/oasisgo/record-folders.json",
            string.IsNullOrWhiteSpace(directory) ? [] :
            [
                ("local", "ローカル対局", directory),
                ("cgos", "CGOS", directory),
                ("review", "棋譜レビュー", directory),
            ]);
    }

    public static void SaveSgfAutoSaveEnabled(bool enabled)
    {
        Current.IsSgfAutoSaveEnabled = enabled;
        WriteCurrent();
    }

    public static void SaveScreenshotDirectory(string directory)
    {
        var fullPath = Path.GetFullPath(directory.Trim());
        Directory.CreateDirectory(fullPath);
        Current.ScreenshotSaveDirectory = fullPath;
        WriteCurrent();
    }

    public static void SaveLastSelectedAppProviderEngine(string appId, string executablePath)
    {
        if (string.IsNullOrWhiteSpace(appId)) throw new ArgumentException("App ID is required.", nameof(appId));
        Current.LastSelectedAppProviderEnginePaths[appId.Trim()] = executablePath ?? "";
        WriteCurrent();
    }

    private static ApplicationSettings Load()
    {
        try
        {
            if (Documents.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<ApplicationSettings>(Documents.ReadAllText(FilePath), JsonOptions);
                if (settings is not null && !string.IsNullOrWhiteSpace(settings.LogRootDirectory))
                {
                    settings.LogRootDirectory = Path.GetFullPath(settings.LogRootDirectory);
                    settings.SgfSaveDirectory = NormalizeOptionalDirectory(settings.SgfSaveDirectory);
                    settings.ScreenshotSaveDirectory = NormalizeScreenshotDirectory(settings.ScreenshotSaveDirectory);
                    var releaseDefaults = new ApplicationSettings();
                    settings.TournamentRules ??= releaseDefaults.TournamentRules;
                    settings.CgosConnections ??= releaseDefaults.CgosConnections;
                    settings.LastSelectedAppProviderEnginePaths ??= new(StringComparer.OrdinalIgnoreCase);
                    return settings;
                }
            }

            var legacyPath = Path.Combine(AppContext.BaseDirectory, "application-settings.json");
            if (File.Exists(legacyPath))
            {
                var legacy = JsonSerializer.Deserialize<ApplicationSettings>(File.ReadAllText(legacyPath), JsonOptions);
                if (legacy is not null && !string.IsNullOrWhiteSpace(legacy.LogRootDirectory))
                {
                    legacy.LogRootDirectory = Path.GetFullPath(legacy.LogRootDirectory);
                    legacy.SgfSaveDirectory = NormalizeOptionalDirectory(legacy.SgfSaveDirectory);
                    legacy.ScreenshotSaveDirectory = NormalizeScreenshotDirectory(legacy.ScreenshotSaveDirectory);
                    var releaseDefaults = new ApplicationSettings();
                    legacy.TournamentRules = releaseDefaults.TournamentRules;
                    legacy.CgosConnections = releaseDefaults.CgosConnections;
                    legacy.LastSelectedAppProviderEnginePaths ??= new(StringComparer.OrdinalIgnoreCase);
                    TryWrite(legacy);
                    return legacy;
                }
            }
        }
        catch (Exception)
        {
            // A damaged settings file must not prevent the application from starting.
        }

        var defaults = new ApplicationSettings();
        TryWrite(defaults);
        return defaults;
    }

    private static void WriteCurrent() => Write(Current);

    private static void Write(ApplicationSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath) ?? AppContext.BaseDirectory);
        Documents.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
    }

    private static void TryWrite(ApplicationSettings settings)
    {
        try
        {
            Write(settings);
        }
        catch (Exception)
        {
            // Read-only or temporarily unavailable user storage must not prevent startup.
        }
    }

    private static string NormalizeOptionalDirectory(string? directory) =>
        string.IsNullOrWhiteSpace(directory) ? "" : Path.GetFullPath(directory);

    private static string NormalizeScreenshotDirectory(string? directory) =>
        string.IsNullOrWhiteSpace(directory) ? GetDefaultScreenshotSaveDirectory() : Path.GetFullPath(directory);

    private static string GetDefaultScreenshotSaveDirectory() => SharedGuiSettings.DefaultScreenshotSaveDirectory;

    private static string GetDefaultLogRootDirectory()
    {
        if (KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated)
            return Path.Combine(KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Logs");
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "KifuwarabeGo2026.slnx")))
                return Path.Combine(directory.FullName, "Logs");
            directory = directory.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "Logs");
    }
}
