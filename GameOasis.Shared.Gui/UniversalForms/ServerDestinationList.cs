namespace GameOasis.Shared.Gui.UniversalForms;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;

public sealed record ServerDestinationItem(string Id,string Name,string Host,int Port);
/// <summary>Game-neutral server destination row; no credentials enter the list model.</summary>
public static class ServerDestinationList
{
    public static void DrawRow(StationeryDrawingTools drawing,ServerDestinationItem item,Rectangle bounds,int index,bool selected,Point mouse,float nameScale=.48f)
    {
        drawing.FillRectangle(bounds,selected ? new Color(38,103,86) : bounds.Contains(mouse) ? new Color(43,52,62) : new Color(24,31,37));
        drawing.DrawRectangle(bounds,1,selected ? new Color(147,244,200) : new Color(70,85,94));
        drawing.DrawDynamicText($"{index+1:00}",new(bounds.X+14,bounds.Y+18,45,34),new Color(180,195,195),.4f);
        drawing.DrawDynamicText(item.Name,new(bounds.X+62,bounds.Y+8,bounds.Width-82,34),Color.White,nameScale);
        drawing.DrawDynamicText($"{item.Host}:{item.Port}",new(bounds.X+62,bounds.Y+46,bounds.Width-82,28),new Color(204,211,206),.34f);
    }
}
