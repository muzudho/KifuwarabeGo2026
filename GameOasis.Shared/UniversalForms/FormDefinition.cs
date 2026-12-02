namespace GameOasis.Shared.UniversalForms;
using System.Globalization;
using System.Text.Json;

public sealed record FormChoice(string Value, bool IsEnabled = true, string DisabledReason = "");
public sealed record FormField(string Id, string Label, string Type, string DefaultValue = "", int? Minimum = null,
    int? Maximum = null, IReadOnlyList<FormChoice>? Choices = null, bool ReadOnly = false,
    bool Secret = false, bool Required = false, int MaximumLength = 10000);

/// <summary>Transport-neutral, versioned definition. Values and actions are separate documents.</summary>
public sealed record FormDefinition(int SchemaVersion, string Id, IReadOnlyList<FormField> Fields)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public static FormDefinition Parse(string json)
    {
        var form = JsonSerializer.Deserialize<FormDefinition>(json, JsonOptions) ?? throw new FormatException("Empty form definition.");
        form.Validate(); return form;
    }
    public string ToJson() { Validate(); return JsonSerializer.Serialize(this, JsonOptions); }
    public void Validate()
    {
        if (SchemaVersion != 1 || string.IsNullOrWhiteSpace(Id) || Fields is null || Fields.Count > 256)
            throw new FormatException("Unsupported form definition.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in Fields)
        {
            if (field is null || string.IsNullOrWhiteSpace(field.Id) || !ids.Add(field.Id) || string.IsNullOrWhiteSpace(field.Label) ||
                field.Type is not ("boolean" or "integer" or "enum" or "string" or "file" or "action") || field.MaximumLength is < 1 or > 100000 ||
                field.DefaultValue is null || field.Minimum > field.Maximum || field.Secret && field.Type is not ("string" or "file"))
                throw new FormatException("Invalid or duplicate form field.");
            if (field.Type == "enum" && (field.Choices is null || field.Choices.Count == 0 || field.Choices.Any(c => c is null || c.Value is null) || field.Choices.Select(c => c.Value).Distinct(StringComparer.Ordinal).Count() != field.Choices.Count))
                throw new FormatException("Invalid enumeration choices.");
            if (field.Type != "action" && field.DefaultValue.Length > 0 && ValidateValue(field, field.DefaultValue) is { } error) throw new FormatException(field.Id + ": " + error);
        }
    }
    public FormField Field(string id) => Fields.FirstOrDefault(f=>f.Id==id) ?? throw new ArgumentException("Unknown form field: "+id);
    public string? ValidateDraft(IReadOnlyDictionary<string,string> values)
    {
        foreach(var field in Fields.Where(f=>f.Type!="action"))
            if(ValidateValue(field,values.GetValueOrDefault(field.Id,field.DefaultValue)) is { } error) return field.Label+": "+error;
        return null;
    }
    public static string? ValidateValue(FormField field, string value)
    {
        if (field.Required && string.IsNullOrWhiteSpace(value)) return "必須項目です。";
        if (value.Length > field.MaximumLength) return "文字数の上限を超えています。";
        if (value.Length == 0 && !field.Required) return null;
        return field.Type switch
        {
            "boolean" when !bool.TryParse(value, out _) => "真偽値を入力してください。",
            "integer" when !long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ||
                field.Minimum is { } min && n < min || field.Maximum is { } max && n > max => "範囲内の整数を入力してください。",
            "enum" when field.Choices?.Any(c => c.Value == value && c.IsEnabled) != true => "有効な選択肢を選んでください。",
            "action" => "action に値は保存できません。",
            _ => null,
        };
    }
}
