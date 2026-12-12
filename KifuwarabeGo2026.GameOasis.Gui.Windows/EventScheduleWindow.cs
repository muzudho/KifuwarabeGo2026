namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using global::GameOasis.Shared.LocalApplications;
using global::StationeryUI.MonoGame;
using global::StationeryUI.MonoGame.Controls.Button;
using global::StationeryUI.Windows;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

internal sealed class EventScheduleWindow : Game
{
    private const int PageSize = 5;
    private static readonly Color Muted = new(180, 195, 195);
    private static readonly Color Accent = new(147, 244, 200);

    private readonly GraphicsDeviceManager graphics;
    private readonly Button close = new(new(1500, 128, 205, 58), "CLOSE", .4f);
    private readonly Button previous = new(new(1220, 886, 205, 56), "PREV", .38f);
    private readonly Button next = new(new(1490, 886, 205, 56), "NEXT", .38f);
    private ScreenCanvas? canvas;
    private KfwStationeryDrawingTools? drawing;
    private LeagueEventRow[] rows = [];
    private MouseState oldMouse;
    private KeyboardState oldKeyboard;
    private DateTime refreshAt;
    private string? readError;
    private int page;
    private int PageCount => Math.Max(1, (rows.Length + PageSize - 1) / PageSize);

    internal EventScheduleWindow()
    {
        try { LeagueScheduleWorker.EnsureStarted(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            readError = error.Message;
        }
        graphics = new(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            SynchronizeWithVerticalRetrace = true,
        };
        Window.Title = $"Game Oasis | Event Schedule [PID {Environment.ProcessId}]";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
    }

    protected override void LoadContent()
    {
        new WindowsWindowIconService().TryApply(Window.Handle);
        var surface = new ScreenCanvas(GraphicsDevice, Content);
        canvas = surface;
        drawing = new KfwStationeryDrawingTools(surface, new WindowsTextRasterizer(),
            (center, radius, black) => surface.DrawCircle(center, radius, black ? new Color(20, 24, 28) : new Color(235, 235, 228)));
    }

    protected override void UnloadContent()
    {
        drawing?.Dispose();
        canvas?.Dispose();
        base.UnloadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        var now = DateTime.UtcNow;
        if (now >= refreshAt)
        {
            refreshAt = now.AddSeconds(1);
            try
            {
                rows = LeagueEventStore.Listed();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                rows = [];
                readError = error.Message;
            }
            page = Math.Min(page, PageCount - 1);
        }
        var mouse = Mouse.GetState();
        var keyboard = Keyboard.GetState();
        if (IsActive && drawing is not null)
        {
            if (keyboard.IsKeyDown(Keys.Escape) && oldKeyboard.IsKeyUp(Keys.Escape)) Exit();
            else if (mouse.LeftButton == ButtonState.Pressed && oldMouse.LeftButton == ButtonState.Released)
            {
                var point = drawing.ToVirtualPoint(mouse.Position);
                if (close.IsHit(point)) Exit();
                else if (page > 0 && previous.IsHit(point)) page--;
                else if (page + 1 < PageCount && next.IsHit(point)) page++;
                else StopAt(point);
            }
        }
        oldMouse = mouse;
        oldKeyboard = keyboard;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(12, 18, 23));
        if (drawing is not { } draw) return;
        var mouse = draw.ToVirtualPoint(Mouse.GetState().Position);
        draw.Begin();
        draw.DrawBackground();
        var panel = new Rectangle(138, 98, 1644, 914);
        draw.FillRectangle(panel, new Color(19, 24, 31, 245));
        draw.DrawRectangle(panel, 2, new Color(76, 107, 110));
        draw.DrawFittedText("イベントスケジュール", new(176, 122, 1050, 68), Color.White, .76f);
        close.Draw(mouse, draw);
        draw.DrawFittedText($"ローカルリーグ · 稼働中 {rows.Count(row => row.IsActive)} 件", new(180, 213, 1200, 50), Accent, .48f);

        if (rows.Length == 0)
        {
            draw.DrawDynamicText("予約中のローカルリーグはありません。",
                new(180, 302, 1400, 60), Muted, .46f);
        }
        for (var slot = 0; slot < PageSize; slot++)
        {
            var index = page * PageSize + slot;
            if (index >= rows.Length) break;
            DrawRow(draw, mouse, rows[index], RowY(slot));
        }
        if (PageCount > 1)
        {
            previous.IsEnabled = page > 0;
            next.IsEnabled = page + 1 < PageCount;
            previous.Draw(mouse, draw);
            next.Draw(mouse, draw);
            draw.DrawFittedText($"{page + 1} / {PageCount}", new(180, 886, 400, 56), Muted, .4f);
        }
        if (readError is not null) draw.DrawDynamicText(readError, new(180, 951, 1520, 40), Color.Orange, .39f);
        draw.End();
        base.Draw(gameTime);
    }

    private static int RowY(int slot) => 288 + slot * 112;

    private static Button StopButton(int y) => new(new(1560, y + 24, 120, 48), "STOP", .4f);

    private void StopAt(Point point)
    {
        for (var slot = 0; slot < PageSize; slot++)
        {
            var index = page * PageSize + slot;
            if (index >= rows.Length) break;
            if (!StopButton(RowY(slot)).IsHit(point)) continue;
            try
            {
                LeagueEventStore.Stop(rows[index].Reservation.Id);
                readError = null;
                refreshAt = DateTime.MinValue;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { readError = error.Message; }
            return;
        }
    }

    private static void DrawRow(KfwStationeryDrawingTools draw, Point mouse, LeagueEventRow row, int y)
    {
        var item = row.Reservation;
        var state = row.Status;
        draw.DrawDataRowFrame(new(180, y, 1520, 96));
        draw.DrawFittedText(item.Game, new(200, y + 8, 255, 38), Color.White, .5f);
        var variation = item.Jitter > TimeSpan.Zero ? $" · ジッター ±{item.Jitter.TotalSeconds:0} 秒" : "";
        var minute = item.RotatingHour ? LeagueHourRotation.StartMinute(item.GameKey) : 0;
        var interval = item.RotatingHour ? $"毎時 {minute:00}–{minute + 15:00}分" : $"{item.Interval.TotalMinutes:0} 分間隔{variation}";
        draw.DrawFittedText(interval, new(460, y + 9, 560, 36), Muted, .43f);
        var activity = state?.Phase switch
        {
            LeagueEventPhase.Playing => "対局中",
            LeagueEventPhase.Error => "エラー",
            LeagueEventPhase.Finished => "リーグ完了",
            _ => "待機中",
        };
        draw.DrawFittedText(activity, new(1050, y + 8, 140, 38), Accent, .47f);
        if (state?.Phase is not (LeagueEventPhase.Playing or LeagueEventPhase.Error or LeagueEventPhase.Finished))
        {
            var when = state?.NextAt ?? state?.Slot ?? (item.RotatingHour
                ? LeagueHourRotation.NextSlot(item.GameKey, DateTimeOffset.Now) : item.CreatedAt + item.Interval);
            draw.DrawFittedText($"次回 {when.ToLocalTime():MM/dd HH:mm:ss}", new(1190, y + 9, 355, 36), Color.White, .41f);
        }
        var fixture = state?.Phase == LeagueEventPhase.Finished ? null :
            LocalLeague.RoundRobin(item.Players, item.Reverse).ElementAtOrDefault(state?.ActiveIndex ?? 0);
        var detail = state?.Error ?? (fixture is null ? "" : $"{fixture.First.Name} — {fixture.Second.Name}");
        draw.DrawDynamicText(detail, new(200, y + 51, 815, 34), Color.White, .38f);
        draw.DrawFittedText($"完了 {state?.Completed ?? 0} 局", new(1050, y + 51, 475, 34), Muted, .38f);
        StopButton(y).Draw(mouse, draw);
    }
}
