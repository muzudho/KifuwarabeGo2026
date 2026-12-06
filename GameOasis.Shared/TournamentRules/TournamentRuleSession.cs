namespace GameOasis.Shared.TournamentRules;
using GameOasis.Shared.UniversalForms;

public sealed class TournamentRuleSession
{
    public const int ListPageSize=6, FieldPageSize=8;
    public ITournamentRuleCatalog Catalog { get; }
    public IReadOnlyList<TournamentRuleEntry> Entries { get; private set; }
    public int SelectedIndex { get; private set; }
    public int Page=>SelectedIndex/ListPageSize;
    public int PageCount=>Math.Max(1,(Entries.Count+ListPageSize-1)/ListPageSize);
    public int FieldPage { get; private set; }
    public int DetailsPage { get; private set; }
    public bool IsOrdering { get; private set; }
    private IReadOnlyList<TournamentRuleEntry>? _orderSnapshot;
    private string? _orderSelectedId;
    public void ChangeDetailsPage(int delta)=>DetailsPage=Math.Clamp(DetailsPage+delta,0,Math.Max(0,(Catalog.Definition.Properties.Fields.Count-1)/6));
    public void BeginOrder(){RequireWritable();_orderSnapshot=Entries.ToArray();_orderSelectedId=Selected?.Id;IsOrdering=true;}
    public void CancelOrder(){if(_orderSnapshot is not null){Entries=_orderSnapshot;SelectedIndex=Math.Max(0,Entries.ToList().FindIndex(e=>e.Id==_orderSelectedId));}_orderSnapshot=null;IsOrdering=false;}
    public void SaveOrder(){if(!IsOrderDirty){CancelOrder();return;}RequireWritable();var id=Selected?.Id;Commit(Entries,id);_orderSnapshot=null;IsOrdering=false;}
    public FormDraft? Draft { get; private set; }
    public bool IsEditing=>Draft is not null;
    public bool IsReadOnly { get; set; }
    public string? PendingDeleteId { get; private set; }
    public string Message { get; set; }="";
    public TournamentRuleEntry? Selected=>Entries.ElementAtOrDefault(SelectedIndex);
    private string? _editId, _templateId;
    private string[]? _editSnapshot;
    public bool IsEditDirty=>Draft is not null && (_editId is null || _editSnapshot is null || !_editSnapshot.SequenceEqual(Draft.Values));
    public bool IsOrderDirty=>IsOrdering && _orderSnapshot is not null && !_orderSnapshot.Select(e=>e.Id).SequenceEqual(Entries.Select(e=>e.Id));

    public TournamentRuleSession(ITournamentRuleCatalog catalog,string? selectedId=null)
    {
        Catalog=catalog;catalog.Definition.Validate();Entries=catalog.Load();ValidateIdentities(Entries);
        SelectedIndex=Math.Max(0,Entries.ToList().FindIndex(e=>e.Id==selectedId));
    }
    private static void ValidateIdentities(IReadOnlyList<TournamentRuleEntry> entries)
    {if(entries.Any(e=>e is null || string.IsNullOrWhiteSpace(e.Id) || e.Values is null) || entries.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()!=entries.Count)throw new FormatException("トーナメントルール ID が不正または重複しています。");}
    public void Select(int index) {if(!IsEditing && PendingDeleteId is null && index>=0 && index<Entries.Count){SelectedIndex=index;DetailsPage=0;}}
    public void ChangePage(int delta)=>Select(Math.Clamp(Page+delta,0,PageCount-1)*ListPageSize);
    public void ChangeFieldPage(int delta)=>FieldPage=Math.Clamp(FieldPage+delta,0,Math.Max(0,(Catalog.Definition.Properties.Fields.Count-1)/FieldPageSize));
    private void RequireWritable(){if(IsReadOnly)throw new InvalidOperationException("現在はトーナメントルールを変更できません。");}
    public void BeginEdit(bool add=false,bool duplicate=false)
    {
        RequireWritable();var entry=add ? Catalog.Create() : Selected;if(entry is null)return;
        _editId=add || duplicate ? null : entry.Id;_templateId=duplicate ? entry.Id : entry.TemplateId;
        var fields=Catalog.Definition.Properties.Fields;
        Draft=new(Catalog.Definition.Properties,fields.Select(f=>entry.Values.GetValueOrDefault(f.Id,f.DefaultValue)));
        if(duplicate){var index=fields.ToList().FindIndex(f=>f.Id==Catalog.Definition.NameField);if(index>=0)Draft.Values[index]+=" Copy";}
        _editSnapshot=Draft.Values.ToArray();FieldPage=0;Message="";
    }
    public void Discard(){_editSnapshot=null;Draft=null;_editId=null;_templateId=null;FieldPage=0;Message="";}
    public void SaveEdit()
    {
        if(Draft is null)return;if(!IsEditDirty){Discard();return;}RequireWritable();
        if(Draft.Validate() is { } error)throw new FormatException(error);
        var values=Draft.Definition.Fields.Select((field,index)=>(field.Id,field.Type,Value:Draft.Values[index])).Where(p=>p.Type!="action").ToDictionary(p=>p.Id,p=>p.Value);
        var entry=new TournamentRuleEntry(_editId ?? Guid.NewGuid().ToString("N"),values,_templateId);
        var next=_editId is null ? Entries.Append(entry).ToArray() : Entries.Select(e=>e.Id==_editId ? entry : e).ToArray();
        if(Catalog.Validate(entry) is { } domainError)throw new FormatException(domainError);
        Commit(next,entry.Id);Discard();Message="トーナメントルールを保存しました。";
    }
    private void Commit(IReadOnlyList<TournamentRuleEntry> next,string? selectedId)
    {
        ValidateIdentities(next);foreach(var item in next)if(Catalog.Validate(item) is { } error)throw new FormatException(error);Catalog.Save(next);Entries=Catalog.Load();ValidateIdentities(Entries);
        SelectedIndex=Math.Clamp(Entries.ToList().FindIndex(e=>e.Id==selectedId),0,Math.Max(0,Entries.Count-1));
    }
    public void RequestDelete(){RequireWritable();if(Selected is not null && Entries.Count>Catalog.MinimumCount)PendingDeleteId=Selected.Id;}
    public void CancelDelete()=>PendingDeleteId=null;
    public void ConfirmDelete()
    {
        RequireWritable();if(PendingDeleteId is not { } id || Entries.Count<=Catalog.MinimumCount)return;
        Commit(Entries.Where(e=>e.Id!=id).ToArray(),Entries.ElementAtOrDefault(Math.Max(0,SelectedIndex-1))?.Id);PendingDeleteId=null;Message="トーナメントルールを削除しました。";
    }
    public void Move(int delta)
    {
        RequireWritable();var target=SelectedIndex+delta;if(Selected is not { } selected || target<0 || target>=Entries.Count)return;
        var next=Entries.ToArray();(next[SelectedIndex],next[target])=(next[target],next[SelectedIndex]);if(IsOrdering){Entries=next;SelectedIndex=target;}else Commit(next,selected.Id);
    }
    public void Import(string path){RequireWritable();Catalog.Import(path);Entries=Catalog.Load();ValidateIdentities(Entries);SelectedIndex=Math.Max(0,Entries.Count-1);Message="トーナメントルールを取り込みました。";}
}
