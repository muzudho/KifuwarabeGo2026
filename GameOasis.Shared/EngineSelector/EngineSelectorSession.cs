namespace GameOasis.Shared.EngineSelector;

using GameOasis.Shared.UniversalForms;

/// <summary>A host-owned engine registration projected into a protocol-neutral selector.</summary>
public sealed record EngineSelectorEntry(string Id, string DisplayName, string Status,
    bool CanSelect, FormDefinition Properties, IReadOnlyDictionary<string, string> Values);

public enum EngineSelectorCommand
{
    None, Cancel, Use, Add, Edit, Duplicate, Delete, Order, Settings,
    Previous, Next, PreviousProperties, NextProperties, CheckProtocol
}

/// <summary>No engine processes, storage, game rules or protocol negotiation live here.</summary>
public sealed class EngineSelectorSession
{
    public const int PageSize = 6;
    public const int PropertiesPageSize = 6;
    public IReadOnlyList<EngineSelectorEntry> Entries { get; private set; } = [];
    public int SelectedIndex { get; private set; } = -1;
    public int Page { get; private set; }
    public int PropertiesPage { get; private set; }
    public int InUseIndex { get; set; } = -1;
    public bool IsLoading { get; set; }
    public bool IsManagement { get; set; }
    public bool CanManage { get; set; } = true;
    public bool CanDelete { get; set; }
    public bool CanOpenSettings { get; set; }
    public bool CanCheckProtocol { get; set; }
    public bool InspectUnavailable { get; set; }
    public string Title { get; set; } = "SELECT ENGINE";
    public string CancelLabel { get; set; } = "CANCEL";
    public string EmptyMessage { get; set; } = "NO ENGINE PROFILE";
    public string StatusMessage { get; set; } = "";
    public EngineSelectorEntry? Selected => SelectedIndex >= 0 && SelectedIndex < Entries.Count ? Entries[SelectedIndex] : null;
    public int PageCount => Math.Max(1, (Entries.Count + PageSize - 1) / PageSize);
    public int PropertiesPageCount => Math.Max(1, ((Selected?.Properties.Fields.Count ?? 0) + PropertiesPageSize - 1) / PropertiesPageSize);
    public bool CanUse => !IsLoading && !IsManagement && Selected?.CanSelect == true;

    /// <summary>Refresh the host projection without losing the selected engine's property page.</summary>
    public void Synchronize(IEnumerable<EngineSelectorEntry> entries, int selectedIndex, int page)
    {
        var previousId = Selected?.Id;
        var next = entries.ToArray();
        if (next.Any(entry => string.IsNullOrWhiteSpace(entry.Id)) || next.Select(entry => entry.Id).Distinct(StringComparer.Ordinal).Count() != next.Length)
            throw new ArgumentException("Engine IDs must be nonempty and unique.", nameof(entries));
        Entries = next;
        SelectedIndex = selectedIndex >= 0 && selectedIndex < next.Length ? selectedIndex : -1;
        Page = Math.Clamp(page, 0, PageCount - 1);
        PropertiesPage = previousId == Selected?.Id ? Math.Clamp(PropertiesPage, 0, PropertiesPageCount - 1) : 0;
    }

    public bool Inspect(int index)
    {
        if (IsLoading || index < 0 || index >= Entries.Count || (!InspectUnavailable && !Entries[index].CanSelect)) return false;
        if (SelectedIndex != index) PropertiesPage = 0;
        SelectedIndex = index;
        return true;
    }

    public void MovePage(int step) { if (!IsLoading) Page = (int)Math.Clamp((long)Page + step, 0, PageCount - 1); }
    public void MovePropertiesPage(int step) { if (!IsLoading) PropertiesPage = (int)Math.Clamp((long)PropertiesPage + step, 0, PropertiesPageCount - 1); }

    public bool IsEnabled(EngineSelectorCommand command) => command switch
    {
        EngineSelectorCommand.Cancel => true,
        EngineSelectorCommand.Use => CanUse,
        EngineSelectorCommand.Add => !IsLoading && CanManage,
        EngineSelectorCommand.Edit or EngineSelectorCommand.Duplicate => !IsLoading && CanManage && Selected is not null,
        EngineSelectorCommand.Delete => !IsLoading && CanManage && CanDelete && Selected is not null,
        EngineSelectorCommand.Order => !IsLoading && CanManage && Entries.Count > 1,
        EngineSelectorCommand.Settings => !IsLoading && CanOpenSettings && Selected is not null,
        EngineSelectorCommand.CheckProtocol => !IsLoading && CanCheckProtocol && Selected?.CanSelect == true,
        EngineSelectorCommand.Previous => !IsLoading && Page > 0,
        EngineSelectorCommand.Next => !IsLoading && Page < PageCount - 1,
        EngineSelectorCommand.PreviousProperties => !IsLoading && PropertiesPage > 0,
        EngineSelectorCommand.NextProperties => !IsLoading && PropertiesPage < PropertiesPageCount - 1,
        _ => false
    };
}
