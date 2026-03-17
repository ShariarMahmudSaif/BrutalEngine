using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Win32;
using SkiaSharp;
using BrutalEngine.Core.Filters;
using BrutalEngine.Core.History;
using BrutalEngine.Core.Layers;
using BrutalEngine.Core.Metadata;
using BrutalEngine.Core.Models;
using BrutalEngine.Core.Canvas;
using BrutalEngine.Core.Persistence;
using BrutalEngine.Core.Pipeline;
using BrutalEngine.Core.Tools;
using BrutalEngine.Core.Input;
using BrutalEngine.Core.Styles;
using BrutalEngine.App.Themes;

namespace BrutalEngine.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ImagePipeline _pipeline = new();
    private readonly JsonSidecarManager _sidecarManager = new();
    private readonly UndoRedoStack _undoRedo = new();
    private readonly GpuRenderer _renderer = new();
    private MetadataDb? _db;

    // New systems
    private readonly LayerStack _layerStack = new();
    private readonly ActionHistory _actionHistory = new();
    private readonly ToolManager _toolManager = new();
    private readonly HotkeyManager _hotkeyManager = new();
    private readonly StyleRegistry _styleRegistry = new();
    private readonly GridSettings _gridSettings = new();
    private readonly RulerSettings _rulerSettings = new();
    private VersionHistory? _versionHistory;

    private ForensicImage? _currentImage;
    private SKBitmap? _currentBitmap;
    private string _statusText = "BRUTAL ENGINE // READY";
    private string _imageInfo = "";
    private bool? _integrityVerified;
    private string _selectedFilter = "";
    private string _hardwareInfo = "";
    private bool _isDarkTheme = true;
    private string _activeToolName = "Move";
    private Layer? _selectedLayer;
    private double _selectedLayerOpacity = 100;
    private int _selectedBlendModeIndex;

    // Selection & Crop state
    private SKRect? _selectionRect;
    private SKRect? _cropRect;
    private bool _isCropActive;
    private bool _isSelectionActive;

    public MainViewModel()
    {
        // Detect hardware
        HardwareInfo.Detect();
        _hardwareInfo = HardwareInfo.GetSummary();

        // Register all industrial filters
        foreach (var filter in IndustrialFilterBank.GetAll())
            _pipeline.RegisterFilter(filter);

        AvailableFilters = new ObservableCollection<string>(_pipeline.Filters.Keys.OrderBy(k => k));

        // Initialize encrypted DB
        var dbPath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BrutalEngine", "metadata.db");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dbPath)!);
        _db = new MetadataDb(dbPath);

        // Initialize version history
        var vhDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BrutalEngine");
        var vhPath = System.IO.Path.Combine(vhDir, "versions.db");
        var autosaveDir = System.IO.Path.Combine(vhDir, "autosaves");
        _versionHistory = new VersionHistory(vhPath, autosaveDir);
        _versionHistory.StartAutosave("default", GetAutosaveData, 120);

        // Wire up layer stack
        _layerStack.AddLayer("Background", LayerType.Image);
        RefreshLayers();

        // Wire up tool manager events
        _toolManager.ToolChanged += (_, newTool) =>
        {
            var def = _toolManager.GetDefinition(newTool);
            ActiveToolName = def?.Name ?? newTool.ToString();
            StatusText = $"TOOL // {ActiveToolName.ToUpperInvariant()}";
        };

        // Wire up history events
        _actionHistory.ActionRecorded += _ => RefreshHistory();
        _actionHistory.ActionUndone += _ => RefreshHistory();
        _actionHistory.ActionRedone += _ => RefreshHistory();

        // Configure hotkeys
        _hotkeyManager.LoadDefaults();

        // Load style defaults
        _styleRegistry.LoadBrutalDefaults();

        // Populate blend modes
        BlendModeNames = new ObservableCollection<string>(
            Enum.GetNames<BlendMode>());

        // Commands
        NewProjectCommand = new RelayCommand(NewProject);
        OpenImageCommand = new RelayCommand(OpenImage);
        SaveSidecarCommand = new RelayCommand(SaveSidecar, () => _currentImage != null);
        ApplyFilterCommand = new RelayCommand(ApplySelectedFilter, () => _currentBitmap != null && !string.IsNullOrEmpty(_selectedFilter));
        UndoCommand = new RelayCommand(UndoAction, () => _actionHistory.CanUndo || _undoRedo.CanUndo);
        RedoCommand = new RelayCommand(RedoAction, () => _actionHistory.CanRedo || _undoRedo.CanRedo);
        ZoomInCommand = new RelayCommand(() => { Renderer.ZoomIn(); OnPropertyChanged(nameof(Renderer)); RequestRender?.Invoke(); });
        ZoomOutCommand = new RelayCommand(() => { Renderer.ZoomOut(); OnPropertyChanged(nameof(Renderer)); RequestRender?.Invoke(); });
        ZoomFitCommand = new RelayCommand(ZoomFit);
        ZoomActualCommand = new RelayCommand(() => { Renderer.ZoomActual(); RequestRender?.Invoke(); });
        VerifyIntegrityCommand = new RelayCommand(VerifyIntegrity, () => _currentImage != null);
        ExportCommand = new RelayCommand(Export, () => _currentBitmap != null);
        ExportPdfCommand = new RelayCommand(ExportPdf, () => _currentBitmap != null);
        ExportSvgCommand = new RelayCommand(ExportSvg, () => _currentBitmap != null);
        BatchProcessCommand = new RelayCommand(BatchProcess);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ToggleGridCommand = new RelayCommand(() => { _gridSettings.Visible = !_gridSettings.Visible; OnPropertyChanged(nameof(IsGridVisible)); RequestRender?.Invoke(); });
        ToggleRulersCommand = new RelayCommand(() => { _rulerSettings.Visible = !_rulerSettings.Visible; OnPropertyChanged(nameof(AreRulersVisible)); RequestRender?.Invoke(); });
        ToggleSnapCommand = new RelayCommand(() => { _gridSettings.SnapToGrid = !_gridSettings.SnapToGrid; OnPropertyChanged(nameof(IsSnapEnabled)); StatusText = _gridSettings.SnapToGrid ? "SNAP // ENABLED" : "SNAP // DISABLED"; });
        SaveVersionCommand = new RelayCommand(SaveVersion);

        // Tool commands
        SetToolCommand = new RelayCommand<string>(SetTool);

        // Layer commands
        AddLayerCommand = new RelayCommand(AddNewLayer);
        DeleteLayerCommand = new RelayCommand(DeleteSelectedLayer, () => _selectedLayer != null && Layers.Count > 1);
        DuplicateLayerCommand = new RelayCommand(DuplicateSelectedLayer, () => _selectedLayer != null);
        MoveLayerUpCommand = new RelayCommand(MoveLayerUp, () => _selectedLayer != null);
        MoveLayerDownCommand = new RelayCommand(MoveLayerDown, () => _selectedLayer != null);
        MergeDownCommand = new RelayCommand(MergeLayerDown, () => _selectedLayer != null);
        FlattenCommand = new RelayCommand(FlattenLayers, () => Layers.Count > 1);
        ToggleLayerVisibilityCommand = new RelayCommand<Layer>(ToggleLayerVisibility);
        ToggleLayerLockCommand = new RelayCommand<Layer>(ToggleLayerLock);

        // History jump
        JumpToHistoryCommand = new RelayCommand<int>(JumpToHistory);

        // Selection & Crop commands
        ApplyCropCommand = new RelayCommand(ApplyCrop, () => _cropRect.HasValue && _currentBitmap != null);
        CancelCropCommand = new RelayCommand(() => { CropRect = null; StatusText = "CROP // CANCELLED"; RequestRender?.Invoke(); });
        ClearSelectionCommand = new RelayCommand(() => { SelectionRect = null; StatusText = "SELECTION // CLEARED"; RequestRender?.Invoke(); });
    }

    // Events
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? RequestRender;

    // Properties — Original
    public GpuRenderer Renderer => _renderer;
    public ForensicImage? CurrentImage { get => _currentImage; private set { _currentImage = value; OnPropertyChanged(); } }
    public SKBitmap? CurrentBitmap { get => _currentBitmap; private set { _currentBitmap = value; OnPropertyChanged(); } }
    public string StatusText { get => _statusText; set { _statusText = value; OnPropertyChanged(); } }
    public string ImageInfo { get => _imageInfo; set { _imageInfo = value; OnPropertyChanged(); } }
    public bool? IntegrityVerified { get => _integrityVerified; set { _integrityVerified = value; OnPropertyChanged(); } }
    public string SelectedFilter { get => _selectedFilter; set { _selectedFilter = value; OnPropertyChanged(); } }
    public string HardwareInfoText { get => _hardwareInfo; set { _hardwareInfo = value; OnPropertyChanged(); } }
    public ObservableCollection<string> AvailableFilters { get; }
    public ObservableCollection<string> EditLog { get; } = [];

    // Properties — New systems
    public LayerStack LayerStack => _layerStack;
    public ActionHistory History => _actionHistory;
    public ToolManager Tools => _toolManager;
    public HotkeyManager Hotkeys => _hotkeyManager;
    public GridSettings Grid => _gridSettings;
    public RulerSettings Rulers => _rulerSettings;
    public StyleRegistry Styles => _styleRegistry;

    public ObservableCollection<Layer> Layers { get; } = [];
    public ObservableCollection<HistoryEntry> HistoryEntries { get; } = [];
    public ObservableCollection<string> BlendModeNames { get; }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set { _isDarkTheme = value; OnPropertyChanged(); OnPropertyChanged(nameof(ThemeLabel)); }
    }

    public string ThemeLabel => _isDarkTheme ? "◐ DARK" : "◑ LIGHT";

    public string ActiveToolName
    {
        get => _activeToolName;
        set { _activeToolName = value; OnPropertyChanged(); }
    }

    public Layer? SelectedLayer
    {
        get => _selectedLayer;
        set
        {
            _selectedLayer = value;
            OnPropertyChanged();
            if (value != null)
            {
                SelectedLayerOpacity = value.Opacity * 100;
                SelectedBlendModeIndex = (int)value.Blend;
            }
        }
    }

    public double SelectedLayerOpacity
    {
        get => _selectedLayerOpacity;
        set
        {
            _selectedLayerOpacity = value;
            OnPropertyChanged();
            if (_selectedLayer != null)
                _selectedLayer.Opacity = (float)(value / 100.0);
        }
    }

    public int SelectedBlendModeIndex
    {
        get => _selectedBlendModeIndex;
        set
        {
            _selectedBlendModeIndex = value;
            OnPropertyChanged();
            if (_selectedLayer != null)
                _selectedLayer.Blend = (BlendMode)value;
        }
    }

    public bool IsGridVisible => _gridSettings.Visible;
    public bool AreRulersVisible => _rulerSettings.Visible;
    public bool IsSnapEnabled => _gridSettings.SnapToGrid;

    // Commands — Original
    public ICommand NewProjectCommand { get; }
    public ICommand OpenImageCommand { get; }
    public ICommand SaveSidecarCommand { get; }
    public ICommand ApplyFilterCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand RedoCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public ICommand ZoomFitCommand { get; }
    public ICommand ZoomActualCommand { get; }
    public ICommand VerifyIntegrityCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand ExportPdfCommand { get; }
    public ICommand ExportSvgCommand { get; }
    public ICommand BatchProcessCommand { get; }

    // Commands — New
    public ICommand ToggleThemeCommand { get; }
    public ICommand ToggleGridCommand { get; }
    public ICommand ToggleRulersCommand { get; }
    public ICommand ToggleSnapCommand { get; }
    public ICommand SaveVersionCommand { get; }
    public ICommand SetToolCommand { get; }
    public ICommand AddLayerCommand { get; }
    public ICommand DeleteLayerCommand { get; }
    public ICommand DuplicateLayerCommand { get; }
    public ICommand MoveLayerUpCommand { get; }
    public ICommand MoveLayerDownCommand { get; }
    public ICommand MergeDownCommand { get; }
    public ICommand FlattenCommand { get; }
    public ICommand ToggleLayerVisibilityCommand { get; }
    public ICommand ToggleLayerLockCommand { get; }
    public ICommand JumpToHistoryCommand { get; }
    public ICommand ApplyCropCommand { get; }
    public ICommand CancelCropCommand { get; }
    public ICommand ClearSelectionCommand { get; }

    // Selection & Crop state
    public SKRect? SelectionRect
    {
        get => _selectionRect;
        set { _selectionRect = value; OnPropertyChanged(); IsSelectionActive = value.HasValue; }
    }

    public SKRect? CropRect
    {
        get => _cropRect;
        set { _cropRect = value; OnPropertyChanged(); IsCropActive = value.HasValue; }
    }

    public bool IsCropActive
    {
        get => _isCropActive;
        set { _isCropActive = value; OnPropertyChanged(); }
    }

    public bool IsSelectionActive
    {
        get => _isSelectionActive;
        set { _isSelectionActive = value; OnPropertyChanged(); }
    }

    // ─── Tool methods ───
    private void SetTool(string? toolName)
    {
        if (string.IsNullOrEmpty(toolName)) return;
        if (Enum.TryParse<ToolType>(toolName, out var type))
            _toolManager.SetActiveTool(type);
    }

    // ─── Selection & Crop methods ───
    public void SetSelectionFromCanvas(SKRect rect)
    {
        SelectionRect = rect;
        _actionHistory.Record(new HistoryAction { Type = ActionType.Create, Description = $"Selection {(int)rect.Width}x{(int)rect.Height}" });
        RefreshHistory();
        StatusText = $"SELECTED // {(int)rect.Width} x {(int)rect.Height} px";
        RequestRender?.Invoke();
    }

    public void SetCropFromCanvas(SKRect rect)
    {
        CropRect = rect;
        StatusText = $"CROP // {(int)rect.Width} x {(int)rect.Height} px — ENTER to apply, ESC to cancel";
        RequestRender?.Invoke();
    }

    private void ApplyCrop()
    {
        if (_cropRect is not { } rect || _currentBitmap is null) return;

        // Clamp crop to image bounds
        int x = Math.Max(0, (int)rect.Left);
        int y = Math.Max(0, (int)rect.Top);
        int w = Math.Min((int)rect.Width, _currentBitmap.Width - x);
        int h = Math.Min((int)rect.Height, _currentBitmap.Height - y);
        if (w <= 0 || h <= 0) { StatusText = "CROP // INVALID REGION"; return; }

        _undoRedo.Push(_currentBitmap, "Before Crop");

        var cropped = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(cropped))
        {
            canvas.DrawBitmap(_currentBitmap, new SKRect(x, y, x + w, y + h), new SKRect(0, 0, w, h));
        }

        var previous = _currentBitmap;
        CurrentBitmap = cropped;
        if (!ReferenceEquals(previous, cropped))
            previous.Dispose();

        CropRect = null;
        _actionHistory.Record(new HistoryAction { Type = ActionType.Transform, Description = $"Crop to {w}x{h}" });
        RefreshHistory();
        if (_currentImage != null)
            UpdateImageInfo(_currentImage);
        StatusText = $"CROPPED // {w} x {h} px";
        RequestRender?.Invoke();
    }

    /// <summary>Convert screen coordinates to image coordinates.</summary>
    public SKPoint ScreenToImage(double screenX, double screenY, int canvasWidth, int canvasHeight)
    {
        float imgX = (float)((screenX - canvasWidth / 2f - PanX) / Renderer.Zoom + (_currentBitmap?.Width ?? 0) / 2f);
        float imgY = (float)((screenY - canvasHeight / 2f - PanY) / Renderer.Zoom + (_currentBitmap?.Height ?? 0) / 2f);
        return new SKPoint(imgX, imgY);
    }

    private float PanX => Renderer.PanX;
    private float PanY => Renderer.PanY;

    // ─── Layer methods ───
    private void AddNewLayer()
    {
        var layer = _layerStack.AddLayer($"Layer {_layerStack.Layers.Count + 1}", LayerType.Image);
        _actionHistory.Record(new HistoryAction { Type = ActionType.LayerAdd, Description = $"Add {layer.Name}", TargetLayerId = layer.Id });
        RefreshLayers();
        SelectedLayer = layer;
        StatusText = $"LAYER // ADDED {layer.Name.ToUpperInvariant()}";
    }

    private void DeleteSelectedLayer()
    {
        if (_selectedLayer is null) return;
        var name = _selectedLayer.Name;
        _actionHistory.Record(new HistoryAction { Type = ActionType.LayerRemove, Description = $"Delete {name}", TargetLayerId = _selectedLayer.Id });
        _layerStack.RemoveLayer(_selectedLayer.Id);
        RefreshLayers();
        SelectedLayer = Layers.FirstOrDefault();
        StatusText = $"LAYER // DELETED {name.ToUpperInvariant()}";
    }

    private void DuplicateSelectedLayer()
    {
        if (_selectedLayer is null) return;
        _layerStack.DuplicateLayer(_selectedLayer.Id);
        var dup = _layerStack.Layers.LastOrDefault();
        if (dup != null)
        {
            _actionHistory.Record(new HistoryAction { Type = ActionType.LayerAdd, Description = $"Duplicate {_selectedLayer.Name}", TargetLayerId = dup.Id });
            RefreshLayers();
            SelectedLayer = dup;
            StatusText = $"LAYER // DUPLICATED";
        }
    }

    private void MoveLayerUp()
    {
        if (_selectedLayer is null) return;
        var ordered = _layerStack.Layers.OrderBy(l => l.Order).ToList();
        var idx = ordered.IndexOf(_selectedLayer);
        if (idx > 0)
        {
            _layerStack.MoveLayer(_selectedLayer.Id, ordered[idx - 1].Order);
            _actionHistory.Record(new HistoryAction { Type = ActionType.LayerReorder, Description = $"Move {_selectedLayer.Name} up", TargetLayerId = _selectedLayer.Id });
            RefreshLayers();
        }
    }

    private void MoveLayerDown()
    {
        if (_selectedLayer is null) return;
        var ordered = _layerStack.Layers.OrderBy(l => l.Order).ToList();
        var idx = ordered.IndexOf(_selectedLayer);
        if (idx < ordered.Count - 1)
        {
            _layerStack.MoveLayer(_selectedLayer.Id, ordered[idx + 1].Order);
            _actionHistory.Record(new HistoryAction { Type = ActionType.LayerReorder, Description = $"Move {_selectedLayer.Name} down", TargetLayerId = _selectedLayer.Id });
            RefreshLayers();
        }
    }

    private void MergeLayerDown()
    {
        if (_selectedLayer is null) return;
        _actionHistory.Record(new HistoryAction { Type = ActionType.GroupAction, Description = $"Merge {_selectedLayer.Name} down", TargetLayerId = _selectedLayer.Id });
        _layerStack.MergeDown(_selectedLayer.Id);
        RefreshLayers();
        StatusText = "LAYER // MERGED DOWN";
    }

    private void FlattenLayers()
    {
        if (_currentBitmap is null) return;
        _actionHistory.Record(new HistoryAction { Type = ActionType.GroupAction, Description = "Flatten all layers" });
        _layerStack.Flatten(_currentBitmap.Width, _currentBitmap.Height);
        RefreshLayers();
        SelectedLayer = Layers.FirstOrDefault();
        StatusText = "LAYERS // FLATTENED";
    }

    private void ToggleLayerVisibility(Layer? layer)
    {
        if (layer is null) return;
        layer.Visible = !layer.Visible;
        RefreshLayers();
        RequestRender?.Invoke();
    }

    private void ToggleLayerLock(Layer? layer)
    {
        if (layer is null) return;
        layer.Locked = !layer.Locked;
        RefreshLayers();
    }

    private void RefreshLayers()
    {
        var sel = _selectedLayer?.Id;
        Layers.Clear();
        foreach (var l in _layerStack.GetTopLevel())
            Layers.Add(l);
        if (sel is not null)
            SelectedLayer = Layers.FirstOrDefault(l => l.Id == sel);
        OnPropertyChanged(nameof(Layers));
    }

    // ─── History methods ───
    private void RefreshHistory()
    {
        HistoryEntries.Clear();
        int idx = 0;
        foreach (var a in _actionHistory.Actions)
        {
            HistoryEntries.Add(new HistoryEntry
            {
                Index = idx,
                Description = a.Description,
                Timestamp = a.Timestamp,
                IsCurrent = idx == _actionHistory.CurrentIndex
            });
            idx++;
        }
        OnPropertyChanged(nameof(HistoryEntries));
    }

    private void JumpToHistory(int index)
    {
        _actionHistory.JumpTo(index);
        StatusText = $"HISTORY // JUMPED TO #{index}";
        RequestRender?.Invoke();
    }

    // ─── Theme ───
    private void ToggleTheme()
    {
        ThemeManager.ToggleTheme();
        IsDarkTheme = ThemeManager.IsDark;
        StatusText = IsDarkTheme ? "THEME // DARK" : "THEME // LIGHT";
    }

    // ─── Version save ───
    private void SaveVersion()
    {
        if (_versionHistory is null) return;
        var data = GetAutosaveData();
        _versionHistory.SaveVersion("default", "Manual save", data);
        StatusText = "VERSION // SNAPSHOT SAVED";
    }

    private byte[] GetAutosaveData()
    {
        if (_currentBitmap is null) return [];
        using var image = SKImage.FromBitmap(_currentBitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 80);
        return data.ToArray();
    }

    // ─── Original methods (preserved) ───
    private void NewProject()
    {
        _undoRedo.Clear();
        _actionHistory.Clear();
        _currentBitmap?.Dispose();
        CurrentBitmap = null;
        CurrentImage = null;
        IntegrityVerified = null;
        ImageInfo = "";
        EditLog.Clear();

        _layerStack.Clear();
        _layerStack.AddLayer("Background", LayerType.Image);
        RefreshLayers();
        RefreshHistory();

        StatusText = "BRUTAL ENGINE // NEW PROJECT // READY";
        RequestRender?.Invoke();
    }

    private void OpenImage()
    {
        var dlg = new OpenFileDialog
        {
            Title = "IMPORT FORENSIC IMAGE",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tiff;*.tif;*.webp|All Files|*.*",
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            _undoRedo.Clear();
            _actionHistory.Clear();
            _currentBitmap?.Dispose();

            var image = _pipeline.Import(dlg.FileName);
            _sidecarManager.Restore(image);
            var bitmap = _pipeline.RenderPreview(image, 4096);

            CurrentImage = image;
            CurrentBitmap = bitmap;
            IntegrityVerified = true;

            // Set bitmap on background layer
            var bg = _layerStack.Layers.FirstOrDefault();
            if (bg != null) bg.RasterContent = bitmap.Copy();

            UpdateImageInfo(image);
            StatusText = $"LOADED // {System.IO.Path.GetFileName(image.SourcePath)} // SHA256: {image.Sha256Hash[..16]}...";

            EditLog.Clear();
            foreach (var op in image.EditHistory)
                EditLog.Add($"[{op.AppliedUtc:HH:mm:ss}] {op.FilterName}");

            _actionHistory.Record(new HistoryAction { Type = ActionType.Import, Description = $"Import {System.IO.Path.GetFileName(image.SourcePath)}" });
            RefreshHistory();

            _db?.InsertImage(image);
            _db?.LogAudit(new AuditEntry
            {
                OperatorId = "local",
                Action = "IMPORT",
                ImageId = image.Id,
                Details = $"SHA256={image.Sha256Hash}",
            });

            RequestRender?.Invoke();
        }
        catch (Exception ex)
        {
            StatusText = $"ERROR // {ex.Message}";
        }
    }

    private void ApplySelectedFilter()
    {
        if (_currentBitmap is null || _currentImage is null || string.IsNullOrEmpty(_selectedFilter))
            return;

        try
        {
            _undoRedo.Push(_currentBitmap, $"Before {_selectedFilter}");
            _actionHistory.Record(new HistoryAction { Type = ActionType.FilterApply, Description = $"Apply {_selectedFilter}", TargetLayerId = _selectedLayer?.Id ?? "" });

            var result = _pipeline.ApplyFilter(_currentBitmap, _currentImage, _selectedFilter);

            var previous = _currentBitmap;
            CurrentBitmap = result;
            if (!ReferenceEquals(previous, result))
                previous.Dispose();

            EditLog.Add($"[{DateTime.UtcNow:HH:mm:ss}] {_selectedFilter}");
            StatusText = $"APPLIED // {_selectedFilter}";

            _db?.LogAudit(new AuditEntry
            {
                OperatorId = "local",
                Action = "FILTER",
                ImageId = _currentImage.Id,
                Details = _selectedFilter,
            });

            RefreshHistory();
            RequestRender?.Invoke();
        }
        catch (Exception ex)
        {
            StatusText = $"FILTER ERROR // {ex.Message}";
        }
    }

    private void UndoAction()
    {
        if (_actionHistory.CanUndo)
        {
            _actionHistory.Undo();
            StatusText = $"UNDO // {_actionHistory.UndoCount} remaining";
        }
        else if (_undoRedo.CanUndo && _currentBitmap is not null)
        {
            var result = _undoRedo.Undo(_currentBitmap, "current");
            if (result is null) return;
            CurrentBitmap = result.Value.bitmap;
            StatusText = $"UNDO // {_undoRedo.UndoCount} remaining";
        }
        RequestRender?.Invoke();
    }

    private void RedoAction()
    {
        if (_actionHistory.CanRedo)
        {
            _actionHistory.Redo();
            StatusText = $"REDO // {_actionHistory.RedoCount} remaining";
        }
        else if (_undoRedo.CanRedo && _currentBitmap is not null)
        {
            var result = _undoRedo.Redo(_currentBitmap, "current");
            if (result is null) return;
            CurrentBitmap = result.Value.bitmap;
            StatusText = $"REDO // {_undoRedo.RedoCount} remaining";
        }
        RequestRender?.Invoke();
    }

    private void SaveSidecar()
    {
        if (_currentImage is null) return;

        try
        {
            _sidecarManager.Persist(_currentImage);
            StatusText = $"SAVED // {_currentImage.GetSidecarPath()}";

            _db?.LogAudit(new AuditEntry
            {
                OperatorId = "local",
                Action = "SAVE_SIDECAR",
                ImageId = _currentImage.Id,
            });
        }
        catch (Exception ex)
        {
            StatusText = $"SAVE ERROR // {ex.Message}";
        }
    }

    private void VerifyIntegrity()
    {
        if (_currentImage is null) return;

        IntegrityVerified = _pipeline.VerifyIntegrity(_currentImage);
        StatusText = IntegrityVerified == true
            ? "INTEGRITY VERIFIED // SHA256 MATCH"
            : "INTEGRITY FAILED // POSSIBLE TAMPERING DETECTED";
    }

    private void Export()
    {
        if (_currentBitmap is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "EXPORT PROCESSED IMAGE",
            Filter = "PNG|*.png|JPEG|*.jpg|WebP|*.webp",
            FileName = _currentImage != null
                ? System.IO.Path.GetFileNameWithoutExtension(_currentImage.SourcePath) + "_processed"
                : "export",
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            var format = dlg.FilterIndex switch
            {
                2 => SKEncodedImageFormat.Jpeg,
                3 => SKEncodedImageFormat.Webp,
                _ => SKEncodedImageFormat.Png,
            };

            using var image = SKImage.FromBitmap(_currentBitmap);
            using var data = image.Encode(format, 95);
            using var stream = System.IO.File.OpenWrite(dlg.FileName);
            data.SaveTo(stream);

            _actionHistory.Record(new HistoryAction { Type = ActionType.Composite, Description = $"Export {format}" });
            RefreshHistory();
            StatusText = $"EXPORTED // {dlg.FileName}";
        }
        catch (Exception ex)
        {
            StatusText = $"EXPORT ERROR // {ex.Message}";
        }
    }

    private void ExportPdf()
    {
        if (_currentBitmap is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "EXPORT AS PDF",
            Filter = "PDF|*.pdf",
            FileName = _currentImage != null
                ? System.IO.Path.GetFileNameWithoutExtension(_currentImage.SourcePath) + "_export"
                : "export",
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            Core.Export.ExportEngine.ExportPdf(_currentBitmap, dlg.FileName, "Brutal Engine Export");
            _actionHistory.Record(new HistoryAction { Type = ActionType.Composite, Description = "Export PDF" });
            RefreshHistory();
            StatusText = $"PDF EXPORTED // {dlg.FileName}";
        }
        catch (Exception ex)
        {
            StatusText = $"PDF EXPORT ERROR // {ex.Message}";
        }
    }

    private void ExportSvg()
    {
        if (_currentBitmap is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "EXPORT AS SVG",
            Filter = "SVG|*.svg",
            FileName = _currentImage != null
                ? System.IO.Path.GetFileNameWithoutExtension(_currentImage.SourcePath) + "_export"
                : "export",
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            Core.Export.ExportEngine.ExportSvg(_layerStack, _currentBitmap.Width, _currentBitmap.Height, dlg.FileName);
            _actionHistory.Record(new HistoryAction { Type = ActionType.Composite, Description = "Export SVG" });
            RefreshHistory();
            StatusText = $"SVG EXPORTED // {dlg.FileName}";
        }
        catch (Exception ex)
        {
            StatusText = $"SVG EXPORT ERROR // {ex.Message}";
        }
    }

    private async void BatchProcess()
    {
        var dlg = new OpenFileDialog
        {
            Title = "SELECT IMAGES FOR BATCH PROCESSING",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tiff;*.tif;*.webp",
            Multiselect = true,
        };

        if (dlg.ShowDialog() != true || dlg.FileNames.Length == 0) return;

        var outputDir = System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(dlg.FileNames[0])!,
            "BrutalEngine_Batch_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));

        if (string.IsNullOrEmpty(SelectedFilter))
        {
            StatusText = "BATCH ERROR // SELECT A FILTER FIRST";
            return;
        }

        var filter = _pipeline.Filters[SelectedFilter];
        var batch = new Core.Batch.BatchProcessor();
        batch.ProgressChanged += (done, total, file) =>
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
                StatusText = $"BATCH // {done}/{total} // {file}");
        };

        StatusText = $"BATCH PROCESSING // {dlg.FileNames.Length} images...";

        var result = await batch.ProcessAsync(dlg.FileNames, [filter], null, outputDir);

        StatusText = result.Success
            ? $"BATCH COMPLETE // {result.ProcessedCount}/{result.TotalImages} processed // {outputDir}"
            : $"BATCH DONE WITH ERRORS // {result.Errors.Count} failures";
    }

    private void ZoomFit()
    {
        if (_currentBitmap is null) return;
        Renderer.ZoomFit(_currentBitmap.Width, _currentBitmap.Height, 1920, 1080);
        RequestRender?.Invoke();
    }

    private void UpdateImageInfo(ForensicImage img)
    {
        ImageInfo = $"{img.WidthPx} x {img.HeightPx} px  |  {img.FileSizeBytes / 1024.0 / 1024.0:F1} MB  |  {System.IO.Path.GetExtension(img.SourcePath).ToUpperInvariant()}";
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _versionHistory?.Dispose();
        _undoRedo.Dispose();
        _currentBitmap?.Dispose();
        _renderer.Dispose();
        _layerStack.Dispose();
        _db?.Dispose();
    }
}

// ─── Helper types for UI binding ───

public sealed class HistoryEntry
{
    public int Index { get; init; }
    public string Description { get; init; } = "";
    public DateTime Timestamp { get; init; }
    public bool IsCurrent { get; init; }
}

public sealed class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter is T t ? t : default) ?? true;

    public void Execute(object? parameter)
    {
        if (parameter is T t)
            _execute(t);
        else if (parameter is string s && typeof(T) == typeof(int) && int.TryParse(s, out var i))
            _execute((T)(object)i);
        else
            _execute(default);
    }
}
