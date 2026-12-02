namespace GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;

public sealed record FormEditorLayout(Rectangle Label,Rectangle Value);
public sealed record FormEditorInput(int? ActiveIndex=null,int Caret=0,int SelectionStart=0,int SelectionLength=0);

/// <summary>Shared editable form surface. Host owns text/IME input and persistence, not per-field rendering.</summary>
public static class UniversalFormEditor
{
    public static int? Hit(FormDefinition definition,Func<int,FormEditorLayout> layout,Point virtualPoint)
    {
        for(var i=0;i<definition.Fields.Count;i++)
            if(!definition.Fields[i].ReadOnly && layout(i).Value.Contains(virtualPoint)) return i;
        return null;
    }
    public static void Draw(StationeryDrawingTools drawing,FormDefinition definition,Func<int,string> value,
        Func<int,FormEditorLayout> layout,FormEditorInput input,Point mouse,bool underline=false,float scale=.4f,float? labelScale=null,Color? labelColor=null)
    {
        for(var i=0;i<definition.Fields.Count;i++)
        {
            var field=definition.Fields[i];var box=layout(i);var active=input.ActiveIndex==i && !field.ReadOnly;
            var text=FormFields.Display(field,value(i),empty: "");
            drawing.DrawDynamicText(field.Label,box.Label,labelColor ?? new Color(145,220,200),labelScale ?? scale);
            if(field.Type=="action")
            {
                var button=new StationeryUI.MonoGame.Controls.Button.Button(box.Value,"EXECUTE",scale){IsEnabled=!field.ReadOnly};
                button.Draw(mouse,drawing);continue;
            }
            if(underline)
                drawing.FillRoundedRectangle(new(box.Value.X,box.Value.Bottom+2,box.Value.Width,5),2,
                    active ? new Color(147,244,200) : box.Value.Contains(mouse) ? new Color(185,196,255) : new Color(100,110,145));
            else drawing.FillRectangle(box.Value,active ? new Color(40,60,70) : new Color(14,18,24));
            var content=underline ? box.Value : new Rectangle(box.Value.X+12,box.Value.Y+8,box.Value.Width-24,box.Value.Height-8);
            if(active && input.SelectionLength>0) drawing.DrawTextSelection(text,input.SelectionStart,input.SelectionLength,content,scale);
            drawing.DrawDynamicText(text,content,Color.White,scale);
            if(active) drawing.DrawTextCaret(text,Math.Clamp(input.Caret,0,text.Length),content,scale);
        }
    }
}
