namespace GameOasis.Shared.GameServerSelector;
using GameOasis.Shared.UniversalForms;
using System.Text.Json;

public sealed record GameServerEntry(string Id,IReadOnlyDictionary<string,string> Values,string? TemplateId=null)
{
    public override string ToString()=>Id;
}
public sealed record GameServerCatalogDefinition(string Title,FormDefinition Properties,
    string NameField="DisplayName",string HostField="Host",string PortField="Port",int SchemaVersion=1)
{
    public static GameServerCatalogDefinition Parse(string json)
    {
        var definition=JsonSerializer.Deserialize<GameServerCatalogDefinition>(json,FormDefinition.JsonOptions) ?? throw new FormatException("Empty server selector definition.");
        definition.Validate();
        return definition;
    }
    public void Validate()
    {
        if(SchemaVersion!=1 || string.IsNullOrWhiteSpace(Title) || Properties is null)throw new FormatException("Invalid server selector definition.");
        Properties.Validate();
        var name=Properties.Field(NameField);var host=Properties.Field(HostField);var port=Properties.Field(PortField);
        if(name.Secret || host.Secret || port.Secret || port.Type!="integer")throw new FormatException("Server list columns cannot expose secret fields and port must be integer.");
    }
    public string ToJson()=>JsonSerializer.Serialize(this,FormDefinition.JsonOptions);
}

/// <summary>Data boundary only. A connector supplies no screen or input handling.</summary>
public interface IGameServerCatalog
{
    GameServerCatalogDefinition Definition { get; }
    string StoragePath { get; }
    int MinimumCount => 0;
    IReadOnlyList<GameServerEntry> Load();
    GameServerEntry Create();
    void Save(IReadOnlyList<GameServerEntry> entries);
    bool CanImport => false;
    void Import(string path)=>throw new NotSupportedException();
}

