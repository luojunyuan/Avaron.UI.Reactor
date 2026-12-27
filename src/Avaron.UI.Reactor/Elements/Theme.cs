// Token names from Microsoft.UI.Reactor preview.19 (MIT). See THIRD-PARTY-NOTICES.md.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public static class Theme
{
    /// <summary>Schedules one fresh render per live host after replacing WPF resources.</summary>
    public static void NotifyResourcesChanged() =>
        Core.Diagnostics.ReactorDiagnostics.NotifyResourcesChanged();

    public static ThemeRef Accent            => new("AccentFillColorDefaultBrush");
    public static ThemeRef AccentSecondary   => new("AccentFillColorSecondaryBrush");
    public static ThemeRef AccentTertiary    => new("AccentFillColorTertiaryBrush");
    public static ThemeRef AccentDisabled    => new("AccentFillColorDisabledBrush");
    public static ThemeRef PrimaryText       => new("TextFillColorPrimaryBrush");
    public static ThemeRef SecondaryText     => new("TextFillColorSecondaryBrush");
    public static ThemeRef TertiaryText      => new("TextFillColorTertiaryBrush");
    public static ThemeRef DisabledText      => new("TextFillColorDisabledBrush");
    public static ThemeRef AccentText        => new("AccentTextFillColorPrimaryBrush");
    public static ThemeRef SolidBackground   => new("SolidBackgroundFillColorBaseBrush");
    public static ThemeRef CardBackground    => new("CardBackgroundFillColorDefaultBrush");
    public static ThemeRef SmokeFill         => new("SmokeFillColorDefaultBrush");
    public static ThemeRef SubtleFill        => new("SubtleFillColorSecondaryBrush");
    public static ThemeRef LayerFill         => new("LayerFillColorDefaultBrush");
    public static ThemeRef ControlFill              => new("ControlFillColorDefaultBrush");
    public static ThemeRef ControlFillSecondary     => new("ControlFillColorSecondaryBrush");
    public static ThemeRef ControlFillTertiary      => new("ControlFillColorTertiaryBrush");
    public static ThemeRef ControlFillDisabled      => new("ControlFillColorDisabledBrush");
    public static ThemeRef ControlFillInputActive   => new("ControlFillColorInputActiveBrush");
    public static ThemeRef CardStroke        => new("CardStrokeColorDefaultBrush");
    public static ThemeRef SurfaceStroke     => new("SurfaceStrokeColorDefaultBrush");
    public static ThemeRef DividerStroke     => new("DividerStrokeColorDefaultBrush");
    public static ThemeRef ControlStroke     => new("ControlStrokeColorDefaultBrush");
    public static ThemeRef ControlStrokeSecondary => new("ControlStrokeColorSecondaryBrush");
    public static ThemeRef SystemAttention   => new("SystemFillColorAttentionBrush");
    public static ThemeRef SystemSuccess     => new("SystemFillColorSuccessBrush");
    public static ThemeRef SystemCaution     => new("SystemFillColorCautionBrush");
    public static ThemeRef SystemCritical    => new("SystemFillColorCriticalBrush");
    public static ThemeRef SystemNeutral     => new("SystemFillColorNeutralBrush");
    public static ThemeRef SystemSolidNeutral => new("SystemFillColorSolidNeutralBrush");
    public static ThemeRef SystemAttentionBackground => new("SystemFillColorAttentionBackgroundBrush");
    public static ThemeRef SystemSuccessBackground   => new("SystemFillColorSuccessBackgroundBrush");
    public static ThemeRef SystemCautionBackground   => new("SystemFillColorCautionBackgroundBrush");
    public static ThemeRef SystemCriticalBackground  => new("SystemFillColorCriticalBackgroundBrush");
    public static ThemeRef SystemNeutralBackground   => new("SystemFillColorNeutralBackgroundBrush");
    public static ThemeRef SystemSolidAttention       => new("SystemFillColorSolidAttentionBackgroundBrush");
    public static ThemeRef Ref(string resourceKey) => new(resourceKey);
}

public readonly record struct ThemeRef(string ResourceKey)
{
    public override string ToString() => $"ThemeRef({ResourceKey})";

    public static Brush? Resolve(string resourceKey, bool isDark) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? Fallback(resourceKey, isDark);

    internal Brush? Resolve(FrameworkElement control, ElementTheme theme = ElementTheme.Default) =>
        control.TryFindResource(ResourceKey) as Brush ??
        Fallback(ResourceKey, theme == ElementTheme.Default ? ThemeSettings.IsDark : theme == ElementTheme.Dark);

    // WPF applications can override the palette by putting brushes under the WinUI resource keys.
    private static Brush? Fallback(string key, bool isDark)
    {
        if (!Palette.TryGetValue(key, out var pair)) return null;
        if (SystemParameters.HighContrast)
            return key.Contains("Background") || key.Contains("ControlFill") ? SystemColors.WindowBrush :
                key.StartsWith("AccentFill", StringComparison.Ordinal) ? SystemColors.HighlightBrush : SystemColors.WindowTextBrush;
        return isDark ? pair.Dark : pair.Light;
    }

    private static readonly Dictionary<string, (Brush Light, Brush Dark)> Palette = new(StringComparer.Ordinal)
    {
        ["AccentFillColorDefaultBrush"] = Pair("#0067C0", "#60CDFF"),
        ["AccentFillColorSecondaryBrush"] = Pair("#1976C6", "#52B1DC"),
        ["AccentFillColorTertiaryBrush"] = Pair("#3183CA", "#4596BA"),
        ["AccentFillColorDisabledBrush"] = Pair("#BFBFBF", "#545454"),
        ["TextFillColorPrimaryBrush"] = Pair("#E4000000", "#FFFFFF"),
        ["TextFillColorSecondaryBrush"] = Pair("#9E000000", "#C8FFFFFF"),
        ["TextFillColorTertiaryBrush"] = Pair("#72000000", "#8BFFFFFF"),
        ["TextFillColorDisabledBrush"] = Pair("#5C000000", "#5DFFFFFF"),
        ["AccentTextFillColorPrimaryBrush"] = Pair("#003E92", "#99EBFF"),
        ["SolidBackgroundFillColorBaseBrush"] = Pair("#F3F3F3", "#202020"),
        ["CardBackgroundFillColorDefaultBrush"] = Pair("#B3FFFFFF", "#0DFFFFFF"),
        ["SmokeFillColorDefaultBrush"] = Pair("#4D000000", "#4D000000"),
        ["SubtleFillColorSecondaryBrush"] = Pair("#09000000", "#0FFFFFFF"),
        ["LayerFillColorDefaultBrush"] = Pair("#80FFFFFF", "#4C3A3A3A"),
        ["ControlFillColorDefaultBrush"] = Pair("#B3FFFFFF", "#0FFFFFFF"),
        ["ControlFillColorSecondaryBrush"] = Pair("#80F9F9F9", "#15FFFFFF"),
        ["ControlFillColorTertiaryBrush"] = Pair("#4DF9F9F9", "#08FFFFFF"),
        ["ControlFillColorDisabledBrush"] = Pair("#4DF9F9F9", "#0BFFFFFF"),
        ["ControlFillColorInputActiveBrush"] = Pair("#FFFFFF", "#1E1E1E"),
        ["CardStrokeColorDefaultBrush"] = Pair("#0F000000", "#19000000"),
        ["SurfaceStrokeColorDefaultBrush"] = Pair("#0F000000", "#66757575"),
        ["DividerStrokeColorDefaultBrush"] = Pair("#14000000", "#15FFFFFF"),
        ["ControlStrokeColorDefaultBrush"] = Pair("#0F000000", "#12FFFFFF"),
        ["ControlStrokeColorSecondaryBrush"] = Pair("#29000000", "#18FFFFFF"),
        ["SystemFillColorAttentionBrush"] = Pair("#005FB8", "#60CDFF"),
        ["SystemFillColorSuccessBrush"] = Pair("#0F7B0F", "#6CCB5F"),
        ["SystemFillColorCautionBrush"] = Pair("#9D5D00", "#FCE100"),
        ["SystemFillColorCriticalBrush"] = Pair("#C42B1C", "#FF99A4"),
        ["SystemFillColorNeutralBrush"] = Pair("#72000000", "#8BFFFFFF"),
        ["SystemFillColorSolidNeutralBrush"] = Pair("#8A8A8A", "#9D9D9D"),
        ["SystemFillColorAttentionBackgroundBrush"] = Pair("#F6F6F6", "#2E2E2E"),
        ["SystemFillColorSuccessBackgroundBrush"] = Pair("#DFF6DD", "#393D1B"),
        ["SystemFillColorCautionBackgroundBrush"] = Pair("#FFF4CE", "#433519"),
        ["SystemFillColorCriticalBackgroundBrush"] = Pair("#FDE7E9", "#442726"),
        ["SystemFillColorNeutralBackgroundBrush"] = Pair("#F3F3F3", "#2C2C2C"),
        ["SystemFillColorSolidAttentionBackgroundBrush"] = Pair("#0067C0", "#60CDFF"),
    };

    private static (Brush, Brush) Pair(string light, string dark) =>
        (ElementExtensions.ParseBrush(light), ElementExtensions.ParseBrush(dark));
}

internal static class ThemeSettings
{
    internal static bool IsDark => SystemParameters.HighContrast
        ? SystemColors.WindowColor.R < 128
        : Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
}

public static partial class ElementExtensions
{
    public static T Background<T>(this T el, ThemeRef theme) where T : Element =>
        el with { Modifiers = el.Modifiers with { Background = null }, ThemeBindings = el.WithTheme(nameof(ElementModifiers.Background), theme) };
    public static T Foreground<T>(this T el, ThemeRef theme) where T : Element =>
        el with { Modifiers = el.Modifiers with { Foreground = null }, ThemeBindings = el.WithTheme(nameof(ElementModifiers.Foreground), theme) };
    public static T BorderBrush<T>(this T el, ThemeRef theme) where T : Element =>
        el with { Modifiers = el.Modifiers with { BorderBrush = null }, ThemeBindings = el.WithTheme(nameof(ElementModifiers.BorderBrush), theme) };
    public static T WithBorder<T>(this T el, ThemeRef theme, double thickness = 1) where T : Element =>
        el.BorderBrush(theme).BorderThickness(thickness);
}
