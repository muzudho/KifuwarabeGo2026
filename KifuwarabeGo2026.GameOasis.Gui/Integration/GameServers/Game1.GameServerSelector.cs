namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using global::GameOasis.Shared.GameServerSelector;
using global::GameOasis.Shared.Gui.GameServerSelector;
using OasisGo.Connectors.Cgos.Application;
using OasisShogi.Connectors.Csa.Application;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.ConnectionTarget;

public partial class Game1
{
    private GameServerSelectorController? _gameServerSelector;
    private Func<bool>? _gameServerReadOnly;
    private void OpenGameServerSelector(IGameServerCatalog catalog,string? selectedId,Func<bool> readOnly,Action<GameServerEntry> accept)
    {
        EndCsaField();_isCsaConnectorOpen=false;_isConnectionsOpen=false;_isConnectorRegistrationOpen=false;_isApplicationSettingsOpen=false;
        _session.CloseCgosConnectionEditPanel();_session.ReturnToLobbyKeepingConnections();
        var state=new GameServerSelectorSession(catalog,selectedId){IsReadOnly=readOnly()};
        var controller=new GameServerSelectorController(state);
        controller.Accepted+=entry=>{accept(entry);_gameServerSelector=null;_gameServerReadOnly=null;};
        controller.Closed+=()=>{_gameServerSelector=null;_gameServerReadOnly=null;ReturnToLobbyWithConnections();};
        controller.ImportRequested+=()=>
        {
            var path=_fileDialogService.OpenFile(new OpenFileDialogOptions{Title="Import server configuration",Filters=[new FileDialogFilter("JSON configuration",["*.json"])],CheckFileExists=true});
            if(path is not null)state.Import(path);
        };
        _gameServerReadOnly=readOnly;_gameServerSelector=controller;
    }
    private void OpenCgosGameServerSelector()
    {
        var selectedId=_session.CgosConnectionProfiles.ElementAtOrDefault(_session.SelectedCgosConnectionProfileIndex)?.Id;
        var catalog=new OasisGo.Connectors.Cgos.Application.GameServerSelector.CgosGameServerCatalog(
            ()=>_session.CgosConnectionProfiles,profiles=>{_lobbyGuiController.SaveCgosConnections(profiles);_session.SetCgosConnectionProfiles(profiles);},
            ApplicationSettingsCgosConnectionStore.Instance.ListPath);
        OpenGameServerSelector(catalog,selectedId,()=>_cgosBlackConnectionProcess.IsRunning||_cgosWhiteConnectionProcess.IsRunning||_cgosAdminProcess.IsRunning,
            entry=>
            {
                if((_gameServerReadOnly?.Invoke() ?? false) && entry.Id!=selectedId)throw new InvalidOperationException("接続中は現在の接続先を選択してください。");
                var index=_session.CgosConnectionProfiles.ToList().FindIndex(p=>p.Id==entry.Id);_session.SelectCgosConnectionProfile(index);
                if(_session.CurrentMode.Kind==GoAppModeKind.Reviewing)_session.ReturnFromReviewingToResting();
                _session.SelectUseKind(GoAppUseKind.CgosClient);_session.OpenCgosConnectionStartScreen();
            });
    }
    private void OpenCsaGameServerSelector()
    {
        _csaUi??=new CsaConnectionSession();var state=_csaUi;if(state.IsEditing)state.Back();var selectedId=state.Selected?.Id;
        var catalog=new OasisShogi.Connectors.Csa.Application.GameServerSelector.CsaGameServerCatalog(state.Catalog);
        OpenGameServerSelector(catalog,selectedId,()=>_csaConnectorProcess.IsRunning,entry=>
        {
            if(_csaConnectorProcess.IsRunning && entry.Id!=selectedId)throw new InvalidOperationException("接続中は現在の接続先を選択してください。");
            state.Select(state.Catalog.Profiles.ToList().FindIndex(p=>p.Id==entry.Id));RefreshCsaRegistrations();state.EnterConnection();_isCsaConnectorOpen=true;_csaWatching=false;
        });
    }
    private void EnsureGameServerSelector()
    {
        if(_gameServerSelector is null && _isCsaConnectorOpen && !_csaWatching && _csaUi is {IsConnection:false})OpenCsaGameServerSelector();
        if(_gameServerSelector is null && _session.UseKind==GoAppUseKind.CgosClient && _session.CgosConnectionFlowKind==CgosConnectionFlowKind.ProfileSelection)
            OpenCgosGameServerSelector();
    }
}
