namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.LobbyGui.Application;
using StationeryUI.Platform;
using KifuwarabeGo2026.GameOasis.Gui.Application;

public partial class Game1
{
    private static LocalApplicationCatalog LocalApplications=>new(Path.Combine(LobbyDataDirectory.Root,"local-applications.local.json"));
    private readonly Dictionary<string,(Process Process,string Request)> _localApplicationProcesses=new(StringComparer.Ordinal);
    private IEnumerable<LobbyHomeItem> LocalApplicationMenu()
    {
        var result=new List<LobbyHomeItem>();
        try{result.AddRange(LocalApplications.Load().Select(app=>new LobbyHomeItem(LobbyHomeTarget.LocalApplication,app.Title,app.Caption,LobbyHomeAccent.Formal,app.Id)));}
        catch(Exception error)when(error is not OutOfMemoryException){GuiOperationLog.App("Local application catalog load failed",error.Message);}
        result.Add(new(LobbyHomeTarget.RegisterLocalApplication,"ローカルアプリ登録","外部プレイルームの local-app.json を登録",LobbyHomeAccent.Platform));return result;
    }
    private void RegisterLocalApplication()
    {
        var path=_fileDialogService.OpenFile(new OpenFileDialogOptions{Title="Register local application manifest",Filters=[new FileDialogFilter("Local application definition",["local-app.json"])],CheckFileExists=true});
        if(path is null)return;
        try{var entry=LocalApplications.Register(path);RefreshConnectorRegistration();GuiOperationLog.User("Registered local application",entry.Id);}
        catch(Exception error)when(error is not OutOfMemoryException){ShowMessage(error.Message,"ローカルアプリ登録");}
    }
    private void OpenLocalApplication(string id)
    {
        string? requestPath=null;
        try
        {
            if(_localApplicationProcesses.TryGetValue(id,out var old))
            {
                if(!old.Process.HasExited){ShowMessage("このアプリは既に起動しています。アプリのウィンドウで操作してください。","ローカルアプリ");return;}
                old.Process.Dispose();if(File.Exists(old.Request))File.Delete(old.Request);_localApplicationProcesses.Remove(id);
            }
            var registration=LocalApplications.Load().First(r=>r.Id==id);var manifest=LocalApplicationManifest.Read(registration.ManifestPath);
            if(manifest.Id!=registration.Id)throw new InvalidDataException("アプリ定義の ID が変わっています。再登録してください。");
            var requestId=Guid.NewGuid().ToString("N");
            var engines=_session.GtpEngineProfiles.Select(e=>new LocalApplicationEngine(e.Id,e.DisplayName,Path.GetFullPath(e.ExecutablePath,AppContext.BaseDirectory),e.Arguments,string.IsNullOrWhiteSpace(e.WorkingDirectoryStr)?Path.GetDirectoryName(Path.GetFullPath(e.ExecutablePath,AppContext.BaseDirectory)):Path.GetFullPath(e.WorkingDirectoryStr,AppContext.BaseDirectory),e.ToRegistration().GetConfirmedProtocols())).ToArray();
            var entries=_session.EntryProfiles.Where(e=>e.Kind==EntryProfileKind.Computer).Select(e=>new LocalApplicationEntry(e.Id,e.DisplayName,e.EngineProfileId,new Dictionary<string,string>(e.EngineOptionOverrides))).ToArray();
            var request=new LocalApplicationRequest(1,requestId,engines,entries);
            var directory=Path.Combine(LobbyDataDirectory.Root,"LocalApplications","Sessions",LobbyDataDirectory.InstanceId);Directory.CreateDirectory(directory);
            requestPath=Path.Combine(directory,requestId+".local.json");File.WriteAllText(requestPath,JsonSerializer.Serialize(request,LocalApplicationRequest.Json));
            var process=Process.Start(manifest.StartInfo(registration.ManifestPath,requestPath))??throw new IOException("アプリを起動できませんでした。");
            _localApplicationProcesses[id]=(process,requestPath);requestPath=null;
            GuiOperationLog.User("Started local application",id);
        }
        catch(Exception error)when(error is not OutOfMemoryException)
        {if(requestPath is not null && File.Exists(requestPath))File.Delete(requestPath);ShowMessage(error.Message,"ローカルアプリ起動");}
    }
    private void DisposeLocalApplicationHandles()
    {
        // Closing the lobby leaves the independent play-room running.
        foreach(var pair in _localApplicationProcesses.Values)
        {if(pair.Process.HasExited && File.Exists(pair.Request))File.Delete(pair.Request);pair.Process.Dispose();}
        _localApplicationProcesses.Clear();
    }
}
