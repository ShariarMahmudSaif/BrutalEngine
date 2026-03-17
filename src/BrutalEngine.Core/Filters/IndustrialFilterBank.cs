namespace BrutalEngine.Core.Filters;

/// <summary>
/// Registry of all built-in industrial filters.
/// </summary>
public static class IndustrialFilterBank
{
    public static IReadOnlyList<IImageFilter> GetAll() =>
    [
        // ── Original Industrial ──
        new DenoiseFilter(),
        new SharpenFilter(),
        new HistogramEqualizationFilter(),
        new EdgeDetectFilter(),
        new GrayscaleFilter(),
        new InvertFilter(),
        new ThermalMapFilter(),
        new BrightnessContrastFilter(),
        new RustOverlayFilter(),

        // ── Forensic Suite ──
        new CannyEdgeFilter(),
        new SobelGradientFilter(),
        new LaplacianVarianceFilter(),
        new RidgeDetectionFilter(),

        // ── Visibility Suite ──
        new ClaheFilter(),
        new DeHazeFilter(),
        new GammaCorrectionFilter(),
        new NlMeansDenoiseFilter(),

        // ── Thermal & Fluid ──
        new IsothermalFilter(),
        new ChromaKeyFluidFilter(),

        // ── Adjust (Photoshop-like) ──
        new HslAdjustFilter(),
        new LevelsFilter(),
        new CurvesFilter(),
        new VignetteFilter(),
        new SepiaFilter(),
        new PosterizeFilter(),

        // ── Transform ──
        new ResizeFilter(),
        new RotateFilter(),
        new FlipFilter(),
        new CropFilter(),
        new UpscaleFilter(),
    ];

    public static IEnumerable<IImageFilter> GetByCategory(string category) =>
        GetAll().Where(f => f.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

    public static IImageFilter? GetByName(string name) =>
        GetAll().FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<string> GetCategories() =>
        GetAll().Select(f => f.Category).Distinct().ToList();
}
