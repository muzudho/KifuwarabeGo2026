namespace GameOasis.Shared.Gui.Connectors;

using GameOasis.Shared.GameServerSelector;
using GameOasis.Shared.Connectors;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StationeryUI.MonoGame;
using StationeryUI.Platform;

public sealed record ConnectorEngine(string Id, string Name, string Executable, string? Directory, string Arguments)
{
    public IReadOnlyDictionary<string, string>? VerifiedEngineProtocols { get; init; }
}
public sealed record ConnectorEntry(string Id, string Name, bool IsComputer, string EngineId,
    IReadOnlyDictionary<string, string> Options, IReadOnlyList<string> IdentityIds);
public sealed record ConnectorIdentity(string Id, string Name, string? DestinationId, string Login, string Password) { public override string ToString()=>"Connector identity: "+Id; }
public sealed record ConnectorPackage(string Id, string Name, string Protocol, string Transport, string Version, string Executable, string Manifest);
public sealed record ConnectorActivity(bool IsRunning, string Phase, string Status, int MoveNumber = 0, bool CanWatch = false);
public sealed record ConnectorConnectionInfo(string Connector, string Game, string Destination, string Entry);

/// <summary>Services supplied by the platform; modules own their game and protocol.</summary>
public sealed class ConnectorGuiContext
{
    public Func<Type, object?>? GetService { get; init; }
    public required Func<StationeryDrawingTools> Drawing { get; init; }
    public required Action DrawBackground { get; init; }
    public required IClipboardService Clipboard { get; init; }
    public required Func<string, string[], string?> OpenFile { get; init; }
    public required Func<IReadOnlyList<ConnectorEngine>> Engines { get; init; }
    public Func<string, string, string, bool>? ConfirmEngineProtocol { get; init; }
    public required Func<IReadOnlyList<ConnectorEntry>> Entries { get; init; }
    public required Func<IReadOnlyList<ConnectorIdentity>> Identities { get; init; }
    public required Func<string, ConnectorPackage?> FindConnector { get; init; }
    public required Action<IGameServerCatalog, string?, Func<bool>, Action<GameServerEntry>> OpenServerSelector { get; init; }
    public required Action ReturnToLobby { get; init; }
    public required Action<string, string> ShowMessage { get; init; }
    public required Action<string, string> Log { get; init; }
    public required Action<string, Func<ConnectorActivity>, Func<Task>, Action> RegisterConnection { get; init; }
    public required Func<string, bool> CanStart { get; init; }
    public required Action<string, ConnectorConnectionInfo> Started { get; init; }
}

public interface IConnectorGuiModule
{
    string Id { get; }
    string Title { get; }
    string Caption { get; }
    bool IsOpen { get; }
    bool IsRunning { get; }
    string ScreenPath { get; }
    string Breadcrumb { get; }
    IReadOnlyList<ConnectorProfileFile> ProfileFiles { get; }
    void Initialize(ConnectorGuiContext context);
    void Open();
    void Hide();
    bool OpenConnection(string connectionId, bool watch);
    void Click(Point virtualPoint);
    void Draw(Point physicalMouse);
    void UpdateKeyboard(KeyboardState keyboard, GameTime time, bool acceptsInput);
    bool TryInputCharacter(char value);
}

/// <summary>Advances connection state even while the module has no visible view.</summary>
public interface IConnectorBackgroundUpdate
{
    void UpdateConnections();
}
