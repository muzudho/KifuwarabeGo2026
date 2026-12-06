namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Threading.Tasks;
using global::GameOasis.Shared.EngineSelector;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.Reference.PlayDomain.Go;

public partial class Game1
{
    private sealed record CgosProtocolCheck(string EngineId, string Fingerprint, Task<EngineProtocolCheckResult> Task, Action? OnConfirmed);
    private CgosProtocolCheck? _cgosProtocolCheck;

    private void ToggleCgosPlayerConnectionProcess(GoStone stone)
    {
        if (CgosRuntime is not { } runtime) return;
        var engine = GetSelectedCgosEngine(stone);
        if (runtime.IsRunning(stone) || engine is null ||
            _session.GetCgosEnginePriority(engine, engine.GetLaunchConfiguration().GetFingerprint()) == 0)
        {
            runtime.Toggle(stone);
            return;
        }

        BeginCgosEngineProtocolCheck(engine, () =>
        {
            if (ReferenceEquals(CgosRuntime, runtime) && _session.UseKind == GoAppUseKind.CgosClient &&
                IsCgosConnectionWaitingScreen() && !_session.IsPlayerSelectionDialogOpen &&
                !runtime.IsRunning(stone) && GetSelectedCgosEngine(stone)?.Id == engine.Id)
                runtime.Toggle(stone);
        });
    }

    private GtpEngineProfile? GetSelectedCgosEngine(GoStone stone) =>
        stone == GoStone.Black
            ? _session.SelectedCgosBlackEntryProfile?.Kind == EntryProfileKind.Human ? null : _session.SelectedCgosBlackGtpEngineProfile
            : _session.SelectedCgosWhiteGtpEngineProfile;

    private void BeginCgosEngineProtocolCheck(GtpEngineProfile engine, Action? onConfirmed = null)
    {
        if (_cgosProtocolCheck is not null) return;
        var launch = engine.GetLaunchConfiguration();
        if (launch.GetFingerprint() is not { } fingerprint)
        {
            ShowMessage("実行ファイルが見つかりません。", "GTP プロトコル確認");
            return;
        }
        if (GtpEngineExecutableGuard.IsGuiApplication(engine))
        {
            _session.RecordCgosEngineProtocol(fingerprint, new(false, GtpEngineExecutableGuard.GuiSelectedMessage));
            ShowMessage(GtpEngineExecutableGuard.GuiSelectedMessage, "GTP プロトコル確認");
            return;
        }
        _session.IsCgosEngineProtocolChecking = true;
        _cgosProtocolCheck = new(engine.Id, fingerprint, Task.Run(() => CgosEngineProtocol.CheckAsync(launch)), onConfirmed);
    }

    private void CompleteCgosEngineProtocolCheck()
    {
        if (_cgosProtocolCheck is not { } check || !check.Task.IsCompleted) return;
        _cgosProtocolCheck = null;
        _session.IsCgosEngineProtocolChecking = false;
        if (!check.Task.IsCompletedSuccessfully)
        {
            _ = check.Task.Exception;
            ShowMessage("エンジンの確認を完了できませんでした。", "GTP プロトコル確認");
            return;
        }

        var result = check.Task.Result;
        _session.RecordCgosEngineProtocol(check.Fingerprint, result);
        if (result.Confirmed)
        {
            try
            {
                if (!RememberEngineProtocol(check.EngineId, CgosEngineProtocol.Id, check.Fingerprint))
                {
                    ShowMessage("起動条件が変わりました。もう一度確認してください。", "GTP プロトコル確認");
                    return;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                ShowMessage("GTP を確認しましたが、結果を保存できませんでした。", "GTP プロトコル確認");
                check.OnConfirmed?.Invoke();
                return;
            }
            if (check.OnConfirmed is { } start) { start(); return; }
        }
        ShowMessage(result.Confirmed ? "GTP の応答を確認しました。" : result.Message, "GTP プロトコル確認");
    }
}
