namespace GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;

/// <summary>Fixed-layout enum editor for hosts which already expose buttons for input routing.</summary>
public static class FormChoiceButtons
{
    public static void Draw(StationeryDrawingTools drawing,FormField field,IReadOnlyList<Button> buttons,
        string selected,Func<string,bool> enabled,Point mouse)
    {
        if(field.Type!="enum" || field.Choices is null || field.Choices.Count!=buttons.Count) throw new ArgumentException("Choice/button mismatch.");
        for(var i=0;i<buttons.Count;i++)
        {
            var choice=field.Choices[i];buttons[i].IsSelected=choice.Value==selected;
            buttons[i].IsEnabled=!field.ReadOnly && choice.IsEnabled && enabled(choice.Value);
            buttons[i].Draw(mouse,drawing);
        }
    }
}
