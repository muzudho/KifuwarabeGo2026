namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.ApplicationSettings;

using System;
using System.Collections.Generic;
using global::GameOasis.Shared.GameRecords;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;

internal sealed record PlayRoomRecordFolderRow(string Id, string Name, string? ReportedFolder, string? GameFolder = null)
{
    public string? LastUsedFolder { get; init; }
    public bool LinkOnly { get; init; }
}

internal sealed class PlayRoomRecordFoldersScreen
{
    internal const int PageSize = 3;

    internal readonly Button Back = new(new Rectangle(1390, 138, 140, 52), "BACK", 0.32f);
    internal readonly Button CommonSgf = new(new Rectangle(1270, 244, 240, 42), "共通設定を変更", 0.29f);
    internal readonly Button Previous = new(new Rectangle(1110, 850, 180, 44), "前へ", 0.30f);
    internal readonly Button Next = new(new Rectangle(1310, 850, 200, 44), "次へ", 0.30f);
    internal readonly Button[] Browse = new Button[PageSize];
    internal readonly Button[] Clear = new Button[PageSize];
    internal readonly Button[] Mode = new Button[PageSize];

    internal PlayRoomRecordFoldersScreen()
    {
        for (var i = 0; i < PageSize; i++)
        {
            var y = RowTop(i) + 75;
            Browse[i] = new Button(new Rectangle(1100, y, 188, 34), "フォルダーを設定", 0.26f);
            Clear[i] = new Button(new Rectangle(1296, y, 84, 34), "解除", 0.25f);
            Mode[i] = new Button(new Rectangle(1388, y, 122, 34), "保存方法", 0.26f);
        }
    }

    private static int RowTop(int index) => 342 + index * 162;

    internal static Rectangle CommonFolderBounds => new(440, 252, 802, 28);
    internal static Rectangle ReportedFolderBounds(int index) => new(635, RowTop(index) + 47, 854, 26);
    internal static Rectangle ConfiguredFolderBounds(int index) => new(635, RowTop(index) + 79, 454, 26);

    internal void Draw(KfwStationeryDrawingTools drawing, Point mousePosition,
        IReadOnlyList<PlayRoomRecordFolderRow> rows, int page, string commonSgfFolder,
        Func<PlayRoomRecordFolderRow, GameRecordStorage?> resolve,
        Func<string, string?> getOverride, bool canEdit, string message)
    {
        var mouse = drawing.ToVirtualPoint(mousePosition);
        var ink = new Color(244, 238, 218);
        var subdued = new Color(175, 193, 196);
        var accent = new Color(99, 223, 185);
        drawing.Begin();
        drawing.DrawBackground();
        var panel = new Rectangle(390, 100, 1180, 860);
        drawing.FillRectangle(new Rectangle(408, 120, 1180, 860), new Color(0, 0, 0, 130));
        drawing.FillRectangle(panel, new Color(21, 25, 32, 246));
        drawing.DrawRectangle(panel, 2, new Color(82, 111, 114));
        drawing.DrawText("棋譜保存サービス", new Vector2(440, 142), ink, 0.58f);
        Back.Draw(mouse, drawing);
        drawing.DrawText("ゲームオアシスのデフォルトの棋譜フォルダー", new Vector2(440, 214), accent, 0.31f);
        DrawFolderLink(drawing, mouse, commonSgfFolder, CommonFolderBounds, 0.32f);
        CommonSgf.Draw(mouse, drawing);
        drawing.DrawFittedText("パスをクリックするとフォルダーを開きます。保存方法の変更は次回の保存または起動時に反映します。",
            new Rectangle(440, 300, 1070, 26), subdued, 0.29f);

        for (var i = 0; i < PageSize && page * PageSize + i < rows.Count; i++)
        {
            var row = rows[page * PageSize + i];
            var y = RowTop(i);
            var storage = resolve(row);
            drawing.FillRectangle(new Rectangle(440, y, 1070, 145), new Color(30, 40, 48));
            drawing.DrawDynamicText(row.Name, new Rectangle(456, y + 10, 1038, 30), ink, 0.36f);
            drawing.DrawFittedText(row.LastUsedFolder is null ? "プレイルーム" : "使用実績", new Rectangle(456, y + 47, 170, 26), accent, 0.29f);
            DrawFolderLink(drawing, mouse, row.LastUsedFolder ?? row.ReportedFolder, ReportedFolderBounds(i), 0.30f);
            if (storage is null)
            {
                if (!row.LinkOnly)
                    drawing.DrawFittedText("コントロールできません。プレイルームを確認してください。",
                        new Rectangle(456, y + 106, 1054, 24), subdued, 0.28f);
                continue;
            }
            drawing.DrawFittedText("Game Oasis", new Rectangle(456, y + 79, 170, 26), subdued, 0.29f);
            DrawFolderLink(drawing, mouse, storage.PrimaryDirectory, ConfiguredFolderBounds(i), 0.30f);
            drawing.DrawFittedText(storage.Mode switch
            {
                GameRecordStorageMode.GameOasis => "ゲームオアシスの設定だけを使う。",
                GameRecordStorageMode.GameOasisWithFallback => "ゲームオアシスの設定を使う。それができないとき、プレイルームにお任せする。",
                _ => "プレイルームにお任せする。",
            }, new Rectangle(456, y + 113, 1054, 24), accent, 0.28f);
            if (!canEdit) continue;
            Browse[i].Draw(mouse, drawing);
            if (getOverride(row.Id) is not null)
                Clear[i].Draw(mouse, drawing);
            Mode[i].Draw(mouse, drawing);
        }

        var pageCount = Math.Max(1, (rows.Count + PageSize - 1) / PageSize);
        if (page > 0) Previous.Draw(mouse, drawing);
        if (page + 1 < pageCount) Next.Draw(mouse, drawing);
        drawing.DrawText($"{page + 1} / {pageCount}", new Vector2(440, 858), subdued, 0.31f);
        if (!string.IsNullOrWhiteSpace(message))
            drawing.DrawDynamicText(message, new Rectangle(440, 913, 1070, 26), new Color(255, 205, 140), 0.28f);
        drawing.End();
    }

    private static void DrawFolderLink(KfwStationeryDrawingTools drawing, Point mouse,
        string? path, Rectangle bounds, float scale)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            drawing.DrawDynamicText("未設定", bounds, new Color(175, 193, 196), scale);
            return;
        }

        var hovered = bounds.Contains(mouse);
        if (hovered)
            drawing.FillRectangle(bounds, new Color(42, 58, 67));
        drawing.DrawDynamicText(path, bounds,
            hovered ? new Color(233, 250, 255) : new Color(151, 215, 233), scale);
    }
}
