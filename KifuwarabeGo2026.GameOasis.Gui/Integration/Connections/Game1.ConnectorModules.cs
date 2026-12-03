namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using global::GameOasis.Shared.Gui.Connectors;
using KifuwarabeGo2026.GameOasis.Application.Connections;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;

public partial class Game1
{
    private readonly Dictionary<string,IConnectorGuiModule> _connectorModules = new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _connectorModuleErrors = new(StringComparer.Ordinal);
    private IConnectorGuiModule? ActiveConnectorModule => _connectorModules.Values.FirstOrDefault(module=>module.IsOpen);
    private bool IsConnectorModuleOpen => ActiveConnectorModule is not null;
    private ConnectorConnectionState? _connectorConnectionState;
    private ConnectorConnectionState ConnectorConnections => _connectorConnectionState ??= new(_remoteConnections);
    private bool IsSelectedConnectorBusy => _lobbyGuiController.Connectors?.Registrations.ElementAtOrDefault(_connectorSelectedIndex) is { } selected && IsConnectorBusy(selected.Id);
    private bool IsConnectorBusy(string id)
    {
        // The bundled provider owns primary/practice/admin slots for the current CGOS registration.
        var owner = _lobbyGuiController.Connectors?.Cgos?.Id == id ? ConnectorRegistrationCatalog.CgosId : id;
        return ConnectorConnections.IsBusy(owner) || (_connectorModules.TryGetValue(id,out var module) && module.IsRunning);
    }


    private void LoadConnectorGuiModules()
    {
        foreach(var package in _lobbyGuiController.Connectors?.Registrations ?? [])
        {
            if(_connectorModules.ContainsKey(package.Id) || string.IsNullOrEmpty(package.ManifestPath))continue;
            try
            {
                var module=ConnectorGuiModuleLoader.Load(package.ManifestPath);if(module is null)continue;
                if(module.Id!=package.Id)throw new InvalidOperationException("Connector GUI identity does not match the registered package.");
                module.Initialize(CreateConnectorGuiContext(package.Id));_connectorModules.Add(package.Id,module);_connectorModuleErrors.Remove(package.Id);
            }
            catch(Exception error) when(error is not OutOfMemoryException)
            { _connectorModuleErrors[package.Id]="GUI モジュールを読み込めませんでした："+error.GetType().Name;GuiOperationLog.App("Connector GUI load failed",error.GetType().Name); }
        }
    }
    private ConnectorGuiContext CreateConnectorGuiContext(string registrationId)=>new()
    {
        Drawing=()=>_presentationServices!.Stationery, DrawBackground=()=>_presentationServices!.Stationery.DrawBackground(), Clipboard=_clipboardService,
        OpenFile=(title,patterns)=>_fileDialogService.OpenFile(new OpenFileDialogOptions {Title=title,Filters=[new FileDialogFilter("Configuration",patterns)],CheckFileExists=true}),
        Engines=()=>_session.GtpEngineProfiles.Select(e=>new ConnectorEngine(e.Id,e.DisplayName,e.ExecutablePath,e.WorkingDirectoryStr,e.Arguments)).ToArray(),
        Entries=()=>_session.EntryProfiles.Select(e=>new ConnectorEntry(e.Id,e.DisplayName,e.Kind==EntryProfileKind.Computer,e.EngineProfileId,e.EngineOptionOverrides,e.ClientIdentityProfileIds.ToArray())).ToArray(),
        Identities=()=>_session.ClientIdentityProfiles.Select(e=>new ConnectorIdentity(e.Id,e.DisplayName,e.ConnectionProfileId,e.LoginName,e.LoginPass)).ToArray(),
        FindConnector=protocol=>
        {
            var item=_lobbyGuiController.Connectors?.Registrations.FirstOrDefault(item=>item.Id==registrationId && item.Protocol==protocol);
            return item is null?null:new(item.Id,item.DisplayName,item.Protocol,item.Transport,item.Version,item.ExecutablePath,item.ManifestPath);
        },
        OpenServerSelector=OpenGameServerSelector, ReturnToLobby=ReturnToLobbyWithConnections,
        ShowMessage=(message,title)=>ShowMessage(message,title), Log=(message,detail)=>GuiOperationLog.User(message,detail),
        RegisterConnection=(id,activity,stop,dispose)=>
        {
            _remoteConnections.Register(id,()=>
            {
                var state=activity();return new RemoteConnectionActivity(state.IsRunning,Enum.TryParse<RemoteConnectionPhase>(state.Phase,out var phase)?phase:RemoteConnectionPhase.Error,state.Status,state.MoveNumber,state.CanWatch);
            },stop,dispose);
            ConnectorConnections.Bind(registrationId,id);
        },
        CanStart=_remoteConnections.CanStart,
        Started=(id,info)=>{_remoteConnections.Started(id,new(info.Connector,info.Game,info.Destination,info.Entry));}
    };
    private void OpenConnectorModule(string id)
    {
        if(!_connectorModules.TryGetValue(id,out var module))
        {ShowMessage(_connectorModuleErrors.GetValueOrDefault(id,"GUI モジュールを含むコネクターパッケージへ更新してください。"),"コネクター");return;}
        CloseConnectorModuleViews();module.Open();
    }
    private void CloseConnectorModuleViews(){foreach(var module in _connectorModules.Values)module.Hide();}
    private void UpdateConnectorModuleKeyboard(KeyboardState keyboard,GameTime time,bool acceptsInput)
    {foreach(var module in _connectorModules.Values)module.UpdateKeyboard(keyboard,time,acceptsInput && module.IsOpen);}
    private bool TryInputConnectorModuleCharacter(char value)=>ActiveConnectorModule?.TryInputCharacter(value)??false;
}
