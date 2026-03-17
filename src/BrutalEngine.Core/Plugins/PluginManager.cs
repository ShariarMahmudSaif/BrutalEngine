// ▮ BRUTAL ENGINE — Plugin Sandbox (Manifest-based, Local-only)
// Copyright (c) 2026 IGNACIO. MIT License.

using System.Text.Json;

namespace BrutalEngine.Core.Plugins;

public enum PluginStatus
{
    Disabled,
    Enabled,
    Error,
    Loading
}

/// <summary>
/// Plugin manifest (plugin.json) parsed from the plugin directory.
/// </summary>
public sealed class PluginManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string EntryPoint { get; set; } = "main.js"; // Local JS file
    public string[] Permissions { get; set; } = []; // e.g. "canvas.read", "canvas.write", "layers.modify"
    public string? Icon { get; set; }
    public string? Category { get; set; }
    public string[] Tags { get; set; } = [];
}

/// <summary>
/// A loaded plugin instance.
/// </summary>
public sealed class Plugin
{
    public PluginManifest Manifest { get; set; } = new();
    public PluginStatus Status { get; set; } = PluginStatus.Disabled;
    public string DirectoryPath { get; set; } = "";
    public string? ErrorMessage { get; set; }
    public DateTime LoadedUtc { get; set; }
}

/// <summary>
/// Plugin sandbox manager — discovers, loads, validates, and manages local-only plugins.
/// No cloud calls. No remote code execution.
/// </summary>
public sealed class PluginManager
{
    private readonly List<Plugin> _plugins = [];
    private readonly string _pluginsDir;
    private readonly HashSet<string> _allowedPermissions =
    [
        "canvas.read", "canvas.write",
        "layers.read", "layers.modify",
        "filters.apply", "filters.register",
        "ui.panel", "ui.menu",
        "export.read", "export.write",
        "history.read",
    ];

    public IReadOnlyList<Plugin> Plugins => _plugins.AsReadOnly();

    public event Action<Plugin>? PluginLoaded;
    public event Action<Plugin, string>? PluginError;

    public PluginManager(string pluginsDir)
    {
        _pluginsDir = pluginsDir;
        Directory.CreateDirectory(pluginsDir);
    }

    /// <summary>
    /// Discover all plugins in the plugins directory.
    /// Each subdirectory with a plugin.json is a plugin.
    /// </summary>
    public void DiscoverPlugins()
    {
        _plugins.Clear();
        if (!Directory.Exists(_pluginsDir)) return;

        foreach (var dir in Directory.GetDirectories(_pluginsDir))
        {
            var manifestPath = Path.Combine(dir, "plugin.json");
            if (!File.Exists(manifestPath)) continue;

            try
            {
                var json = File.ReadAllText(manifestPath);
                var manifest = JsonSerializer.Deserialize<PluginManifest>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (manifest is null) continue;

                // Security: Validate permissions
                var invalidPerms = manifest.Permissions.Where(p => !_allowedPermissions.Contains(p)).ToArray();
                if (invalidPerms.Length > 0)
                {
                    var plugin = new Plugin
                    {
                        Manifest = manifest,
                        DirectoryPath = dir,
                        Status = PluginStatus.Error,
                        ErrorMessage = $"Disallowed permissions: {string.Join(", ", invalidPerms)}",
                    };
                    _plugins.Add(plugin);
                    PluginError?.Invoke(plugin, plugin.ErrorMessage);
                    continue;
                }

                // Validate entry point exists
                var entryPath = Path.Combine(dir, manifest.EntryPoint);
                if (!File.Exists(entryPath))
                {
                    var plugin = new Plugin
                    {
                        Manifest = manifest,
                        DirectoryPath = dir,
                        Status = PluginStatus.Error,
                        ErrorMessage = $"Entry point not found: {manifest.EntryPoint}",
                    };
                    _plugins.Add(plugin);
                    continue;
                }

                _plugins.Add(new Plugin
                {
                    Manifest = manifest,
                    DirectoryPath = dir,
                    Status = PluginStatus.Disabled,
                });
            }
            catch (Exception ex)
            {
                _plugins.Add(new Plugin
                {
                    Manifest = new PluginManifest { Name = Path.GetFileName(dir) },
                    DirectoryPath = dir,
                    Status = PluginStatus.Error,
                    ErrorMessage = ex.Message,
                });
            }
        }
    }

    /// <summary>
    /// Enable a plugin (marks it active — actual JS execution would use a JS runtime).
    /// </summary>
    public bool EnablePlugin(string pluginId)
    {
        var plugin = _plugins.FirstOrDefault(p => p.Manifest.Id == pluginId);
        if (plugin is null || plugin.Status == PluginStatus.Error) return false;

        plugin.Status = PluginStatus.Enabled;
        plugin.LoadedUtc = DateTime.UtcNow;
        PluginLoaded?.Invoke(plugin);
        return true;
    }

    public void DisablePlugin(string pluginId)
    {
        var plugin = _plugins.FirstOrDefault(p => p.Manifest.Id == pluginId);
        if (plugin is not null)
            plugin.Status = PluginStatus.Disabled;
    }

    public IEnumerable<Plugin> GetEnabled() => _plugins.Where(p => p.Status == PluginStatus.Enabled);
    public IEnumerable<Plugin> GetByCategory(string category) =>
        _plugins.Where(p => p.Manifest.Category?.Equals(category, StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>
    /// Install a plugin from a directory (copies to plugins folder).
    /// </summary>
    public bool InstallFromDirectory(string sourceDir)
    {
        var manifestPath = Path.Combine(sourceDir, "plugin.json");
        if (!File.Exists(manifestPath)) return false;

        var dirName = Path.GetFileName(sourceDir);
        var destDir = Path.Combine(_pluginsDir, dirName);
        if (Directory.Exists(destDir)) return false; // Already installed

        CopyDirectory(sourceDir, destDir);
        DiscoverPlugins(); // Re-scan
        return true;
    }

    public void UninstallPlugin(string pluginId)
    {
        var plugin = _plugins.FirstOrDefault(p => p.Manifest.Id == pluginId);
        if (plugin is null) return;

        plugin.Status = PluginStatus.Disabled;
        if (Directory.Exists(plugin.DirectoryPath))
            Directory.Delete(plugin.DirectoryPath, true);
        _plugins.Remove(plugin);
    }

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));
        foreach (var dir in Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)));
    }
}
