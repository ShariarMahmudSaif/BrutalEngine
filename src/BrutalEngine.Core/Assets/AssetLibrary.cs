// ▮ BRUTAL ENGINE — Component & Asset Library
// Copyright (c) 2026 IGNACIO. MIT License.

using SkiaSharp;

namespace BrutalEngine.Core.Assets;

public enum AssetType
{
    Icon,
    Image,
    Component,
    TextStyle,
    ColorPalette,
    VectorShape
}

/// <summary>
/// Reusable asset stored in the local asset library.
/// </summary>
public sealed class Asset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Asset";
    public AssetType Type { get; set; }
    public string? Category { get; set; }
    public string[] Tags { get; set; } = [];
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public byte[]? Data { get; set; }
    public string? JsonDefinition { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
}

/// <summary>
/// Reusable component with local overrides and nesting support.
/// Instance of a component can override properties while keeping link to parent.
/// </summary>
public sealed class Component
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Component";
    public string? ParentComponentId { get; set; } // For nesting
    public List<string> ChildLayerIds { get; set; } = [];
    public Dictionary<string, object?> DefaultProperties { get; set; } = [];
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// An instance of a component placed on the canvas.
/// Stores local overrides; non-overridden properties inherit from the component definition.
/// </summary>
public sealed class ComponentInstance
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string ComponentId { get; set; } = "";
    public Dictionary<string, object?> Overrides { get; set; } = [];
    public float X { get; set; }
    public float Y { get; set; }
    public float ScaleX { get; set; } = 1;
    public float ScaleY { get; set; } = 1;
}

/// <summary>
/// Local asset library with SQLite-backed persistence.
/// </summary>
public sealed class AssetLibrary
{
    private readonly List<Asset> _assets = [];
    private readonly List<Component> _components = [];
    private readonly List<ComponentInstance> _instances = [];

    public IReadOnlyList<Asset> Assets => _assets.AsReadOnly();
    public IReadOnlyList<Component> Components => _components.AsReadOnly();

    public Asset AddAsset(string name, AssetType type, byte[]? data = null, string? category = null)
    {
        var asset = new Asset { Name = name, Type = type, Data = data, Category = category };
        _assets.Add(asset);
        return asset;
    }

    public void RemoveAsset(string id) => _assets.RemoveAll(a => a.Id == id);

    public IEnumerable<Asset> Search(string query) =>
        _assets.Where(a =>
            a.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            a.Tags.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
            (a.Category?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));

    public IEnumerable<Asset> GetByType(AssetType type) => _assets.Where(a => a.Type == type);
    public IEnumerable<Asset> GetByCategory(string category) =>
        _assets.Where(a => a.Category?.Equals(category, StringComparison.OrdinalIgnoreCase) ?? false);

    // Component management
    public Component CreateComponent(string name, List<string> layerIds)
    {
        var comp = new Component { Name = name, ChildLayerIds = layerIds };
        _components.Add(comp);
        return comp;
    }

    public ComponentInstance InstantiateComponent(string componentId, float x, float y)
    {
        var instance = new ComponentInstance { ComponentId = componentId, X = x, Y = y };
        _instances.Add(instance);
        return instance;
    }

    /// <summary>
    /// Update all instances when the source component changes.
    /// Returns the IDs of affected instances.
    /// </summary>
    public List<string> PropagateComponentUpdate(string componentId)
    {
        return _instances
            .Where(i => i.ComponentId == componentId)
            .Select(i => i.Id)
            .ToList();
    }

    public void Clear()
    {
        _assets.Clear();
        _components.Clear();
        _instances.Clear();
    }
}
