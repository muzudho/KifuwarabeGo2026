namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.TournamentRules;
using global::GameOasis.Shared.UniversalForms;
using global::GameOasis.Shared.Gui.TournamentRules;
using OasisGo.TournamentRules;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework;

internal static class TournamentRuleChecks
{
    public static void Run()
    {
        var old=JsonSerializer.Deserialize<TournamentRules>("""{"Id":"kept-id","DisplayName":"Existing Go","Rule":"Chinese","BoardSize":13,"Komi":-0.5,"MainTimeMinutes":125,"MainTimeSeconds":7,"MoveLimit":512}""")!;
        Require(old.MainTime==TimeSpan.FromSeconds(7507),"legacy minutes/seconds");
        var modern=JsonSerializer.Serialize(old);
        Require(modern.Contains("TimeControl") && !modern.Contains("MainTimeMinutes"),"existing JSON output format preserved");
        var saved=new List<TournamentRules>{old};var saves=0;
        var catalog=new GoTournamentRuleCatalog(()=>saved,rows=>{saved=rows.ToList();saves++;},"fixture.json");
        var state=new TournamentRuleSession(catalog,old.Id);
        Require(state.Selected?.Id==old.Id && GoTournamentRuleCatalog.FromEntry(state.Selected!).MainTime==old.MainTime,"stable identity and time mapping");
        var controller=new TournamentRuleController(state);TournamentRuleEntry? accepted=null;
        controller.Accepted+=entry=>accepted=entry;
        controller.Execute(TournamentRuleCommand.Accept);
        Require(accepted?.Id==old.Id && saves==0,"selection returns data without persistence");
        controller.Execute(TournamentRuleCommand.Edit);
        Set(state,"Komi","0.25");
        Reject(()=>controller.Execute(TournamentRuleCommand.Save),"Go domain validation");
        Require(state.IsEditing && saves==0,"invalid draft leaves persistent settings intact");
        Set(state,"Komi","-6.5");Set(state,"MainTimeHours","999");Set(state,"MainTimeMinutes","59");Set(state,"MainTimeSeconds","59");
        controller.Execute(TournamentRuleCommand.Save);
        Require(saved[0].Id==old.Id && saved[0].Komi==-6.5m && saved[0].MainTime.TotalSeconds==3599999,"edit preserves IDs and handles maximum legacy clock");
        controller.Execute(TournamentRuleCommand.Duplicate);controller.Execute(TournamentRuleCommand.Save);
        Require(saved.Count==2 && saved.Select(r=>r.Id).Distinct().Count()==2 && saved[1].DisplayName.EndsWith(" Copy"),"duplicate gets fresh ID");
        controller.Execute(TournamentRuleCommand.Order);controller.Execute(TournamentRuleCommand.Up);controller.Execute(TournamentRuleCommand.Discard);
        Require(saved[0].Id==old.Id && !state.IsOrdering,"cancel ordering is transactional");
        controller.Execute(TournamentRuleCommand.Order);controller.Execute(TournamentRuleCommand.Up);controller.Execute(TournamentRuleCommand.Save);
        Require(saved[1].Id==old.Id,"save ordering persists");
        controller.Execute(TournamentRuleCommand.Delete);controller.Execute(TournamentRuleCommand.ConfirmDelete);
        Require(saved.Count==1 && saved[0].Id==old.Id,"delete selected item");
        controller.Execute(TournamentRuleCommand.Delete);controller.Execute(TournamentRuleCommand.ConfirmDelete);
        Require(saved.Count==1,"last Go rule protected");
        state.IsReadOnly=true;Reject(()=>state.BeginEdit(),"read-only mutation blocked");state.IsReadOnly=false;
        controller.Execute(TournamentRuleCommand.Edit);Set(state,"DisplayName","Unsaved");
        state.Discard();Require(saved[0].DisplayName=="Existing Go","discard leaves saved rule intact");
        state.BeginEdit();Set(state,"DisplayName","Changed here");saved[0]=saved[0].Clone();saved[0].DisplayName="Changed elsewhere";
        Reject(()=>state.SaveEdit(),"concurrent update conflict");Require(saved[0].DisplayName=="Changed elsewhere","conflict cannot overwrite newer data");
        var goBack=JsonSerializer.Deserialize<TournamentRules>(JsonSerializer.Serialize(saved[0]))!;
        Require(goBack.Rule==GoRuleKind.Chinese && goBack.BoardSize==13 && goBack.Komi==-6.5m,"Go JSON round-trip");

        // A second game supplies only its definition and catalog. Shared code knows no Go fields.
        var shogi=new FixtureCatalog();var generic=new TournamentRuleSession(shogi);
        var ui=new TournamentRuleController(generic);ui.Execute(TournamentRuleCommand.Add);
        Set(generic,"DisplayName","Shogi quick match");Set(generic,"ByoyomiSeconds","10");ui.Execute(TournamentRuleCommand.Save);
        Require(shogi.Rows.Single().Values["ByoyomiSeconds"]=="10" && !generic.Catalog.Definition.Properties.Fields.Any(f=>f.Id=="Komi"),"new game uses same editor without Go fields");
        for(var i=0;i<7;i++){generic.BeginEdit(add:true);Set(generic,"DisplayName","Rule "+i);generic.SaveEdit();}
        Require(generic.Page==1 && generic.PageCount==2,"six-row list paging");
        var closed=false;ui.Closed+=()=>closed=true;
        ui.UpdateKeyboard(new KeyboardState(Keys.Escape),new GameTime(),new FixtureClipboard(),true);
        Require(closed,"Escape closes reusable selector");
        var form=TournamentRuleDefinition.Parse(shogi.Definition.ToJson());Require(form.Properties.Fields.Count==2,"definition JSON round-trip");
        Require(TournamentRuleScreen.Panel.Contains(TournamentRuleScreen.Row(5)) && TournamentRuleScreen.Row(0).Bottom<TournamentRuleScreen.Row(1).Top,"legacy six-row geometry fits panel");
        Console.WriteLine("PASS: shared tournament selection/edit/duplicate/order/delete, cross-game forms, legacy Go JSON/time/IDs, domain validation and save conflicts");
    }
    private static void Set(TournamentRuleSession state,string id,string value){var i=state.Draft!.Definition.Fields.ToList().FindIndex(f=>f.Id==id);state.Draft.Values[i]=value;}
    private static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    private static void Reject(Action action,string message){try{action();}catch(Exception e) when(e is InvalidOperationException or FormatException){return;}throw new Exception("Expected rejection: "+message);}
    private sealed class FixtureCatalog:ITournamentRuleCatalog
    {
        public List<TournamentRuleEntry> Rows=new();
        public TournamentRuleDefinition Definition {get;}=new("SHOGI RULES",new(1,"fixture.shogi",[new("DisplayName","NAME","string",Required:true),new("ByoyomiSeconds","BYOYOMI","integer","10",0,60,Required:true)]));
        public string StoragePath=>"";
        public IReadOnlyList<TournamentRuleEntry> Load()=>Rows.ToArray();
        public TournamentRuleEntry Create()=>new(Guid.NewGuid().ToString("N"),new Dictionary<string,string>{{"DisplayName","New"},{"ByoyomiSeconds","10"}});
        public void Save(IReadOnlyList<TournamentRuleEntry> entries)=>Rows=entries.ToList();
    }
    private sealed class FixtureClipboard:StationeryUI.Platform.IClipboardService
    {
        public bool TryGetText(out string text){text="";return false;}
        public bool TrySetText(string value)=>true;
    }
}
