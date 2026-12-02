namespace GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;

/// <summary>Schema-driven field rendering for existing layouts and platform input services.</summary>
public static class FormFields
{
    public static string Display(FormField field,string value,bool revealSecret=false,string empty="-") =>
        string.IsNullOrEmpty(value) ? empty : field.Secret && !revealSecret ? new string('●',value.Length) : value;
    public static void Text(FormField field,string value,Rectangle bounds,Action<string,Rectangle,Color,float> draw,float scale=.42f,bool revealSecret=false,string empty="-") =>
        draw(Display(field,value,revealSecret,empty),bounds,Color.White,scale);
}
