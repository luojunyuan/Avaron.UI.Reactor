using System.Windows;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Reads typed resources from the WPF application and its merged dictionaries.</summary>
public static class ThemeResource
{
    public static Brush Brush(string key) => Get<Brush>(key)
        ?? throw new KeyNotFoundException($"Theme resource '{key}' not found or is not a Brush");

    public static double Double(string key) => Get<double>(key, double.NaN) is double v && !double.IsNaN(v)
        ? v
        : throw new KeyNotFoundException($"Theme resource '{key}' not found or is not a double");

    public static CornerRadius CornerRadius(string key)
    {
        if (Application.Current?.TryFindResource(key) is CornerRadius cr)
            return cr;
        throw new KeyNotFoundException($"Theme resource '{key}' not found or is not a CornerRadius");
    }

    public static Thickness Thickness(string key)
    {
        if (Application.Current?.TryFindResource(key) is Thickness t)
            return t;
        throw new KeyNotFoundException($"Theme resource '{key}' not found or is not a Thickness");
    }

    /// <summary>
    /// Try to look up a resource, returning default if not found.
    /// </summary>
    public static T Get<T>(string key, T defaultValue = default!)
    {
        if (Application.Current?.TryFindResource(key) is T typed)
            return typed;
        if (typeof(T) == typeof(Brush) && ThemeRef.Resolve(key, ThemeSettings.IsDark) is T fallback)
            return fallback;
        return defaultValue;
    }
}
