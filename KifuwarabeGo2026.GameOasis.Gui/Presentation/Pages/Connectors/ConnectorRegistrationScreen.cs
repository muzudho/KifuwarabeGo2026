namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connectors;

using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;

/// <summary>Registers bundled connectors without modifying server profiles or credentials.</summary>
public sealed class ConnectorRegistrationScreen
{
    public static ConnectorRegistrationScreen Default { get; } = new();
    public Button Back { get; } = new(new Rectangle(1500, 140, 200, 60), "BACK", .4f);
    public Button Add { get; } = new(new Rectangle(1230, 680, 450, 64), "ADD CGOS", .4f);
    public Button Remove { get; } = new(new Rectangle(1430, 350, 250, 64), "REMOVE", .4f);
    public void Draw(KfwStationeryDrawingTools drawing, Point mousePosition, bool registered, bool running, string message)
    {
        var mouse = drawing.ToVirtualPoint(mousePosition);
        drawing.Begin();
        drawing.DrawBackground();
        drawing.FillRectangle(new Rectangle(100, 76, 1720, 932), new Color(21, 25, 32));
        drawing.DrawDynamicText("コネクター登録", new Rectangle(180, 140, 1100, 65), Color.White, .7f);
        Back.Draw(mouse, drawing);
        drawing.DrawDynamicText("登録済みコネクター", new Rectangle(180, 270, 1100, 50), new Color(99, 223, 185), .48f);
        if (registered)
        {
            drawing.FillRectangle(new Rectangle(180, 335, 1520, 120), new Color(36, 50, 58));
            drawing.DrawDynamicText("CGOS コネクター  /  同梱・囲碁", new Rectangle(210, 353, 1140, 45), Color.White, .48f);
            drawing.DrawDynamicText("CGOSへの接続・対局・観戦", new Rectangle(210, 406, 1100, 32), new Color(180, 195, 195), .36f);
            if (!running) Remove.Draw(mouse, drawing);
            else drawing.DrawDynamicText("接続中：削除できません", new Rectangle(1350, 355, 330, 55), new Color(255, 190, 92), .35f);
        }
        else drawing.DrawDynamicText("登録済みコネクターはありません。", new Rectangle(210, 355, 1200, 50), Color.White, .45f);
        drawing.DrawDynamicText("追加できる同梱コネクター", new Rectangle(180, 580, 1100, 50), new Color(99, 223, 185), .48f);
        drawing.DrawDynamicText("CGOS コネクター", new Rectangle(210, 685, 900, 48), Color.White, .48f);
        if (!registered) Add.Draw(mouse, drawing);
        else drawing.DrawDynamicText("登録済み", new Rectangle(1430, 690, 250, 48), new Color(180, 195, 195), .4f);
        drawing.DrawDynamicText("削除しても接続先・エントリー・ログイン設定は残り、いつでも再追加できます。",
            new Rectangle(180, 805, 1520, 60), new Color(180, 195, 195), .4f);
        drawing.DrawDynamicText(message, new Rectangle(180, 900, 1520, 60), new Color(255, 210, 140), .38f);
        drawing.End();
    }
}
