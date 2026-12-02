namespace GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;

public static class FormRowRenderer
{
    public static string Abbreviate(string value, int maximum) => value.Length <= maximum ? value : value[..Math.Max(0,maximum-3)] + "...";
    public static string ActionLabel(string type) => type switch { "boolean" => "TOGGLE", "enum" => "SELECT", "file" => "CHANGE", "action" => "EXECUTE", _ => "EDIT" };
    public static void DrawValue(FormField field, string value, Rectangle bounds, bool queued,
        Action<Rectangle,string,bool,float> button, Action<string,Rectangle,Color,float> text,
        Action<Rectangle,Color> fill, Action<FormField,Rectangle>? editLink = null)
    {
        if (field.ReadOnly)
        { fill(bounds,new Color(37,46,54)); text(field.Secret ? "••••••" : field.Type == "action" ? "—" : Abbreviate(value,28),bounds,new Color(182,196,202),.34f); return; }
        if (field.Type == "action") { button(bounds,queued ? "QUEUED" : "EXECUTE",queued,queued ? .27f : .25f); return; }
        var shown = field.Secret ? value.Length == 0 ? "" : "••••••" : field.Type is "string" or "file" ? Abbreviate(value,28) : value;
        text(string.IsNullOrEmpty(shown) ? "<empty>" : shown,bounds,Color.White,.34f);
        editLink?.Invoke(field,bounds);
    }
}
