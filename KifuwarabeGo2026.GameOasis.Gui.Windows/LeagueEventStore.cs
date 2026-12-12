namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

internal enum LeagueEventPhase { Waiting, Playing }

internal sealed record LeagueEventStatus(int ProcessId, DateTime ProcessStartedUtc, string Game, TimeSpan Interval, TimeSpan Jitter,
    LeagueEventPhase Phase, DateTimeOffset? NextAt, long Completed, string First, string Second);

internal static class LeagueEventStore
{
    private static string DirectoryPath => Path.Combine(LobbyDataDirectory.Root, "LocalApplications", "LeagueEvents");

    internal static string CreatePath()
    {
        Directory.CreateDirectory(DirectoryPath);
        return Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N") + ".json");
    }

    internal static LeagueEventStatus[] Active()
    {
        if (!Directory.Exists(DirectoryPath)) return [];
        var active = new List<LeagueEventStatus>();
        foreach (var file in Directory.EnumerateFiles(DirectoryPath, "*.json"))
        {
            try
            {
                var status = LocalLeague.Read<LeagueEventStatus>(file);
                if (status.ProcessId <= 0 || status.Interval <= TimeSpan.Zero || !IsLive(status)) continue;
                active.Add(status);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return active.OrderBy(item => item.ProcessStartedUtc).ThenBy(item => item.ProcessId).ToArray();
    }

    private static bool IsLive(LeagueEventStatus status)
    {
        try
        {
            using var process = Process.GetProcessById(status.ProcessId);
            return !process.HasExited && process.StartTime.ToUniversalTime() == status.ProcessStartedUtc;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
