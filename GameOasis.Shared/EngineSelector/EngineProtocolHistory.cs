namespace GameOasis.Shared.EngineSelector;

/// <summary>Recent observations for one connector, keyed by the configuration that was tested.</summary>
public sealed class EngineProtocolHistory(string protocol)
{
    private readonly Dictionary<string, EngineProtocolCheckResult> results = new();

    public void Record(string fingerprint, EngineProtocolCheckResult result) => results[fingerprint] = result;

    public int Priority(string? fingerprint, bool registeredConfirmation)
    {
        if (fingerprint is null) return 3;
        if (results.TryGetValue(fingerprint, out var result)) return result.Confirmed ? 0 : 2;
        return registeredConfirmation ? 0 : 1;
    }

    public string Describe(string? fingerprint, bool registeredConfirmation) => Priority(fingerprint, registeredConfirmation) switch
    {
        0 => $"{protocol} 確認済み",
        1 => $"{protocol} 未確認",
        2 => $"{protocol} 低優先度：{results[fingerprint!].Message}",
        _ => "実行ファイルが見つかりません"
    };
}
