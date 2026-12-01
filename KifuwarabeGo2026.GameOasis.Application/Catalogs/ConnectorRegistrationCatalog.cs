namespace KifuwarabeGo2026.GameOasis.Application.Catalogs;

public sealed record ConnectorRegistration(string Id, string DisplayName, string Protocol);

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
    public bool IsCgosRegistered => Registrations.Any(item => item.Id == CgosId);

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
