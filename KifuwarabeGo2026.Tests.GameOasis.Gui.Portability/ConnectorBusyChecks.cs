namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.Threading.Tasks;
using KifuwarabeGo2026.GameOasis.Application.Connections;

internal static class ConnectorBusyChecks
{
    public static async Task Run()
    {
        using var registry=new RemoteConnectionRegistry();
        var ownership=new ConnectorConnectionState(registry);
        var primary=true;var practice=false;var external=false;
        var stopGate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        registry.Register("primary",()=>new(primary,RemoteConnectionPhase.Waiting,"fixture"),()=>Task.CompletedTask,()=>{});
        registry.Register("practice",()=>new(practice,RemoteConnectionPhase.Waiting,"fixture"),()=>Task.CompletedTask,()=>{});
        registry.Register("external",()=>new(external,RemoteConnectionPhase.Waiting,"fixture"),async()=>{external=false;await stopGate.Task;},()=>{});
        ownership.Bind("go","primary");ownership.Bind("go","practice");ownership.Bind("other","external");
        Require(ownership.IsBusy("go") && !ownership.IsBusy("other"),"an active connector does not block another stopped connector, even before a session is listed");
        practice=true;primary=false;
        Require(ownership.IsBusy("go"),"any slot owned by the selected connector protects it");
        external=true;
        Require(ownership.IsBusy("other"),"the selected external connector is protected while running");
        var run=registry.Started("external",new("fixture","fixture","fixture","fixture"));
        var stop=registry.StopAsync("external",run);
        Require(!external && ownership.IsBusy("other"),"pending stop protects the connector even after its running flag clears");
        stopGate.SetResult();Require(await stop,"stop succeeds");
        Require(!ownership.IsBusy("other") && ownership.IsBusy("go"),"after external stop its updates are allowed while the other connector stays connected");
        external=true;
        Require(ownership.IsBusy("other"),"recheck at update completion detects a restarted target");
        practice=false;
        Require(!ownership.IsBusy("go") && ownership.IsBusy("other"),"reverse selection also ignores unrelated connections");
        Require(!ownership.IsBusy("new-connector"),"new connector registration is not blocked by another connector");
        try{ownership.Bind("other","primary");throw new Exception("Ownership reassignment accepted");}catch(ArgumentException){}
        Console.WriteLine("PASS: per-connector busy state, multiple slots, stop in progress, target restart and unrelated connections");
    }
    private static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
}
