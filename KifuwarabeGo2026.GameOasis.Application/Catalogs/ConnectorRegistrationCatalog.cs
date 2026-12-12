namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

using global::GameOasis.Shared.GameRecords;

public sealed record ConnectorUpdateSource(string Repository, string TagPrefix, string PackageName);

public sealed record ConnectorRegistration(string Id, string DisplayName, string Protocol)
{
    public string Version { get; init; } = "1.0.0";
    public string Transport { get; init; } = "game-oasis.cgos-stdio.v1";
    public string ExecutablePath { get; init; } = "";
    public string ManifestPath { get; init; } = "";
    public ConnectorUpdateSource? UpdateSource { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GameRecordFolderSource? GameRecordFolders { get; init; }
    public string? GameRecordFolderKey { get; init; }
}

public interface IConnectorRegistrationStore
{
    // null means first use; an empty list means the user removed every registration.
    IReadOnlyList<ConnectorRegistration>? Load();
    void Save(IReadOnlyList<ConnectorRegistration> registrations);
}

/// <summary>Installed connector registrations, independent of server profiles and credentials.</summary>
public sealed class ConnectorRegistrationCatalog
{
    public const string CgosId = "io.github.muzudho.gameoasis.connectors.cgos";
    public static ConnectorRegistration BundledCgos { get; } = new(CgosId, "CGOS コネクター", "CGOS");
    private readonly IConnectorRegistrationStore _store;
    public IReadOnlyList<ConnectorRegistration> Registrations { get; private set; }
    public ConnectorRegistration? Cgos => Registrations.FirstOrDefault(item => item.Protocol == "CGOS" && item.Transport == "game-oasis.cgos-stdio.v1");
    public bool IsCgosRegistered => Cgos is not null;

    public void Register(ConnectorRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        if (string.IsNullOrWhiteSpace(registration.Id) || string.IsNullOrWhiteSpace(registration.DisplayName))
            throw new ArgumentException("Connector ID and name are required.");
        var exists = Registrations.Any(item => item.Id == registration.Id);
        Commit(exists ? Registrations.Select(item => item.Id == registration.Id ? registration : item).ToArray()
            : Registrations.Append(registration).ToArray());
    }

    public ConnectorRegistrationCatalog(IConnectorRegistrationStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        var loaded = store.Load();
        Registrations = Array.AsReadOnly((loaded ?? [BundledCgos]).ToArray());
        if (loaded is null) store.Save(Registrations);
    }

    public void AddBundledCgos()
    {
        if (IsCgosRegistered) return;
        Commit(Registrations.Append(BundledCgos).ToArray());
    }

    public void Remove(string id)
    {
        if (!Registrations.Any(item => item.Id == id)) return;
        Commit(Registrations.Where(item => item.Id != id).ToArray());
    }

    private void Commit(ConnectorRegistration[] registrations)
    {
        _store.Save(registrations); // Keep in-memory state unchanged if saving fails.
        Registrations = Array.AsReadOnly(registrations);
    }
}
