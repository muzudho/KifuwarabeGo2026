namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

internal enum LeagueEventPhase { Queued, Waiting, Playing, Error, Finished }

internal sealed record LeagueReservation(int SchemaVersion, Guid Id, string Executable, string GameKey, string Game,
    LeaguePlayer[] Players, bool Reverse, TimeSpan Interval, TimeSpan Jitter, DateTimeOffset CreatedAt, bool RotatingHour = false)
{
    internal const int Version = 1;
    internal const int RotatingVersion = 2;
}

internal sealed record LeagueCompletedGame(int Number, LeagueGameResult Result);

internal sealed record LeagueEventStatus(DateTimeOffset Slot, DateTimeOffset? NextAt, LeagueEventPhase Phase,
    long Completed, int ActiveIndex, string? Archive, LeagueCompletedGame[] Results, string? Error = null);

internal sealed record LeagueEventRow(LeagueReservation Reservation, LeagueEventStatus? Status)
{
    internal bool IsActive => Status?.Phase is not (LeagueEventPhase.Error or LeagueEventPhase.Finished);
}

internal static class LeagueEventStore
{
    internal static string DirectoryPath => Path.Combine(LobbyDataDirectory.Root, "LocalApplications", "LeagueEvents");
    internal static string LeasePath => Path.Combine(DirectoryPath, "scheduler.lock");
    private static string ReservationPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".reservation.json");
    private static string StatusPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".status.json");
    private static string StopPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + ".stop");
    internal static string MatchPath(Guid id) => Path.Combine(DirectoryPath, id.ToString("N") + "-" + Guid.NewGuid().ToString("N") + ".match.json");

    internal static void Save(LeagueReservation reservation)
    {
        Validate(reservation, reservation.Id);
        Directory.CreateDirectory(DirectoryPath);
        LocalLeague.Write(ReservationPath(reservation.Id), reservation);
    }

    internal static LeagueReservation Read(Guid id)
    {
        var reservation = LocalLeague.Read<LeagueReservation>(ReservationPath(id));
        Validate(reservation, id);
        return reservation;
    }

    internal static LeagueEventStatus? Status(Guid id) =>
        File.Exists(StatusPath(id)) ? ReadStatus(id) : null;

    private static LeagueEventStatus ReadStatus(Guid id)
    {
        using var stream = new FileStream(StatusPath(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return JsonSerializer.Deserialize<LeagueEventStatus>(stream, LocalApplicationRequest.Json)
            ?? throw new InvalidDataException("空のリーグ状態です。");
    }

    internal static void Update(Guid id, LeagueEventStatus status) => LocalLeague.Write(StatusPath(id), status);
    internal static bool IsStopped(Guid id) => File.Exists(StopPath(id));
    internal static bool IsRequested(Guid id) => File.Exists(ReservationPath(id)) && !IsStopped(id);
    internal static void Stop(Guid id)
    {
        using var marker = new FileStream(StopPath(id), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }

    internal static LeagueEventRow[] Listed()
    {
        if (!Directory.Exists(DirectoryPath)) return [];
        var rows = new List<LeagueEventRow>();
        foreach (var file in Directory.EnumerateFiles(DirectoryPath, "*.reservation.json"))
        {
            var name = Path.GetFileName(file);
            if (!Guid.TryParseExact(name[..^".reservation.json".Length], "N", out var id) || IsStopped(id)) continue;
            try { rows.Add(new(Read(id), Status(id))); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
        }
        return rows.OrderBy(row => row.Reservation.CreatedAt).ToArray();
    }

    private static void Validate(LeagueReservation reservation, Guid id)
    {
        if (id == Guid.Empty || reservation.Id != id ||
            reservation.SchemaVersion != (reservation.RotatingHour ? LeagueReservation.RotatingVersion : LeagueReservation.Version) ||
            reservation.GameKey is not ("Go" or "Shogi" or "Renju" or "Chess") ||
            string.IsNullOrWhiteSpace(reservation.Game) || !Path.IsPathFullyQualified(reservation.Executable) ||
            reservation.Players is not { Length: >= 2 } ||
            reservation.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.EntryId) || player.Options is null) ||
            reservation.Players.Select(player => player.EntryId).Distinct(StringComparer.Ordinal).Count() != reservation.Players.Length ||
            reservation.Interval <= TimeSpan.Zero || reservation.Interval > TimeSpan.FromHours(24) ||
            reservation.Jitter < TimeSpan.Zero || reservation.Jitter >= reservation.Interval / 2 ||
            reservation.RotatingHour && (reservation.Interval != TimeSpan.FromHours(1) || reservation.Jitter != TimeSpan.Zero))
            throw new InvalidDataException("ローカルリーグの予約ファイルが不正です。");
    }
}
