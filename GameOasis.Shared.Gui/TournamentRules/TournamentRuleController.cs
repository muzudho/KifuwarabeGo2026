namespace GameOasis.Shared.Gui.TournamentRules;
using GameOasis.Shared.TournamentRules;
using GameOasis.Shared.UniversalForms;
using GameOasis.Shared.Gui.UniversalForms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls;
using StationeryUI.Platform;

public sealed class TournamentRuleController(TournamentRuleSession session)
{
    public TournamentRuleSession Session { get; }=session;
    private readonly TextBoxController _text=new(100000);
    private KeyboardState _previous;
    private int? _active;
    private string _original="";
    public event Action<TournamentRuleEntry>? Accepted;
    public event Action? Closed;
    public event Action? ImportRequested;
    public event Action<string>? StorageRequested;
    public event Action<FormMessage>? ActionRequested;
    public void Draw(StationeryDrawingTools drawing,Point mouse,Action? background=null)=>TournamentRuleScreen.Draw(drawing,Session,mouse,_active,_text.CaretIndex,_text.SelectionStart,_text.SelectionLength,background);
    private void End(bool cancel=false)
    {
        if(_active is { } field && Session.Draft is { } draft)draft.Values[field]=cancel ? _original : _text.Text;
        _active=null;_text.Clear();
    }
    private void Begin(int field)
    {
        End();if(Session.Draft is not { } draft || draft.Definition.Fields[field].ReadOnly)return;
        Session.ChangeFieldPage(field/TournamentRuleSession.FieldPageSize-Session.FieldPage);
        _active=field;_original=draft.Values[field];_text.Begin(_original);
    }
    public bool InputCharacter(char value)
    {
        if(_active is not { } field || Session.Draft is not { } draft)return false;
        _text.TryInputCharacter(value);draft.Values[field]=_text.Text;return true;
    }
    public void UpdateKeyboard(KeyboardState keyboard,GameTime time,IClipboardService clipboard,bool acceptsInput)
    {
        if(!acceptsInput){_previous=keyboard;return;}
        try
        {
            if(keyboard.IsKeyDown(Keys.Escape) && _previous.IsKeyUp(Keys.Escape))
            {if(_active is not null)End(true);else if(Session.IsEditing)Session.Discard();else if(Session.IsOrdering)Session.CancelOrder();else if(Session.PendingDeleteId is not null)Session.CancelDelete();else Closed?.Invoke();}
            else if(Session.IsEditing && keyboard.IsKeyDown(Keys.Tab) && _previous.IsKeyUp(Keys.Tab))
            {
                var count=Session.Draft!.Values.Length;var step=keyboard.IsKeyDown(Keys.LeftShift)||keyboard.IsKeyDown(Keys.RightShift) ? -1 : 1;
                var index=(_active ?? (step>0 ? -1 : 0));End();
                for(var i=0;i<count;i++){index=(index+step+count)%count;if(!Session.Draft.Definition.Fields[index].ReadOnly){Begin(index);break;}}
            }
            else if(_active is { } field)
            {
                var action=_text.HandleKeyboard(keyboard,_previous,time,clipboard,allowClipboardExport:!Session.Draft!.Definition.Fields[field].Secret);
                Session.Draft.Values[field]=_text.Text;
                if(action is TextBoxKeyboardAction.Commit or TextBoxKeyboardAction.Cancel)End(action==TextBoxKeyboardAction.Cancel);
            }
        }
        catch(Exception error){Session.Message=error.Message;}
        _previous=keyboard;
    }
    public void InvokeProperty(int field)
    {
        End();if(Session.Draft is not { } draft)return;
        var message=draft.ToSession().Invoke(draft.Definition.Fields[field].Id);
        ActionRequested?.Invoke(message);
    }
    public void Click(Point point,StationeryDrawingTools drawing)
    {
        try
        {
            if(TournamentRuleScreen.FieldHit(Session,point) is { } field)
            {
                End();var definition=Session.Draft!.Definition.Fields[field];
                if(definition.Type=="boolean")Session.Draft.Values[field]=FormEditing.ToggleBoolean(Session.Draft.Values[field]);
                else if(definition.Type=="enum")
                {
                    var choices=definition.Choices!.Where(c=>c.IsEnabled).ToArray();var index=Array.FindIndex(choices,c=>c.Value==Session.Draft.Values[field]);
                    if(choices.Length>0)Session.Draft.Values[field]=choices[(index+1)%choices.Length].Value;
                }
                else if(definition.Type=="action")InvokeProperty(field);
                else
                {
                    Begin(field);var bounds=TournamentRuleScreen.Field(field%TournamentRuleSession.FieldPageSize).Value;
                    var shown=FormFields.Display(definition,_text.Text,empty:"");
                    _text.BeginMouseSelection(drawing.GetTextCaretIndex(point.X,shown,bounds,.42f),false);_text.EndMouseSelection();
                }
                return;
            }
            End();
            if(!Session.IsEditing && Session.PendingDeleteId is null)
                for(var row=0;row<TournamentRuleSession.ListPageSize;row++)if(TournamentRuleScreen.Row(row).Contains(point)){Session.Select(Session.Page*TournamentRuleSession.ListPageSize+row);return;}
            Execute(TournamentRuleScreen.Hit(Session,point));
        }
        catch(Exception error){Session.Message=error.Message;}
    }
    public void Execute(TournamentRuleCommand command)
    {
        End();
        switch(command)
        {
            case TournamentRuleCommand.OpenStorage:StorageRequested?.Invoke(Session.Catalog.StoragePath);break;
            case TournamentRuleCommand.Back:Closed?.Invoke();break;
            case TournamentRuleCommand.Accept:if(Session.Selected is { } selected)Accepted?.Invoke(selected);break;
            case TournamentRuleCommand.Add:Session.BeginEdit(add:true);break;
            case TournamentRuleCommand.Edit:Session.BeginEdit();break;
            case TournamentRuleCommand.Duplicate:Session.BeginEdit(duplicate:true);break;
            case TournamentRuleCommand.Delete:Session.RequestDelete();break;
            case TournamentRuleCommand.ConfirmDelete:Session.ConfirmDelete();break;
            case TournamentRuleCommand.CancelDelete:Session.CancelDelete();break;
            case TournamentRuleCommand.Save:if(Session.IsOrdering)Session.SaveOrder();else Session.SaveEdit();break;
            case TournamentRuleCommand.Discard:if(Session.IsOrdering)Session.CancelOrder();else Session.Discard();break;
            case TournamentRuleCommand.Previous:if(Session.IsEditing)Session.ChangeFieldPage(-1);else Session.ChangePage(-1);break;
            case TournamentRuleCommand.Next:if(Session.IsEditing)Session.ChangeFieldPage(1);else Session.ChangePage(1);break;
            case TournamentRuleCommand.Order:Session.BeginOrder();break;
            case TournamentRuleCommand.DetailsPrevious:Session.ChangeDetailsPage(-1);break;
            case TournamentRuleCommand.DetailsNext:Session.ChangeDetailsPage(1);break;
            case TournamentRuleCommand.Up:Session.Move(-1);break;
            case TournamentRuleCommand.Down:Session.Move(1);break;
            case TournamentRuleCommand.Import:ImportRequested?.Invoke();break;
        }
    }
}
