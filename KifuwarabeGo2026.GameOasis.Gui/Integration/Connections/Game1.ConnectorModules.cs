namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using System.Collections.Generic;
using System.IO;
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
    private readonly Dictionary<string, ModuleLifetime> _connectorModuleLifetimes = new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _connectorModuleErrors = new(StringComparer.Ordinal);
    private string? _gameServerSelectorOwner;
    private sealed record ModuleLifetime(LoadedConnectorGuiModule Handle, List<string> Connections);
    private IConnectorGuiModule? ActiveConnectorModule => _connectorModules.Values.FirstOrDefault(module=>module.IsOpen);
    private bool IsConnectorModuleOpen => ActiveConnectorModule is not null;
    private ConnectorConnectionState? _connectorConnectionState;
    private ConnectorConnectionState ConnectorConnections => _connectorConnectionState ??= new(_remoteConnections);
    private bool IsSelectedConnectorBusy => _lobbyGuiController.Connectors?.Registrations.ElementAtOrDefault(_connectorSelectedIndex) is { } selected && IsConnectorBusy(selected.Id);
    private bool IsConnectorBusy(string id)
    {
        // The bundled provider owns primary/practice/admin slots for the current CGOS registration.
        var owner = _lobbyGuiController.Connectors?.Cgos?.Id == id ? ConnectorRegistrationCatalog.CgosId : id;
        return ConnectorConnections.IsBusy(id) || (owner != id && ConnectorConnections.IsBusy(owner)) ||
            (_connectorModules.TryGetValue(id,out var module) && module.IsRunning);
    }


    private void LoadConnectorGuiModules()
    {
        foreach(var package in _lobbyGuiController.Connectors?.Registrations ?? [])
        {
            if(_connectorModules.ContainsKey(package.Id) || string.IsNullOrEmpty(package.ManifestPath))continue;
            try
            {
                LoadConnectorGuiModule(package);
            }
            catch(Exception error) when(error is not OutOfMemoryException)
            { _connectorModuleErrors[package.Id]="GUI モジュールを読み込めませんでした："+error.GetType().Name;GuiOperationLog.App("Connector GUI load failed",error.GetType().Name); }
        }
    }

    private static LoadedConnectorGuiModule? ReadConnectorGuiModule(ConnectorRegistration package)
    {
        if (string.IsNullOrEmpty(package.ManifestPath)) return null;
        var handle = ConnectorGuiModuleLoader.LoadOwned(package.ManifestPath);
        if (handle is null || handle.Module.Id == package.Id) return handle;
        handle.Dispose();
        throw new InvalidDataException("Connector GUI identity does not match the registered package.");
    }

    private void LoadConnectorGuiModule(ConnectorRegistration package)
    {
        var handle = ReadConnectorGuiModule(package);
        if (handle is not null) AttachConnectorGuiModule(package, handle);
    }

    private void AttachConnectorGuiModule(ConnectorRegistration package, LoadedConnectorGuiModule handle)
    {
        var id = package.Id;
        var lifetime = new ModuleLifetime(handle, []);
        try
        {
            handle.Module.Initialize(CreateConnectorGuiContext(package, lifetime.Connections));
            _connectorModules.Add(id, handle.Module);
            _connectorModuleLifetimes.Add(id, lifetime);
            _connectorModuleErrors.Remove(id);
        }
        catch
        {
            ReleaseConnectorGuiModule(id, lifetime);
            throw;
        }
    }

    private void UnloadConnectorGuiModule(string id)
    {
        if (!_connectorModuleLifetimes.TryGetValue(id, out var lifetime)) return;
        if (IsConnectorBusy(id)) throw new InvalidOperationException("Connector is still active.");
        _connectorModuleLifetimes.Remove(id);
        _connectorModules.Remove(id);
        ReleaseConnectorGuiModule(id, lifetime);
    }

    private void ReleaseConnectorGuiModule(string id, ModuleLifetime lifetime)
    {
        void Cleanup(Action action)
        {
            try { action(); }
            catch (Exception error) when (error is not OutOfMemoryException)
            { GuiOperationLog.App("Connector GUI cleanup failed", error.GetType().Name); }
        }
        if (_gameServerSelectorOwner == id) ClearGameServerSelector();
        Cleanup(lifetime.Handle.Module.Hide);
        foreach (var slot in lifetime.Connections)
        {
            Cleanup(() => _remoteConnections.Unregister(slot));
            ConnectorConnections.Unbind(id, slot);
        }
        Cleanup(lifetime.Handle.Dispose);
    }

    private void SwitchConnectorRegistration(ConnectorRegistration package)
    {
        var catalog = _lobbyGuiController.Connectors!;
        var previous = catalog.Registrations.FirstOrDefault(item => item.Id == package.Id);
        if (IsConnectorBusy(package.Id)) throw new InvalidOperationException("Connector is still active.");
        var candidate = ReadConnectorGuiModule(package);
        try { UnloadConnectorGuiModule(package.Id); }
        catch { candidate?.Dispose(); throw; }
        try
        {
            if (candidate is not null) AttachConnectorGuiModule(package, candidate);
            catalog.Register(package);
            _connectorModuleErrors.Remove(package.Id);
        }
        catch
        {
            UnloadConnectorGuiModule(package.Id);
            if (previous is not null)
            {
                try { LoadConnectorGuiModule(previous); }
                catch (Exception error) when (error is not OutOfMemoryException)
                { _connectorModuleErrors[package.Id] = "以前の GUI モジュールを読み込めませんでした：" + error.GetType().Name; }
            }
            throw;
        }
    }

    private ConnectorGuiContext CreateConnectorGuiContext(ConnectorRegistration package, List<string> connectionIds)
    {
        var registrationId = package.Id;
        return new()
        {
            Drawing=()=>_presentationServices!.Stationery, DrawBackground=()=>_presentationServices!.Stationery.DrawBackground(), Clipboard=_clipboardService,
            OpenFile=(title,patterns)=>_fileDialogService.OpenFile(new OpenFileDialogOptions {Title=title,Filters=[new FileDialogFilter("Configuration",patterns)],CheckFileExists=true}),
            Engines=()=>_session.GtpEngineProfiles.Select(e=>new ConnectorEngine(e.Id,e.DisplayName,e.ExecutablePath,e.WorkingDirectoryStr,e.Arguments)).ToArray(),
            Entries=()=>_session.EntryProfiles.Select(e=>new ConnectorEntry(e.Id,e.DisplayName,e.Kind==EntryProfileKind.Computer,e.EngineProfileId,e.EngineOptionOverrides,e.ClientIdentityProfileIds.ToArray())).ToArray(),
            Identities=()=>_session.ClientIdentityProfiles.Select(e=>new ConnectorIdentity(e.Id,e.DisplayName,e.ConnectionProfileId,e.LoginName,e.LoginPass)).ToArray(),
            FindConnector=protocol=>
            {
                var item = _connectorModules.ContainsKey(registrationId)
                    ? _lobbyGuiController.Connectors?.Registrations.FirstOrDefault(item => item.Id == registrationId && item.Protocol == protocol)
                    : package.Protocol == protocol ? package : null;
                return item is null?null:new(item.Id,item.DisplayName,item.Protocol,item.Transport,item.Version,item.ExecutablePath,item.ManifestPath);
            },
            OpenServerSelector=(catalog, selectedId, readOnly, accept) =>
            {
                OpenGameServerSelector(catalog, selectedId, readOnly, accept);
                _gameServerSelectorOwner = registrationId;
            },
            ReturnToLobby=ReturnToLobbyWithConnections,
            ShowMessage=(message,title)=>ShowMessage(message,title), Log=(message,detail)=>GuiOperationLog.User(message,detail),
            RegisterConnection=(id,activity,stop,dispose)=>
            {
                _remoteConnections.Register(id,()=>
                {
                    var state=activity();return new RemoteConnectionActivity(state.IsRunning,Enum.TryParse<RemoteConnectionPhase>(state.Phase,out var phase)?phase:RemoteConnectionPhase.Error,state.Status,state.MoveNumber,state.CanWatch);
                },stop,dispose);
                connectionIds.Add(id);
                ConnectorConnections.Bind(registrationId,id);
            },
            CanStart=id=>_connectorModules.ContainsKey(registrationId) && _remoteConnections.CanStart(id),
            Started=(id,info)=>{_remoteConnections.Started(id,new(info.Connector,info.Game,info.Destination,info.Entry));}
        };
    }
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
