namespace GameOasis.Shared.Gui.GameServerSelector;
using GameOasis.Shared.GameServerSelector;
using GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;

public enum GameServerSelectorCommand { None,Back,Accept,Add,Edit,Duplicate,Delete,ConfirmDelete,CancelDelete,Save,Discard,Previous,Next,Up,Down,Import,Order,DetailsPrevious,DetailsNext }
/// <summary>The platform's only server selection screen, regardless of game or protocol.</summary>
public static class GameServerSelectorScreen
{
    public static Rectangle Panel => new(230,126,1460,820);
    public static Rectangle ListBounds => new(270,242,650,560);
    public static Rectangle PropertiesBounds => new(950,270,700,532);
    private static readonly Dictionary<GameServerSelectorCommand,(Rectangle Bounds,string Label)> Buttons=new()
    {
        [GameServerSelectorCommand.Back]=(new(1368,156,132,48),"CANCEL"),
        [GameServerSelectorCommand.Accept]=(new(1518,156,132,48),"SELECT"),
        [GameServerSelectorCommand.Previous]=(new(730,816,90,44),"PREV"),
        [GameServerSelectorCommand.Next]=(new(830,816,90,44),"NEXT"),
        [GameServerSelectorCommand.Add]=(new(270,874,100,44),"ADD"),
        [GameServerSelectorCommand.Edit]=(new(380,874,100,44),"EDIT"),
        [GameServerSelectorCommand.Duplicate]=(new(490,874,120,44),"DUPLICATE"),
        [GameServerSelectorCommand.Delete]=(new(620,874,100,44),"DELETE"),
        [GameServerSelectorCommand.Order]=(new(740,874,120,44),"ORDER"),
        [GameServerSelectorCommand.Import]=(new(950,874,210,44),"IMPORT JSON..."),
        [GameServerSelectorCommand.Up]=(new(270,874,100,44),"UP"),
        [GameServerSelectorCommand.Down]=(new(380,874,100,44),"DOWN"),
        [GameServerSelectorCommand.Save]=(new(1288,156,162,48),"SAVE & CLOSE"),
        [GameServerSelectorCommand.Discard]=(new(1144,156,132,48),"DISCARD"),
        [GameServerSelectorCommand.ConfirmDelete]=(new(950,874,210,44),"DELETE THIS?"),
        [GameServerSelectorCommand.CancelDelete]=(new(1172,874,132,44),"CANCEL"),
        [GameServerSelectorCommand.DetailsPrevious]=(new(1450,816,90,44),"PREV"),
        [GameServerSelectorCommand.DetailsNext]=(new(1550,816,90,44),"NEXT")
    };
    public static Rectangle Row(int i)=>new(ListBounds.X+16,ListBounds.Y+16+i*104,ListBounds.Width-32,86);
    public static FormEditorLayout Field(int i)=>new(new(642,264+i*70,132,40),new(778,257+i*70,500,42));
    public static Rectangle CommandBounds(GameServerSelectorSession session,GameServerSelectorCommand command)=>Bounds(session,command);
    public static IEnumerable<GameServerSelectorCommand> Visible(GameServerSelectorSession session)
    {
        if(session.IsOrdering)return [GameServerSelectorCommand.Up,GameServerSelectorCommand.Down,GameServerSelectorCommand.Save,GameServerSelectorCommand.Discard,GameServerSelectorCommand.Previous,GameServerSelectorCommand.Next];
        if(session.IsEditing)return session.Catalog.Definition.Properties.Fields.Count>GameServerSelectorSession.FieldPageSize
            ? [GameServerSelectorCommand.Save,GameServerSelectorCommand.Discard,GameServerSelectorCommand.Previous,GameServerSelectorCommand.Next]
            : [GameServerSelectorCommand.Save,GameServerSelectorCommand.Discard];
        if(session.PendingDeleteId is not null)return [GameServerSelectorCommand.ConfirmDelete,GameServerSelectorCommand.CancelDelete];
        var result=new List<GameServerSelectorCommand>{GameServerSelectorCommand.Back,GameServerSelectorCommand.Previous,GameServerSelectorCommand.Next};
        if(session.Selected is not null)result.Add(GameServerSelectorCommand.Accept);
        if(!session.IsReadOnly)
        {
            result.Add(GameServerSelectorCommand.Add);if(session.Catalog.CanImport)result.Add(GameServerSelectorCommand.Import);
            if(session.Selected is not null)
            {
                result.AddRange([GameServerSelectorCommand.Edit,GameServerSelectorCommand.Duplicate,GameServerSelectorCommand.Order]);
                if(session.Entries.Count>session.Catalog.MinimumCount)result.Add(GameServerSelectorCommand.Delete);
            }
        }
        if(session.Catalog.Definition.Properties.Fields.Count>6 && session.Selected is not null)result.AddRange([GameServerSelectorCommand.DetailsPrevious,GameServerSelectorCommand.DetailsNext]);
        return result;
    }
    private static Rectangle Bounds(GameServerSelectorSession session,GameServerSelectorCommand command)=>session.IsEditing && command is GameServerSelectorCommand.Previous or GameServerSelectorCommand.Next
        ? new Rectangle(command==GameServerSelectorCommand.Previous ? 1144 : 1288,828,132,36) : Buttons[command].Bounds;
    public static bool IsEnabled(GameServerSelectorSession session,GameServerSelectorCommand command)=>command switch
    {
        GameServerSelectorCommand.Previous=>session.IsEditing ? session.FieldPage>0 : session.Page>0,
        GameServerSelectorCommand.Next=>session.IsEditing ? (session.FieldPage+1)*GameServerSelectorSession.FieldPageSize<session.Catalog.Definition.Properties.Fields.Count : session.Page+1<session.PageCount,
        GameServerSelectorCommand.DetailsPrevious=>session.DetailsPage>0,
        GameServerSelectorCommand.DetailsNext=>(session.DetailsPage+1)*6<session.Catalog.Definition.Properties.Fields.Count,
        GameServerSelectorCommand.Up=>session.SelectedIndex>0,
        GameServerSelectorCommand.Down=>session.SelectedIndex+1<session.Entries.Count,
        GameServerSelectorCommand.Order=>session.Entries.Count>1,
        GameServerSelectorCommand.Discard=>session.IsEditing ? session.IsEditDirty : session.IsOrderDirty,
        _=>true
    };
    public static GameServerSelectorCommand Hit(GameServerSelectorSession session,Point point)=>Visible(session).FirstOrDefault(command=>IsEnabled(session,command) && Bounds(session,command).Contains(point));
    public static FormDefinition VisibleProperties(GameServerSelectorSession session)=>session.Catalog.Definition.Properties with
        {Fields=session.Catalog.Definition.Properties.Fields.Skip(session.FieldPage*GameServerSelectorSession.FieldPageSize).Take(GameServerSelectorSession.FieldPageSize).ToArray()};
    public static int? FieldHit(GameServerSelectorSession session,Point point)=>session.IsEditing && UniversalFormEditor.Hit(VisibleProperties(session),Field,point) is { } index
        ? session.FieldPage*GameServerSelectorSession.FieldPageSize+index : null;
    public static void Draw(StationeryDrawingTools drawing,GameServerSelectorSession session,Point mousePosition,int? activeField,int caret,int selectionStart,int selectionLength,Action? background=null)
    {
        var mouse=drawing.ToVirtualPoint(mousePosition);drawing.Begin();if(background is not null)background();else drawing.FillRectangle(new(0,0,1920,1080),new Color(11,13,18));
        void Text(string value,Rectangle box,float scale=.38f,Color? color=null)=>drawing.DrawDynamicText(value,box,color ?? Color.White,scale);
        drawing.FillRectangle(new(Panel.X+18,Panel.Y+20,Panel.Width,Panel.Height),new Color(0,0,0,130));
        drawing.FillRectangle(Panel,new Color(21,25,32,242));drawing.DrawRectangle(Panel,2,new Color(82,111,114));
        Text(session.Catalog.Definition.Title+" CONNECTION SELECT",new(260,150,1060,65),.78f,new Color(244,238,218));
        Text("LIST",new(270,208,650,34),.46f,new Color(180,195,195));
        drawing.FillRectangle(ListBounds,new Color(15,20,26));drawing.DrawRectangle(ListBounds,1,new Color(67,84,92));
        Text("PROPERTIES",new(950,236,700,34),.46f,new Color(180,195,195));
        drawing.FillRectangle(PropertiesBounds,new Color(15,20,26));drawing.DrawRectangle(PropertiesBounds,1,new Color(67,84,92));
        for(var slot=0;slot<GameServerSelectorSession.ListPageSize;slot++)
        {
            var index=session.Page*GameServerSelectorSession.ListPageSize+slot;if(index>=session.Entries.Count)break;
            var entry=session.Entries[index];var meta=session.Catalog.Definition;
            _=int.TryParse(entry.Values.GetValueOrDefault(meta.PortField),out var port);
            ServerDestinationList.DrawRow(drawing,new(entry.Id,entry.Values.GetValueOrDefault(meta.NameField,""),entry.Values.GetValueOrDefault(meta.HostField,""),port),Row(slot),index,index==session.SelectedIndex,mouse,.52f);
        }
        if(session.Selected is { } selected)
        {
            var fields=session.Catalog.Definition.Properties.Fields.Skip(session.DetailsPage*6).Take(6).ToArray();
            for(var i=0;i<fields.Length;i++)
            {
                var field=fields[i];var row=new Rectangle(968,292+i*70,664,52);
                drawing.FillRectangle(row,new Color(24,31,37));drawing.DrawRectangle(row,1,new Color(57,73,82));
                Text(field.Id==session.Catalog.Definition.NameField ? "NAME" : field.Label,new(row.X+16,row.Y+7,120,38),.36f,new Color(180,195,195));
                Text(FormFields.Display(field,selected.Values.GetValueOrDefault(field.Id,field.DefaultValue)),new(row.X+152,row.Y+7,row.Width-168,38),.46f);
            }
        }
        else Text("NO CONNECTION",new(286,270,600,42),.42f);
        Text($"PAGE {session.Page+1} / {session.PageCount}",new(600,817,130,44),.42f,new Color(227,224,210));
        if(session.Catalog.Definition.Properties.Fields.Count>6)Text($"PAGE {session.DetailsPage+1} / {(session.Catalog.Definition.Properties.Fields.Count+5)/6}",new(950,817,470,40),.32f);
        Text(session.IsReadOnly ? "接続中：接続先の変更はできません。" : session.IsOrdering ? "並べ替え：UP / DOWN で移動し、SAVE で確定します。" : session.PendingDeleteId is null ? session.Message : "選択した接続先を削除しますか？",new(270,922,1380,24),.26f,new Color(255,195,140));
        if(session.IsEditing)
        {
            drawing.FillRectangle(new(0,0,1920,1080),new Color(0,0,0,105));
            drawing.FillRectangle(new(444,142,1060,820),new Color(0,0,0,150));
            drawing.FillRectangle(new(430,126,1060,820),new Color(21,25,32));drawing.DrawRectangle(new(430,126,1060,820),2,new Color(116,145,146));
            Text("EDIT SERVICE PROFILE",new(460,150,650,65),.72f);
            drawing.FillRectangle(new(520,228,880,590),new Color(15,20,26));
            var offset=session.FieldPage*GameServerSelectorSession.FieldPageSize;
            UniversalFormEditor.Draw(drawing,VisibleProperties(session),i=>session.Draft!.Values[offset+i],Field,
                new(activeField is { } current ? current-offset : null,caret,selectionStart,selectionLength),mouse,underline:true,scale:.42f,labelScale:.36f,labelColor:new Color(180,195,195));
            Text(session.Message,new(520,874,880,44),.3f,new Color(255,195,140));
        }
        foreach(var command in Visible(session))
        {
            var button=Buttons[command];
            var enabled=IsEnabled(session,command);
            new Button(Bounds(session,command),command==GameServerSelectorCommand.Save && (session.IsEditing ? !session.IsEditDirty : !session.IsOrderDirty) ? "CLOSE" : button.Label,command==GameServerSelectorCommand.Duplicate ? .25f : .34f){IsEnabled=enabled}.Draw(mouse,drawing);
        }
        drawing.End();
    }
}
