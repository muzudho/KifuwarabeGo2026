namespace GameOasis.Shared.Gui.EngineSelector;

using GameOasis.Shared.EngineSelector;
using GameOasis.Shared.UniversalForms;
using GameOasis.Shared.Gui.UniversalForms;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;

/// <summary>Shared selector surface. Host owns Begin/End and supplies virtual mouse coordinates.</summary>
public static class EngineSelectorScreen
{
    public static Rectangle Bounds => new(230, 126, 1460, 820);
    public static Rectangle ListBounds => new(270, 242, 650, 560);
    public static Rectangle PropertiesBounds => new(950, 270, 700, 532);
    public static Rectangle Row(int slot) => new(286, 258 + slot * 88, 618, 72);
    public static Rectangle PropertyRow(int slot) => new(968, 292 + slot * 70, 664, 52);
    public static Rectangle EditorBounds => new(430, 126, 1060, 820);
    public static Rectangle EditorSaveBounds => new(1288, 156, 162, 48);
    public static Rectangle EditorDiscardBounds => new(1144, 156, 132, 48);
    public static FormEditorLayout EditorField(int slot, bool? isFile = null)
    {
        var row = new Rectangle(626, 272 + slot * 80, 668, 48);
        var file = isFile ?? slot is 1 or 2;
        return new(new(row.X + 16, row.Y + 14, 116, 40), new(row.X + 152, row.Y + 7, row.Width - (file ? 282 : 168), 42));
    }

    public static Rectangle CommandBounds(EngineSelectorCommand command) => command switch
    {
        EngineSelectorCommand.Cancel => new(1368, 156, 132, 48),
        EngineSelectorCommand.Use => new(1518, 156, 132, 48),
        EngineSelectorCommand.Previous => new(730, 816, 90, 44),
        EngineSelectorCommand.Next => new(830, 816, 90, 44),
        EngineSelectorCommand.Add => new(270, 874, 100, 44),
        EngineSelectorCommand.Edit => new(380, 874, 100, 44),
        EngineSelectorCommand.Duplicate => new(490, 874, 120, 44),
        EngineSelectorCommand.Delete => new(620, 874, 100, 44),
        EngineSelectorCommand.Order => new(740, 874, 120, 44),
        EngineSelectorCommand.Settings => new(950, 874, 280, 44),
        EngineSelectorCommand.CheckProtocol => new(1248, 874, 402, 44),
        EngineSelectorCommand.PreviousProperties => new(1450, 816, 90, 44),
        EngineSelectorCommand.NextProperties => new(1560, 816, 90, 44),
        _ => Rectangle.Empty
    };

    public static IEnumerable<EngineSelectorCommand> Visible(EngineSelectorSession session)
    {
        yield return EngineSelectorCommand.Cancel;
        if (!session.IsManagement) yield return EngineSelectorCommand.Use;
        yield return EngineSelectorCommand.Previous;
        yield return EngineSelectorCommand.Next;
        if (session.CanManage)
            foreach (var command in new[] { EngineSelectorCommand.Add, EngineSelectorCommand.Edit, EngineSelectorCommand.Duplicate, EngineSelectorCommand.Delete, EngineSelectorCommand.Order }) yield return command;
        if (session.CanOpenSettings) yield return EngineSelectorCommand.Settings;
        if (session.CanCheckProtocol) yield return EngineSelectorCommand.CheckProtocol;
        if (session.PropertiesPageCount > 1)
        {
            yield return EngineSelectorCommand.PreviousProperties;
            yield return EngineSelectorCommand.NextProperties;
        }
    }

    public static EngineSelectorCommand Hit(Point virtualPoint, EngineSelectorSession session) =>
        Visible(session).FirstOrDefault(command => session.IsEnabled(command) && CommandBounds(command).Contains(virtualPoint));

    public static int? HitItem(Point virtualPoint, EngineSelectorSession session)
    {
        if (session.IsLoading) return null;
        for (var slot = 0; slot < EngineSelectorSession.PageSize; slot++)
        {
            var index = session.Page * EngineSelectorSession.PageSize + slot;
            if (index >= session.Entries.Count) break;
            if (Row(slot).Contains(virtualPoint) && (session.InspectUnavailable || session.Entries[index].CanSelect)) return index;
        }
        return null;
    }

    public static int? HitEditorField(Point virtualPoint, FormDefinition definition, int page = 0,
        Func<int, FormEditorLayout>? layout = null)
    {
        var offset = Math.Clamp(page, 0, Math.Max(0, (definition.Fields.Count - 1) / 6)) * 6;
        var visible = definition with { Fields = definition.Fields.Skip(offset).Take(6).ToArray() };
        var slot = UniversalFormEditor.Hit(visible, layout ?? (i => EditorField(i, visible.Fields[i].Type == "file")), virtualPoint);
        return slot is { } index ? offset + index : null;
    }

    public static void Draw(StationeryDrawingTools draw, EngineSelectorSession session, Point mouse)
    {
        draw.FillRectangle(new(0, 0, 1920, 1080), new Color(0, 0, 0, 105));
        draw.FillRectangle(new(Bounds.X + 18, Bounds.Y + 20, Bounds.Width, Bounds.Height), new Color(0, 0, 0, 145));
        draw.FillRectangle(Bounds, new Color(19, 24, 31, 248));
        draw.DrawRectangle(Bounds, 2, new Color(116, 145, 146));
        draw.DrawText(session.Title, new(Bounds.X + 30, Bounds.Y + 24), new Color(244, 238, 218), .78f);
        draw.DrawText("LIST", new(ListBounds.X, ListBounds.Y - 34), new Color(180, 195, 195), .46f);
        draw.DrawText("PROPERTIES", new(PropertiesBounds.X, PropertiesBounds.Y - 34), new Color(180, 195, 195), .46f);
        foreach (var box in new[] { ListBounds, PropertiesBounds })
        {
            draw.FillRectangle(box, new Color(15, 20, 26));
            draw.DrawRectangle(box, 1, new Color(67, 84, 92));
        }
        if (session.IsLoading) DrawLoading(draw);
        else
        {
            if (session.Entries.Count == 0)
                draw.DrawFittedText(session.EmptyMessage, new(290, 498, 610, 48), new Color(255, 211, 138), .34f);
            for (var slot = 0; slot < EngineSelectorSession.PageSize; slot++)
            {
                var index = session.Page * EngineSelectorSession.PageSize + slot;
                if (index >= session.Entries.Count) break;
                DrawRow(draw, session, index, Row(slot), mouse);
            }
            if (session.Selected is { } selected)
            {
                var fields = selected.Properties.Fields.Skip(session.PropertiesPage * EngineSelectorSession.PropertiesPageSize).Take(EngineSelectorSession.PropertiesPageSize).ToArray();
                for (var i = 0; i < fields.Length; i++)
                {
                    var field = fields[i]; var row = PropertyRow(i);
                    draw.DrawDataRowFrame(row);
                    draw.DrawFittedText(field.Label, new(row.X + 16, row.Y + 7, 116, 38), new Color(180, 195, 195), .36f);
                    draw.DrawDynamicText(FormFields.Display(field, selected.Values.GetValueOrDefault(field.Id, field.DefaultValue)), new(row.X + 152, row.Y + 7, row.Width - 168, 38), Color.White, .46f);
                }
            }
            else draw.DrawText("NO ENGINE", new(PropertiesBounds.X + 24, PropertiesBounds.Y + 24), Color.White, .5f);
        }
        draw.DrawText($"PAGE {session.Page + 1} / {session.PageCount}", new(600, 817), new Color(227, 224, 210), .42f);
        if (session.StatusMessage.Length > 0)
            draw.DrawFittedText(session.StatusMessage, new(270, 197, 1050, 36), new Color(255, 211, 138), .34f);
        if (session.PropertiesPageCount > 1)
            draw.DrawText($"PAGE {session.PropertiesPage + 1} / {session.PropertiesPageCount}", new(1200, 817), new Color(227, 224, 210), .36f);
        foreach (var command in Visible(session))
        {
            var label = command switch
            {
                EngineSelectorCommand.Cancel => session.CancelLabel,
                EngineSelectorCommand.Previous or EngineSelectorCommand.PreviousProperties => "PREV",
                EngineSelectorCommand.NextProperties => "NEXT",
                EngineSelectorCommand.Settings => "MATCH SETTINGS",
                EngineSelectorCommand.CheckProtocol => "プロトコル再確認",
                _ => command.ToString().ToUpperInvariant()
            };
            draw.DrawButton(CommandBounds(command), label, false, mouse, session.IsEnabled(command), command is EngineSelectorCommand.Duplicate or EngineSelectorCommand.Settings ? .3f : .38f);
        }
    }

    public static void DrawEditor(StationeryDrawingTools draw, string title, FormDefinition definition,
        Func<int, string> value, FormEditorInput input, Point mouse, bool dirty, string message = "",
        int page = 0, Func<int, FormEditorLayout>? layout = null)
    {
        draw.FillRectangle(new(0, 0, 1920, 1080), new Color(0, 0, 0, 105));
        draw.FillRectangle(EditorBounds, new Color(19, 24, 31, 248));
        draw.DrawRectangle(EditorBounds, 2, new Color(116, 145, 146));
        draw.DrawText(title, new(EditorBounds.X + 30, EditorBounds.Y + 24), new Color(244, 238, 218), .78f);
        draw.DrawButton(EditorDiscardBounds, "DISCARD", false, mouse, dirty, .30f);
        draw.DrawButton(EditorSaveBounds, dirty ? "SAVE & CLOSE" : "CLOSE", false, mouse, true, dirty ? .27f : .34f);
        var pageCount = Math.Max(1, (definition.Fields.Count + 5) / 6);
        page = Math.Clamp(page, 0, pageCount - 1);
        var offset = page * 6;
        var visible = definition with { Fields = definition.Fields.Skip(offset).Take(6).ToArray() };
        UniversalFormEditor.Draw(draw, visible, i => value(offset + i), layout ?? (i => EditorField(i, visible.Fields[i].Type == "file")),
            input with { ActiveIndex = input.ActiveIndex is { } index ? index - offset : null }, mouse, underline: true, scale: .42f);
        draw.DrawFittedText(message, new(520, 870, 880, 40), new Color(255, 183, 146), .32f);
    }

    private static void DrawRow(StationeryDrawingTools draw, EngineSelectorSession session, int index, Rectangle row, Point mouse)
    {
        var entry = session.Entries[index]; var inspected = index == session.SelectedIndex;
        var inUse = !session.IsManagement && index == session.InUseIndex;
        var hovered = (entry.CanSelect || session.InspectUnavailable) && row.Contains(mouse);
        draw.FillRectangle(row, inUse ? new Color(38, 103, 86) : hovered ? new Color(43, 52, 62) : entry.CanSelect ? new Color(24, 31, 37) : new Color(27, 28, 31));
        draw.DrawRectangle(row, inspected ? 2 : 1, inspected ? new Color(125, 225, 255) : inUse ? new Color(147, 244, 200) : entry.CanSelect ? new Color(70, 85, 94) : new Color(75, 63, 65));
        draw.DrawText($"{index + 1:00}", new(row.X + 14, row.Y + 16), new Color(180, 195, 195), .4f);
        if (inspected) DrawSelectionFingerMark(draw, new(row.X - 55, row.Center.Y - 13), 1.65f);
        DrawEngineIcon(draw, new(row.X + 72, row.Y + 22));
        draw.DrawFittedText(entry.DisplayName, new(row.X + 86, row.Y + 6, row.Width - (inUse ? 196 : 106), 30), entry.CanSelect ? Color.White : new Color(145, 145, 145), .5f);
        if (inUse) draw.DrawText("IN USE", new(row.Right - 82, row.Y + 12), new Color(177, 255, 215), .27f);
        draw.DrawFittedText(entry.Status, new(row.X + 86, row.Y + 39, row.Width - 106, 24), entry.CanSelect ? new Color(99, 223, 185) : new Color(255, 145, 151), .29f);
    }

    private static void DrawSelectionFingerMark(StationeryDrawingTools draw, Vector2 origin, float scale)
    {
        var color = new Color(125, 225, 255);
        var thickness = 2f * scale;
        var points = new[]
        {
            origin + new Vector2(0, 2) * scale,
            origin + new Vector2(5, 2) * scale,
            origin + new Vector2(7, -3) * scale,
            origin + new Vector2(9, -3) * scale,
            origin + new Vector2(10, 0) * scale,
            origin + new Vector2(21, 0) * scale,
            origin + new Vector2(24, 3) * scale,
            origin + new Vector2(21, 6) * scale,
            origin + new Vector2(12, 6) * scale,
            origin + new Vector2(15, 9) * scale,
            origin + new Vector2(13, 12) * scale,
            origin + new Vector2(10, 10) * scale,
            origin + new Vector2(11, 14) * scale,
            origin + new Vector2(8, 16) * scale,
            origin + new Vector2(5, 12) * scale,
            origin + new Vector2(0, 10) * scale,
            origin + new Vector2(0, 2) * scale,
        };

        for (var i = 1; i < points.Length; i++)
            draw.DrawLine(points[i - 1], points[i], thickness, color);
    }


    private static void DrawEngineIcon(StationeryDrawingTools draw, Vector2 center)
    {
        var color = new Color(125, 225, 255);
        var head = new Rectangle((int)center.X - 10, (int)center.Y - 10, 20, 20);
        draw.FillRectangle(head, new Color(28, 49, 61));
        draw.DrawRectangle(head, 2, color);
        draw.DrawCircle(center + new Vector2(-4, -2), 2, color);
        draw.DrawCircle(center + new Vector2(4, -2), 2, color);
        draw.DrawLine(center + new Vector2(-5, 5), center + new Vector2(5, 5), 2, color);
        draw.DrawLine(center + new Vector2(0, -10), center + new Vector2(0, -14), 2, color);
        draw.DrawCircle(center + new Vector2(0, -15), 2, color);
    }

    private static void DrawLoading(StationeryDrawingTools draw)
    {
        var phase = (float)(DateTime.UtcNow.TimeOfDay.TotalSeconds * 2.4);
        for (var slot = 0; slot < EngineSelectorSession.PageSize; slot++)
        {
            var row = Row(slot);
            draw.FillRectangle(row, new Color(29, 35, 42));
            var color = Color.Lerp(new Color(48, 56, 64), new Color(86, 96, 106), (MathF.Sin(phase - slot * .75f) + 1) * .5f);
            draw.FillRectangle(new(row.X + 18, row.Y + 13, 210, 18), color);
            draw.FillRectangle(new(row.X + 18, row.Y + 42, 300, 12), color);
            var property = PropertyRow(slot);
            draw.FillRectangle(new(property.X + 4, property.Y, 150, 14), color);
            draw.FillRectangle(new(property.X + 172, property.Y, 480, 14), color);
        }
        var center = new Vector2(ListBounds.Center.X, ListBounds.Center.Y);
        for (var i = 0; i < 8; i++)
        {
            var angle = phase * 4 + MathF.Tau * i / 8;
            draw.DrawCircle(center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 28, 5,
                new Color(147, 244, 200) * (.22f + .78f * i / 8));
        }
        draw.DrawText("CHECKING ENGINES...", center + new Vector2(-130, 56), new Color(180, 195, 195), .38f);
    }
}
