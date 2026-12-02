namespace GameOasis.Shared.UniversalForms;

/// <summary>Raw input may temporarily be invalid. Validate only when applying, never while typing.</summary>
public sealed class FormDraft
{
    public FormDefinition Definition { get; }
    public string[] Values { get; }
    public FormDraft(FormDefinition definition,IEnumerable<string> values)
    {
        definition.Validate();Definition=definition;Values=values.ToArray();
        if(Values.Length!=definition.Fields.Count) throw new ArgumentException("Field count mismatch.");
    }
    public string? Validate() => Definition.ValidateDraft(Definition.Fields.Select((field,index)=>(field.Id,Value:Values[index])).ToDictionary(pair=>pair.Id,pair=>pair.Value));
    public FormSession ToSession()
    {
        if(Validate() is { } error) throw new FormatException(error);
        var session=new FormSession(Definition);
        for(var i=0;i<Values.Length;i++)
        {
            var field=Definition.Fields[i];if(field.Type=="action" || field.ReadOnly) continue;
            if(!session.SetValue(field.Id,Values[i],out var problem)) throw new FormatException(problem);
        }
        return session;
    }
}
