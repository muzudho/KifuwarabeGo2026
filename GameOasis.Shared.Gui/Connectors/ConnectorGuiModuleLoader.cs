namespace GameOasis.Shared.Gui.Connectors;

using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

/// <summary>Loads explicitly registered, trusted package code. This is not a sandbox.</summary>
public static class ConnectorGuiModuleLoader
{
    public static IConnectorGuiModule? Load(string manifestPath) => LoadOwned(manifestPath)?.Module;

    public static LoadedConnectorGuiModule? LoadOwned(string manifestPath, IReadOnlySet<string>? additionalSharedAssemblies = null)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(manifestPath));
        if (!json.RootElement.TryGetProperty("guiModule", out var gui)) return null;
        if (gui.GetProperty("apiVersion").GetInt32() != 1) throw new InvalidDataException("Unsupported connector GUI API version.");
        var filename = gui.GetProperty("assembly").GetString() ?? "";
        if (filename.Length == 0 || Path.GetFileName(filename) != filename || filename.IndexOfAny(['/', '\\', ':']) >= 0 || !filename.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("GUI assembly must be a DLL beside connector.json.");
        var root = Path.GetDirectoryName(Path.GetFullPath(manifestPath))!;
        var path = Path.Combine(root, filename);
        var typeName = gui.GetProperty("type").GetString() ?? throw new InvalidDataException("GUI type is required.");
        var context = new ModuleLoadContext(root, additionalSharedAssemblies);
        try
        {
            var type = context.LoadFile(path).GetType(typeName, throwOnError: true)!;
            if (!typeof(IConnectorGuiModule).IsAssignableFrom(type) || type.IsAbstract || type.GetConstructor(Type.EmptyTypes) is null)
                throw new InvalidDataException("GUI entry point must implement IConnectorGuiModule.");
            return new LoadedConnectorGuiModule((IConnectorGuiModule)Activator.CreateInstance(type)!, context);
        }
        catch
        {
            context.Unload();
            throw;
        }
    }

    private sealed class ModuleLoadContext(string root, IReadOnlySet<string>? additionalSharedAssemblies) : AssemblyLoadContext(isCollectible: true)
    {
        // Avoid holding open package DLLs, including when re-registering the same folder.
        public Assembly LoadFile(string path)
        {
            using var stream = File.OpenRead(path);
            return LoadFromStream(stream);
        }

        protected override Assembly? Load(AssemblyName name)
        {
            // One copy of the platform contracts, framework and drawing types must be shared.
            if (name.Name is { } shared && (additionalSharedAssemblies?.Contains(shared) == true || shared.StartsWith("GameOasis.", StringComparison.Ordinal) ||
                shared.StartsWith("KifuwarabeGo2026.", StringComparison.Ordinal) || shared.StartsWith("StationeryUI", StringComparison.Ordinal) ||
                shared.StartsWith("MonoGame", StringComparison.Ordinal)))
                return Default.LoadFromAssemblyName(name);
            var path = Path.Combine(root, name.Name + ".dll");
            return File.Exists(path) ? LoadFile(path) : null;
        }
    }
}

public sealed class LoadedConnectorGuiModule : IDisposable
{
    private IConnectorGuiModule? _module;
    private AssemblyLoadContext? _context;

    internal LoadedConnectorGuiModule(IConnectorGuiModule module, AssemblyLoadContext context)
        => (_module, _context) = (module, context);

    public IConnectorGuiModule Module => _module ?? throw new ObjectDisposedException(nameof(LoadedConnectorGuiModule));

    public void Dispose()
    {
        var context = _context;
        _context = null;
        var module = _module;
        _module = null;
        try { (module as IDisposable)?.Dispose(); }
        finally { context?.Unload(); }
    }
}
