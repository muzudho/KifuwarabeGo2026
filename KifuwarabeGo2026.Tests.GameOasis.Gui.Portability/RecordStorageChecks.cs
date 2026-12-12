namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.GameRecords;

internal static class RecordStorageChecks
{
    public static void Run()
    {
        const string room = "connector-record-folder:renju:default";
        const string envKey = "GAMEOASIS_DATA_DIRECTORY";
        var previous = Environment.GetEnvironmentVariable(envKey);
        var temporary = Directory.CreateTempSubdirectory("oasis-record-service-");
        var root = Path.Combine(temporary.FullName, "Kifu");
        var primary = Path.Combine(root, "Renju");
        var fallback = Path.Combine(temporary.FullName, "PlayRoom");
        var settingsFile = Path.Combine(temporary.FullName, GameRecordStorage.SettingsFileName);
        void Write(GameRecordStorageSettings settings) =>
            File.WriteAllText(settingsFile, JsonSerializer.Serialize(settings, GameRecordStorage.Json));
        void Require(bool value, string message)
        {
            if (!value) throw new Exception(message);
        }

        try
        {
            Environment.SetEnvironmentVariable(envKey, temporary.FullName);
            Require(GameRecordStorage.Read(room, "Renju").Candidates(fallback).SequenceEqual([fallback]),
                "Missing settings must preserve the play room's own directory.");
            var settings = new GameRecordStorageSettings(2, new(), root);
            Write(settings);
            var usable = GameRecordStorage.Read(room, "Renju");
            Require(usable.Candidates(fallback).SequenceEqual([primary, fallback]), "NAS goes before the play room.");
            Require(usable.TryUsePrimary(out var selected) && selected == primary && !Directory.EnumerateFiles(primary).Any(),
                "Probe the game directory without leaving a file.");
            GameRecordStorage.ReportUsedDirectory(room, selected);
            Require(GameRecordStorage.LastUsedDirectory(room) == primary, "Show the directory reported by a writer.");
            Write(settings with { Folders = new() { [room] = settingsFile } });
            Require(!GameRecordStorage.Read(room, "Renju").TryUsePrimary(out _), "Unavailable primary falls back to the play room.");
            Write(settings with
            {
                Folders = new() { [room] = settingsFile },
                Modes = new() { [room] = GameRecordStorageMode.GameOasis },
            });
            var strict = GameRecordStorage.Read(room, "Renju");
            Require(strict.Candidates(fallback).SequenceEqual([settingsFile]), "Strict mode must exclude the play-room folder.");
            try
            {
                strict.TryUsePrimary(out _);
                throw new InvalidOperationException("Strict mode accepted an unwritable directory.");
            }
            catch (IOException) { }
            Write(settings with { Modes = new() { [room] = GameRecordStorageMode.PlayRoom } });
            Require(GameRecordStorage.Read(room, "Renju").Candidates(fallback).SequenceEqual([fallback]),
                "The play room can opt out of the shared destination.");
            Console.WriteLine("PASS record storage: per-game routing, override, fallback, strict mode, opt-out and report.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(envKey, previous);
            temporary.Delete(recursive: true);
        }
    }
}
