namespace GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;

/// <summary>Embeddable form: host owns Begin/End, text entry, file dialogs and message transport.</summary>
public sealed class UniversalFormView(FormSession session)
{
    public FormSession Session { get; } = session;
    public int Page { get; set; }
    public bool IncludeSecretsInMessages { get; set; }
    public int PageSize { get; } = 6;
    public int PageCount => Math.Max(1,(Session.Definition.Fields.Count+PageSize-1)/PageSize);
    public event Action<FormField>? EditRequested;
    public string LastError { get; private set; } = "";
    public static Rectangle Row(Rectangle area,int slot) => new(area.X,area.Y+slot*76,area.Width,66);
    public void Draw(StationeryDrawingTools drawing,Rectangle area,Point virtualMouse)
    {
        Page = Math.Clamp(Page,0,PageCount-1);
        var fields = Session.Definition.Fields.Skip(Page*PageSize).Take(PageSize).ToArray();
        for(var i=0;i<fields.Length;i++)
        {
            var field=fields[i];var row=Row(area,i);var bounds=new Rectangle(row.X+row.Width/2,row.Y,row.Width/2,60);
            drawing.DrawDynamicText(field.Label+(field.Required ? " *" : ""),new(row.X,row.Y,row.Width/2-15,60),Color.White,.38f);
            FormRowRenderer.DrawValue(field,Session.GetValue(field.Id),bounds,false,
                (box,label,active,scale)=> { drawing.FillRectangle(box,box.Contains(virtualMouse) ? new Color(46,70,78) : new Color(31,43,50)); drawing.DrawDynamicText(label,box,Color.White,scale); },
                drawing.DrawDynamicText,drawing.FillRectangle);
        }
    }
    public void Click(Rectangle area,Point virtualPoint)
    {
        Page=Math.Clamp(Page,0,PageCount-1);
        var fields=Session.Definition.Fields.Skip(Page*PageSize).Take(PageSize).ToArray();
        for(var i=0;i<fields.Length;i++)
        {
            var field=fields[i];if(field.ReadOnly || !Row(area,i).Contains(virtualPoint)) continue;
            if(field.Type=="action")
            {
                try { Session.Invoke(field.Id,IncludeSecretsInMessages); LastError = ""; }
                catch (InvalidOperationException error) { LastError = error.Message; }
            }
            else if(field.Type=="boolean") Session.SetValue(field.Id,FormEditing.ToggleBoolean(Session.GetValue(field.Id)),out _);
            else EditRequested?.Invoke(field);
            return;
        }
    }
}
