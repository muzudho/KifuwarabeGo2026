namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

public sealed record GtpEngineGuiOptionChoice(string Value, bool IsEnabled = true, string DisabledReason = "");
public sealed record GtpEngineGuiOptionSpec(string Id, string Label, string Type, string DefaultValue, int? Min = null,
    int? Max = null, IReadOnlyList<string>? Values = null, string Binding = "",
    IReadOnlyList<GtpEngineGuiOptionChoice>? Choices = null, bool ExternallyManaged = false,
    string? ExternalValue = null)
{
    public global::GameOasis.Shared.UniversalForms.FormField ToFormField() => new(Id, Label, Type switch
    { "check" => "boolean", "spin" => "integer", "combo" => "enum", "filename" => "file", "button" => "action", _ => "string" },
        DefaultValue, Min, Max,
        Choices?.Select(c => new global::GameOasis.Shared.UniversalForms.FormChoice(c.Value,c.IsEnabled,c.DisabledReason)).ToArray()
            ?? Values?.Select(v => new global::GameOasis.Shared.UniversalForms.FormChoice(v)).ToArray(), ExternallyManaged);
}

public static class GtpEngineGuiOptions
{
    public static IReadOnlyList<GtpEngineGuiOptionSpec> ForProfile(GtpEngineProfile profile) =>
        profile.DiscoveredGuiOptions ?? Specs;

    public const int MaximumTextLength = 10_000;
    public const string AvoidEyesId = "AvoidEyes", RandomSeedId = "RandomSeed", RandomMoveId = "RandomMove";
    public const string EngineTagId = "EngineTag", DebugLogFileId = "DebugLogFile", ClearCacheId = "ClearCache";
    public const string BoardSizeId = "BoardSize", InitialMoveCountId = "InitialMoveCount";
    public const string GtpBoardSizeBinding = "gtp.boardsize", NormalRandomMove = "Normal";
    public const string ChebyshevDistanceFromStarRandomMove = "ChebyshevDistanceFromStar";
    public static readonly string[] RandomMoveValues = [NormalRandomMove, ChebyshevDistanceFromStarRandomMove];
    public static readonly GtpEngineGuiOptionSpec[] Specs =
    [
        new(AvoidEyesId, "AvoidEyes", "check", "true"), new(RandomSeedId, "RandomSeed", "spin", "", 0, int.MaxValue),
        new(RandomMoveId, "RandomMove", "combo", ChebyshevDistanceFromStarRandomMove, Values: RandomMoveValues),
        new(EngineTagId, "EngineTag", "string", ""), new(DebugLogFileId, "DebugLogFile", "filename", ""),
        new(ClearCacheId, "ClearCache", "button", "false"),
    ];
    public static readonly GtpEngineGuiOptionSpec[] PonnukiProviderSpecs =
    [
        new(BoardSizeId, "BoardSize", "combo", "9", Values: ["9"], Binding: GtpBoardSizeBinding, Choices: [new("9")]),
        new(InitialMoveCountId, "InitialMoveCount", "spin", "20", 0, 20),
        new(RandomSeedId, "RandomSeed", "spin", "", 0, int.MaxValue),
    ];
    public static int KnownOptionCount => Specs.Length;
    public static bool IsSupportedBoardSize(int boardSize) => boardSize is 9 or 13 or 19;
}
