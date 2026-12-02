namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

using System.Text.Json.Serialization;

/// <summary>Executable registration only. No protocol detection, engine options, or server credentials.</summary>
public class EngineRegistration
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = "New Engine";
    public string ExecutablePath { get; set; } = "";
    [JsonIgnore] public WorkingDirectoryModel WorkingDirectoryModel { get; set; } = WorkingDirectoryModel.Empty;
    [JsonPropertyName("workingDirectory")]
    public string WorkingDirectoryStr { get => WorkingDirectoryModel.Value; set => WorkingDirectoryModel = WorkingDirectoryModel.FromString(value); }
    public string Arguments { get; set; } = "";

    public EngineRegistration ToRegistration() => new()
    { Id = Id, DisplayName = DisplayName, ExecutablePath = ExecutablePath,
      WorkingDirectoryModel = WorkingDirectoryModel, Arguments = Arguments };
}
