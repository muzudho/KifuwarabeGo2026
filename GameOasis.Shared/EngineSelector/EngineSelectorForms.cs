namespace GameOasis.Shared.EngineSelector;

using GameOasis.Shared.UniversalForms;

public static class EngineSelectorForms
{
    // IDs match the existing registration documents; moving the UI does not migrate saved values.
    public static FormDefinition Registration { get; } = FormResources.Load(typeof(EngineSelectorForms).Assembly, "engine-registration.json");

    public static FormDefinition Properties(IEnumerable<FormField>? gameFields = null) =>
        new(1, "engine-properties", Registration.Fields.Select(field => field with { ReadOnly = true, Label = field.Id == "DisplayName" ? "NAME" : field.Label })
            .Concat(gameFields ?? []).ToArray());
}
