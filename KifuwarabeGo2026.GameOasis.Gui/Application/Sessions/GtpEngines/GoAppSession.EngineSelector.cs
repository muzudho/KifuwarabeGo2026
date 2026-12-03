namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System.Collections.Generic;
using System.Linq;
using global::GameOasis.Shared.EngineSelector;
using global::GameOasis.Shared.UniversalForms;

public sealed partial class GoAppSession
{
    private readonly EngineSelectorSession _engineSelector = new();
    private static readonly FormDefinition RegistrationProperties = EngineSelectorForms.Properties();
    private static readonly FormDefinition GoProperties = EngineSelectorForms.Properties([new FormField("app", "APP", "string", ReadOnly: true)]);

    /// <summary>Adapter only: game/protocol knowledge stays outside the shared selector.</summary>
    public EngineSelectorSession GetEngineSelector()
    {
        _engineSelector.IsLoading = IsGtpEngineCompatibilityLoading;
        _engineSelector.IsManagement = IsGtpEngineManagement;
        _engineSelector.CanManage = EngineSelectionPurpose != GtpEngineSelectionPurpose.PlayerEdit;
        _engineSelector.CanDelete = CanDeleteSelectedGtpEngine;
        _engineSelector.CanOpenSettings = CanOpenLobbyEngineSettings;
        _engineSelector.InspectUnavailable = IsGtpEngineSelectionForAppProvider || IsProtocolNeutralEngineSelection;
        _engineSelector.InUseIndex = IsGtpEngineManagement ? -1 : SelectedGtpEngineIndex;
        _engineSelector.Title = IsProtocolNeutralEngineSelection ? "ENGINE PROFILES" : "SELECT ENGINE (GTP)";
        _engineSelector.CancelLabel = IsGtpEngineSelectionForAppProvider || IsGtpEngineManagement ? "CLOSE" : "CANCEL";
        _engineSelector.EmptyMessage = IsGtpEngineManagement ? "NO ENGINE PROFILE - ADD ONE BELOW." : "NO ENGINE PROFILE - Register an engine from TITLE > ENGINE PROFILES.";
        var properties = IsProtocolNeutralEngineSelection ? RegistrationProperties : GoProperties;
        _engineSelector.Synchronize(_gtpEngineProfiles.Select((profile, index) =>
        {
            var compatibility = GetGtpEngineAppCompatibility(index);
            return new EngineSelectorEntry(profile.Id, profile.DisplayName, compatibility.Message,
                IsProtocolNeutralEngineSelection || compatibility.CanSelect, properties, new Dictionary<string, string>
                {
                    ["DisplayName"] = profile.DisplayName,
                    ["ExecutablePath"] = profile.ExecutablePath,
                    ["WorkingDirectory"] = profile.WorkingDirectoryModel.DisplayValue,
                    ["Arguments"] = profile.Arguments,
                    ["app"] = compatibility.Message
                });
        }), GtpEngineDialogSelectionIndex, GtpEngineSelectionPageIndex);
        return _engineSelector;
    }
}
