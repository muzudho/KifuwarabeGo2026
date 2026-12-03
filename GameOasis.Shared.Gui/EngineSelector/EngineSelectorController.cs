namespace GameOasis.Shared.Gui.EngineSelector;

using GameOasis.Shared.EngineSelector;
using Microsoft.Xna.Framework;

/// <summary>Host handles persistence/edit dialogs and actual activation through these events.</summary>
public sealed class EngineSelectorController(EngineSelectorSession session)
{
    public EngineSelectorSession Session { get; } = session;
    public event Action<EngineSelectorEntry>? Accepted;
    public event Action? Closed;
    public event Action<EngineSelectorCommand>? CommandRequested;
    public event Action<EngineSelectorEntry>? Inspected;

    public void Click(Point virtualPoint)
    {
        var command = EngineSelectorScreen.Hit(virtualPoint, Session);
        if (command != EngineSelectorCommand.None) { Execute(command); return; }
        if (EngineSelectorScreen.HitItem(virtualPoint, Session) is { } index && Session.Inspect(index))
            Inspected?.Invoke(Session.Selected!);
    }

    public void Execute(EngineSelectorCommand command)
    {
        if (!Session.IsEnabled(command)) return;
        switch (command)
        {
            case EngineSelectorCommand.Use: Accepted?.Invoke(Session.Selected!); break;
            case EngineSelectorCommand.Cancel: Closed?.Invoke(); break;
            case EngineSelectorCommand.Previous: Session.MovePage(-1); break;
            case EngineSelectorCommand.Next: Session.MovePage(1); break;
            case EngineSelectorCommand.PreviousProperties: Session.MovePropertiesPage(-1); break;
            case EngineSelectorCommand.NextProperties: Session.MovePropertiesPage(1); break;
            default: CommandRequested?.Invoke(command); break;
        }
    }
}
