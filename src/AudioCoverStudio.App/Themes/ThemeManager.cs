using System.Windows;

namespace AudioCoverStudio.App.Themes;

public static class ThemeManager
{
    public static bool IsDark { get; private set; } = true;

    public static event Action<bool>? ThemeChanged;

    public static void ApplyTheme(bool dark)
    {
        IsDark = dark;
        var app = Application.Current;
        if (app is null) return;

        var uri = new Uri(
            dark ? "Themes/MonochromeDark.xaml" : "Themes/MonochromeLight.xaml",
            UriKind.Relative);

        var newDict = new ResourceDictionary { Source = uri };
        var merged = app.Resources.MergedDictionaries;

        var existingIndex = -1;
        for (int i = 0; i < merged.Count; i++)
        {
            var src = merged[i].Source?.OriginalString ?? string.Empty;
            if (src.Contains("MonochromeDark.xaml", StringComparison.OrdinalIgnoreCase) ||
                src.Contains("MonochromeLight.xaml", StringComparison.OrdinalIgnoreCase))
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex >= 0)
            merged[existingIndex] = newDict;
        else
            merged.Insert(0, newDict);

        ThemeChanged?.Invoke(dark);
    }

    public static void ToggleTheme() => ApplyTheme(!IsDark);
}
