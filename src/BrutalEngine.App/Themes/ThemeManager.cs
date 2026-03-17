using System.Windows;

namespace BrutalEngine.App.Themes;

public static class ThemeManager
{
    private static bool _isDark = true;

    public static bool IsDark => _isDark;

    public static void ToggleTheme()
    {
        _isDark = !_isDark;
        ApplyTheme(_isDark ? "BrutalDark" : "BrutalLight");
    }

    public static void SetDark() => ApplyTheme("BrutalDark");
    public static void SetLight() => ApplyTheme("BrutalLight");

    private static void ApplyTheme(string themeName)
    {
        var app = Application.Current;
        var merged = app.Resources.MergedDictionaries;

        // Remove existing theme dictionary (always first entry)
        if (merged.Count > 0)
            merged.RemoveAt(0);

        var themeUri = new Uri($"Themes/{themeName}.xaml", UriKind.Relative);
        var theme = new ResourceDictionary { Source = themeUri };
        merged.Insert(0, theme);

        _isDark = themeName == "BrutalDark";
    }
}
