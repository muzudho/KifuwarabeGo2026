namespace KifuwarabeGo2026.GameOasis.Gui;

using System;

internal static class LeagueHourRotation
{
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    internal static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    internal static int StartMinute(string game) => game switch
    {
        "Go" => 0,
        "Shogi" => 15,
        "Renju" => 30,
        "Chess" => 45,
        _ => throw new ArgumentException("Unknown league game.", nameof(game)),
    };

    internal static DateTimeOffset NextSlot(string game, DateTimeOffset now)
    {
        var slot = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, StartMinute(game), 0, now.Offset);
        return slot < now ? slot + Interval : slot;
    }
}
