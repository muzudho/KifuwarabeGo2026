namespace GameOasis.Shared.EngineSelector;

using System.Text.Json;

/// <summary>Standard protocol handshakes shared by Game Oasis and its adapters.</summary>
public static class EngineProtocolProbe
{
    public const string Gtp = "gtp";
    public const string Usi = "usi";
    public const string Uci = "uci";
    public const string Renju = "renju-json-v1";

    public static IReadOnlyList<string> Protocols { get; } = Array.AsReadOnly(new[] { Gtp, Usi, Uci, Renju });

    public static Task<EngineProtocolCheckResult> CheckAsync(EngineLaunchConfiguration launch, string protocol,
        CancellationToken cancellation = default) => protocol.ToLowerInvariant() switch
    {
        Gtp => EngineProtocolCheck.RunAsync(launch, "protocol_version", line =>
            line.Length > 2 && line[0] == '=' && char.IsWhiteSpace(line[1]) &&
            int.TryParse(line[2..].Trim(), out var version) && version >= 1, cancellation),
        Usi => launch.Executable == "random" ? Task.FromResult(new EngineProtocolCheckResult(true, "")) :
            EngineProtocolCheck.RunAsync(launch, "usi", line => line == "usiok", TimeSpan.FromMinutes(2), cancellation),
        Uci => EngineProtocolCheck.RunAsync(launch, "uci", line => line == "uciok", cancellation),
        Renju => EngineProtocolCheck.RunAsync(launch, """{"type":"hello","protocol":"renju-json-v1"}""",
            IsRenjuReady, TimeSpan.FromMinutes(5), cancellation, """{"type":"quit"}"""),
        _ => throw new ArgumentException("Unknown engine protocol.", nameof(protocol)),
    };

    private static bool IsRenjuReady(string reply)
    {
        try
        {
            using var document = JsonDocument.Parse(reply);
            var value = document.RootElement;
            return value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "ready" &&
                value.TryGetProperty("protocol", out var protocol) && protocol.ValueKind == JsonValueKind.String && protocol.GetString() == Renju;
        }
        catch (JsonException) { return false; }
    }
}
