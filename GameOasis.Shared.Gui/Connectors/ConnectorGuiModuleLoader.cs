namespace GameOasis.Shared.Gui.Connectors;

using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

/// <summary>Loads explicitly registered, trusted package code. This is not a sandbox.</summary>
public static class ConnectorGuiModuleLoader
{
    public static IConnectorGuiModule? Load(string manifestPath)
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
        var context = new ModuleLoadContext(root);
        var type = context.LoadFromAssemblyPath(path).GetType(typeName, throwOnError: true)!;
        if (!typeof(IConnectorGuiModule).IsAssignableFrom(type) || type.IsAbstract || type.GetConstructor(Type.EmptyTypes) is null)
            throw new InvalidDataException("GUI entry point must implement IConnectorGuiModule.");
        return (IConnectorGuiModule)Activator.CreateInstance(type)!;
    }

    private sealed class ModuleLoadContext(string root) : AssemblyLoadContext(isCollectible: false)
    {
        protected override Assembly? Load(AssemblyName name)
        {
            // One copy of the platform contracts, framework and drawing types must be shared.
            if (name.Name is { } shared && (shared.StartsWith("GameOasis.", StringComparison.Ordinal) ||
                shared.StartsWith("KifuwarabeGo2026.", StringComparison.Ordinal) || shared.StartsWith("StationeryUI", StringComparison.Ordinal) ||
                shared.StartsWith("MonoGame", StringComparison.Ordinal)))
                return Default.LoadFromAssemblyName(name);
            var path = Path.Combine(root, name.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
