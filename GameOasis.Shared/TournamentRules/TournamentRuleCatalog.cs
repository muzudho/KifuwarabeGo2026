namespace GameOasis.Shared.TournamentRules;
using GameOasis.Shared.UniversalForms;
using System.Text.Json;

public sealed record TournamentRuleEntry(string Id, IReadOnlyDictionary<string,string> Values, string? TemplateId=null);
public sealed record TournamentRuleDefinition(string Title, FormDefinition Properties, string NameField="DisplayName", int SchemaVersion=1)
{
    public static TournamentRuleDefinition Parse(string json)
    {
        var value=JsonSerializer.Deserialize<TournamentRuleDefinition>(json,FormDefinition.JsonOptions) ?? throw new FormatException("Empty tournament definition.");
        value.Validate();return value;
    }
    public string ToJson(){Validate();return JsonSerializer.Serialize(this,FormDefinition.JsonOptions);}
    public void Validate()
    {
        if(SchemaVersion!=1 || string.IsNullOrWhiteSpace(Title) || Properties is null)throw new FormatException("Invalid tournament definition.");
        Properties.Validate();var name=Properties.Field(NameField);
        if(name.Secret || name.Type!="string")throw new FormatException("Tournament name must be public text.");
    }
}
/// <summary>A game provides data, defaults, persistence and domain validation; the platform owns the screen.</summary>
public interface ITournamentRuleCatalog
{
    TournamentRuleDefinition Definition {get;}
    string StoragePath {get;}
    int MinimumCount=>0;
    IReadOnlyList<TournamentRuleEntry> Load();
    TournamentRuleEntry Create();
    void Save(IReadOnlyList<TournamentRuleEntry> entries);
    string? Validate(TournamentRuleEntry entry)=>Definition.Properties.ValidateDraft(entry.Values);
    bool CanImport=>false;
    void Import(string path)=>throw new NotSupportedException();
}
