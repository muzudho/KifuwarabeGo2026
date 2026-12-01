namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connectors;

using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;

public sealed class CsaConnectorScreen
{
    public static CsaConnectorScreen Default { get; } = new();
    public Button Back { get; } = new(new Rectangle(1500, 140, 200, 60), "BACK", .4f);
    public Button Config { get; } = new(new Rectangle(180, 420, 360, 64), "CONFIG FILE...", .4f);
    public Button Check { get; } = new(new Rectangle(180, 560, 360, 64), "CHECK CONNECTION", .35f);
    public Button Play { get; } = new(new Rectangle(590, 560, 360, 64), "START MATCH", .4f);
    public Button Stop { get; } = new(new Rectangle(1000, 560, 360, 64), "STOP", .4f);
    public void Draw(KfwStationeryDrawingTools drawing, Point mousePosition, string config, string status, bool running)
    {
        var mouse = drawing.ToVirtualPoint(mousePosition);
        drawing.Begin(); drawing.DrawBackground();
        drawing.FillRectangle(new Rectangle(100, 76, 1720, 932), new Color(21, 25, 32));
        drawing.DrawDynamicText("CSA コネクター", new Rectangle(180, 140, 1100, 65), Color.White, .7f);
        Back.Draw(mouse, drawing);
        drawing.DrawDynamicText("設定ファイル（*.local.json）", new Rectangle(180, 270, 1500, 50), new Color(99, 223, 185), .45f);
        drawing.DrawDynamicText(string.IsNullOrEmpty(config) ? "設定ファイルを選択してください。" : config,
            new Rectangle(180, 340, 1500, 50), Color.White, .36f);
        if (!running) { Config.Draw(mouse, drawing); if (!string.IsNullOrEmpty(config)) { Check.Draw(mouse, drawing); Play.Draw(mouse, drawing); } }
        else Stop.Draw(mouse, drawing);
        drawing.DrawDynamicText(status, new Rectangle(180, 690, 1500, 110), new Color(255, 210, 140), .38f);
        drawing.DrawDynamicText("CHECKはログイン確認のみ。START MATCHは対局待ちに入り、1局対局します。", new Rectangle(180, 835, 1500, 55), new Color(180, 195, 195), .36f);
        drawing.DrawDynamicText("BACKで画面を離れても接続は続きます。対局中のSTOPやアプリ終了は接続を切断します。", new Rectangle(180, 910, 1500, 55), new Color(180, 195, 195), .34f);
        drawing.End();
    }
}
