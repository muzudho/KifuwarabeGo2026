namespace GameOasis.Shared.UniversalForms;
using System.Globalization;
using System.Text.Json;

public sealed record FormMessage(string Kind, string FormId, string RequestId, string? ActionId, IReadOnlyDictionary<string, object?> Values, int SchemaVersion = 1)
{
    public string ToJson() => JsonSerializer.Serialize(this, FormDefinition.JsonOptions);
}
public sealed class FormSession
{
    public FormDefinition Definition { get; }
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    public event Action<FormMessage>? Message;
    public FormSession(FormDefinition definition)
    { definition.Validate(); Definition = definition; foreach (var field in definition.Fields.Where(f => f.Type != "action")) _values[field.Id] = field.DefaultValue; }
    public string GetValue(string id) => _values.GetValueOrDefault(id, "");
    public bool SetValue(string id, string value, out string? error)
    {
        var field = Definition.Fields.FirstOrDefault(f => f.Id == id);
        error = field is null ? "不明な項目です。" : field.ReadOnly ? "読み取り専用です。" : FormDefinition.ValidateValue(field, value);
        if (error is not null) return false;
        _values[id] = value; return true;
    }
    // Validate the complete document before mutating any value.
    public void LoadValues(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1 || root.GetProperty("formId").GetString() != Definition.Id) throw new FormatException("Values belong to another form.");
        var pending = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var property in root.GetProperty("values").EnumerateObject())
        {
            var field = Definition.Fields.FirstOrDefault(f => f.Id == property.Name) ?? throw new FormatException("Unknown field.");
            var kind = property.Value.ValueKind;
            var validType = field.Type switch
            {
                "integer" => kind == JsonValueKind.Number && property.Value.TryGetInt64(out _) || kind == JsonValueKind.Null && !field.Required,
                "boolean" => kind is JsonValueKind.True or JsonValueKind.False || kind == JsonValueKind.Null && !field.Required,
                "action" => false,
                _ => kind == JsonValueKind.String,
            };
            if (!validType) throw new FormatException("Incorrect JSON value type.");
            var value = property.Value.ValueKind == JsonValueKind.Null ? "" : property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString()! : property.Value.GetRawText();
            if (!pending.TryAdd(field.Id, value) || FormDefinition.ValidateValue(field, value) is not null) throw new FormatException("Invalid field value.");
        }
        foreach (var pair in pending) _values[pair.Key] = pair.Value;
    }
    private Dictionary<string,object?> Values(bool includeSecrets)
    {
        var values = new Dictionary<string,object?>(StringComparer.Ordinal);
        foreach (var field in Definition.Fields.Where(f => f.Type != "action" && (includeSecrets || !f.Secret)))
        {
            var value = GetValue(field.Id);
            values[field.Id] = field.Type switch
            { "boolean" or "integer" when value.Length == 0 => null, "boolean" when bool.TryParse(value,out var b) => b, "integer" when long.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var n) => n, _ => value };
        }
        return values;
    }
    public string ValuesJson(bool includeSecrets = false) => JsonSerializer.Serialize(new { schemaVersion = 1, formId = Definition.Id, values = Values(includeSecrets) }, FormDefinition.JsonOptions);
    private void ValidateCurrent()
    {
        foreach (var field in Definition.Fields.Where(f => f.Type != "action"))
            if (FormDefinition.ValidateValue(field, GetValue(field.Id)) is { } error) throw new InvalidOperationException(field.Id + ": " + error);
    }
    public FormMessage Submit(bool includeSecrets = false)
    { ValidateCurrent(); var message = new FormMessage("submit", Definition.Id, Guid.NewGuid().ToString("N"), null, Values(includeSecrets)); Message?.Invoke(message); return message; }
    public FormMessage Invoke(string actionId, bool includeSecrets = false)
    {
        var field = Definition.Fields.FirstOrDefault(f => f.Id == actionId && f.Type == "action" && !f.ReadOnly)
            ?? throw new InvalidOperationException("Unknown or disabled action.");
        ValidateCurrent();
        var message = new FormMessage("invoke", Definition.Id, Guid.NewGuid().ToString("N"), field.Id, Values(includeSecrets));
        Message?.Invoke(message); return message;
    }
}
