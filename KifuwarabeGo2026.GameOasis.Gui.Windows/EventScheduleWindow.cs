namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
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
    private LeagueEventStatus[] rows = [];
    private MouseState oldMouse;
    private KeyboardState oldKeyboard;
    private DateTime refreshAt;
    private string? readError;
    private int page;
    private int PageCount => Math.Max(1, (rows.Length + PageSize - 1) / PageSize);

    internal EventScheduleWindow()
    {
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
                rows = LeagueEventStore.Active();
                readError = null;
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
        draw.DrawFittedText($"ローカルリーグ · 稼働中 {rows.Length} 件", new(180, 213, 1200, 50), Accent, .48f);

        if (rows.Length == 0)
        {
            draw.DrawDynamicText(readError ?? "予約中のローカルリーグはありません。",
                new(180, 302, 1400, 60), Muted, .46f);
        }
        for (var slot = 0; slot < PageSize; slot++)
        {
            var index = page * PageSize + slot;
            if (index >= rows.Length) break;
            DrawRow(draw, rows[index], 288 + slot * 112);
        }
        if (PageCount > 1)
        {
            previous.IsEnabled = page > 0;
            next.IsEnabled = page + 1 < PageCount;
            previous.Draw(mouse, draw);
            next.Draw(mouse, draw);
            draw.DrawFittedText($"{page + 1} / {PageCount}", new(180, 886, 400, 56), Muted, .4f);
        }
        draw.End();
        base.Draw(gameTime);
    }

    private static void DrawRow(KfwStationeryDrawingTools draw, LeagueEventStatus item, int y)
    {
        draw.DrawDataRowFrame(new(180, y, 1520, 96));
        draw.DrawFittedText(item.Game, new(200, y + 8, 255, 38), Color.White, .5f);
        var variation = item.Jitter > TimeSpan.Zero ? $" · ジッター ±{item.Jitter.TotalSeconds:0} 秒" : "";
        draw.DrawFittedText($"{item.Interval.TotalMinutes:0} 分間隔{variation}", new(460, y + 9, 640, 36), Muted, .43f);
        var activity = item.Phase == LeagueEventPhase.Playing ? "対局中" : "待機中";
        draw.DrawFittedText(activity, new(1140, y + 8, 155, 38), Accent, .47f);
        var due = item.NextAt is { } when ? $"次回 {when.ToLocalTime():MM/dd HH:mm:ss}" : "";
        draw.DrawFittedText(due, new(1305, y + 9, 370, 36), Color.White, .41f);
        draw.DrawDynamicText($"{item.First} — {item.Second}", new(200, y + 51, 885, 34), Color.White, .38f);
        draw.DrawFittedText($"完了 {item.Completed} 局 · PID {item.ProcessId}", new(1140, y + 51, 535, 34), Muted, .38f);
    }
}
