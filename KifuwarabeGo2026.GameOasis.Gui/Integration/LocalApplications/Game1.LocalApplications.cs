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
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connections;

public partial class Game1
{
    private const string LocalLeagueId = "game-oasis.local-league";
    private static LocalApplicationCatalog LocalApplications=>new(Path.Combine(LobbyDataDirectory.Root,"local-applications.local.json"));
    private sealed record LocalApplicationProcess(string Id, string Title, Process Process, string Request, DateTime StartedAt);
    private readonly List<LocalApplicationProcess> _localApplicationProcesses = [];
    private LocalApplicationInstanceRow[] _localInstanceRows = [];
    private DateTime _localInstancesRefreshAt;
    private IEnumerable<LobbyHomeItem> LocalApplicationMenu()
    {
        var result=new List<LobbyHomeItem>();
        if(OperatingSystem.IsWindows()) result.Add(new(LobbyHomeTarget.LocalApplication,"ローカルリーグ","エントリーで総当たりリーグを作成",LobbyHomeAccent.Platform,LocalLeagueId));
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
            PruneLocalApplications();
            if (id != LocalLeagueId && _localApplicationProcesses.Any(instance => instance.Id == id))
            {
                ShowMessage("このアプリは既に起動しています。アプリのウィンドウで操作してください。", "ローカルアプリ");
                return;
            }
            var registration=id==LocalLeagueId?null:LocalApplications.Load().First(r=>r.Id==id);
            var manifest=registration is null?null:LocalApplicationManifest.Read(registration.ManifestPath);
            if(manifest is not null && manifest.Id!=registration!.Id)throw new InvalidDataException("アプリ定義の ID が変わっています。再登録してください。");
            var requestId=Guid.NewGuid().ToString("N");
            var engines=_session.GtpEngineProfiles.Select(e=>new LocalApplicationEngine(e.Id,e.DisplayName,Path.GetFullPath(e.ExecutablePath,AppContext.BaseDirectory),e.Arguments,string.IsNullOrWhiteSpace(e.WorkingDirectoryStr)?Path.GetDirectoryName(Path.GetFullPath(e.ExecutablePath,AppContext.BaseDirectory)):Path.GetFullPath(e.WorkingDirectoryStr,AppContext.BaseDirectory),e.ToRegistration().GetConfirmedProtocols())).ToArray();
            var entries=_session.EntryProfiles.Where(e=>e.Kind==EntryProfileKind.Computer).Select(e=>new LocalApplicationEntry(e.Id,e.DisplayName,e.EngineProfileId,new Dictionary<string,string>(e.EngineOptionOverrides))).ToArray();
            var request=new LocalApplicationRequest(1,requestId,engines,entries);
            var directory=Path.Combine(LobbyDataDirectory.Root,"LocalApplications","Sessions",LobbyDataDirectory.InstanceId);Directory.CreateDirectory(directory);
            requestPath=Path.Combine(directory,requestId+".local.json");File.WriteAllText(requestPath,JsonSerializer.Serialize(request,LocalApplicationRequest.Json));
            var start = manifest is null ? LeagueStartInfo(requestPath) : manifest.StartInfo(registration!.ManifestPath, requestPath);
            var process=Process.Start(start)??throw new IOException("アプリを起動できませんでした。");
            var launchedRequest = requestPath;
            _localApplicationProcesses.Add(new(id, manifest?.Title ?? "ローカルリーグ", process, launchedRequest, DateTime.Now));
            _localInstancesRefreshAt = DateTime.MinValue;
            process.Exited += (_, _) => DeleteLocalApplicationRequest(launchedRequest);
            requestPath = null;
            process.EnableRaisingEvents = true;
            GuiOperationLog.User("Started local application",id);
        }
        catch(Exception error)when(error is not OutOfMemoryException)
        {if(requestPath is not null && File.Exists(requestPath))File.Delete(requestPath);ShowMessage(error.Message,"ローカルアプリ起動");}
    }
    private static ProcessStartInfo LeagueStartInfo(string requestPath)
    {
        var executable = Environment.ProcessPath ?? throw new IOException("Game Oasis の実行ファイルが見つかりません。");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(System.Reflection.Assembly.GetEntryAssembly()!.Location);
        start.ArgumentList.Add("--local-league");
        start.ArgumentList.Add(requestPath);
        return start;
    }

    private LocalApplicationInstanceRow[] LocalApplicationInstances()
    {
        if (DateTime.UtcNow < _localInstancesRefreshAt) return _localInstanceRows;
        _localInstancesRefreshAt = DateTime.UtcNow.AddSeconds(1);
        PruneLocalApplications();
        _localInstanceRows = _localApplicationProcesses.Select(instance =>
        {
            string game = "";
            if (instance.Id == LocalLeagueId)
            {
                try { game = LocalLeague.Read<string>(LocalLeague.InstancePath(instance.Request)); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
            }
            return new LocalApplicationInstanceRow(instance.Title, game, instance.Process.Id, instance.StartedAt);
        }).ToArray();
        return _localInstanceRows;
    }

    private void PruneLocalApplications()
    {
        for (var i = _localApplicationProcesses.Count - 1; i >= 0; i--)
        {
            var instance = _localApplicationProcesses[i];
            if (!instance.Process.HasExited) continue;
            DeleteLocalApplicationRequest(instance.Request);
            instance.Process.Dispose();
            _localApplicationProcesses.RemoveAt(i);
        }
    }

    private static void DeleteLocalApplicationRequest(string request)
    {
        try
        {
            File.Delete(request);
            File.Delete(LocalLeague.InstancePath(request));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void DisposeLocalApplicationHandles()
    {
        // Closing the lobby leaves independent local applications running.
        PruneLocalApplications();
        foreach (var instance in _localApplicationProcesses) instance.Process.Dispose();
        _localApplicationProcesses.Clear();
    }
}
