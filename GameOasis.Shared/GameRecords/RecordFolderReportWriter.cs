namespace GameOasis.Shared.GameRecords;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

/// <summary>Writes the public folder list without making it a dependency of match execution.</summary>
internal static class RecordFolderReportWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static bool TryPublish(string reportPath, IReadOnlyList<(string Id, string Label, string Directory)> folders,
        string? dataRoot = null)
    {
        dataRoot ??= Environment.GetEnvironmentVariable("GAMEOASIS_DATA_DIRECTORY");
        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KifuwarabeGo2026");
        }

        var target = Path.GetFullPath(reportPath, Path.GetFullPath(dataRoot));
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var entries = new List<object>(folders.Count);
            foreach (var (id, label, directory) in folders)
                entries.Add(new { id, label, directory = Path.GetFullPath(directory) });

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(new { schemaVersion = 1, folders = entries }, Json));
            File.Move(temporary, target, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Could not write the record folder report at {0}: {1}", target, error.Message);
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
