using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Avaron.UI.Reactor.Gallery;

internal sealed record GalleryPalette(
    Brush Window,
    Brush Sidebar,
    Brush Surface,
    Brush SurfaceAlt,
    Brush Border,
    Brush Text,
    Brush Muted,
    Brush Accent,
    Brush AccentSoft,
    Brush CodeBackground,
    Brush CodeText,
    Brush Success)
{
    public static bool IsSystemDarkTheme
    {
        get
        {
            using var personalization = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return Convert.ToInt32(personalization?.GetValue("AppsUseLightTheme", 1) ?? 1) == 0;
        }
    }

    public static GalleryPalette For(bool isDark)
    {
        var fallback = isDark ? Dark : Light;
        if (Application.Current is not { } application)
        {
            return fallback;
        }

        return fallback with
        {
            Window = FindBrush(application, "SolidBackgroundFillColorBaseBrush", fallback.Window),
            Surface = FindBrush(application, "LayerFillColorDefaultBrush", fallback.Surface),
            SurfaceAlt = FindBrush(application, "ControlFillColorSecondaryBrush", fallback.SurfaceAlt),
            Border = FindBrush(application, "CardStrokeColorDefaultBrush", fallback.Border),
            Text = FindBrush(application, "TextFillColorPrimaryBrush", fallback.Text),
            Muted = FindBrush(application, "TextFillColorSecondaryBrush", fallback.Muted),
            Accent = FindBrush(application, SystemColors.AccentColorBrushKey, fallback.Accent)
        };
    }

    public static GalleryPalette Light { get; } = new(
        BrushOf("#F3F3F3"),
        BrushOf("#F7F6F6"),
        BrushOf("#FFFFFF"),
        BrushOf("#F6F6F6"),
        BrushOf("#E5E5E5"),
        BrushOf("#1A1A1A"),
        BrushOf("#616161"),
        BrushOf("#005FB8"),
        BrushOf("#E5F1FB"),
        BrushOf("#F5F5F5"),
        BrushOf("#242424"),
        BrushOf("#16803C"));

    public static GalleryPalette Dark { get; } = new(
        BrushOf("#201E1F"),
        BrushOf("#211A1D"),
        BrushOf("#292728"),
        BrushOf("#1F1D1E"),
        BrushOf("#3C383A"),
        BrushOf("#F5F3F4"),
        BrushOf("#C1BFC0"),
        BrushOf("#F2B5CB"),
        BrushOf("#383034"),
        BrushOf("#1B1B1B"),
        BrushOf("#E8E6E7"),
        BrushOf("#6FD18B"));

    public static void Install(Application application)
    {
        ArgumentNullException.ThrowIfNull(application);
        var resources = application.Resources;

        resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri(
                "pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml",
                UriKind.Absolute)
        });

        var palette = For(IsSystemDarkTheme);
        resources["AccentButtonStyle"] = ButtonStyle(palette.Accent, Brushes.White, palette.Accent);
        resources["BorderlessButtonStyle"] = ButtonStyle(Brushes.Transparent, palette.Text, Brushes.Transparent);
        resources["TitleBarDefaultButtonStyle"] = ButtonStyle(Brushes.Transparent, palette.Text, Brushes.Transparent);
        resources["TitleBarDefaultCloseButtonStyle"] = ButtonStyle(Brushes.Transparent, palette.Text, Brushes.Transparent);
        resources["CaptionTextBlockStyle"] = TextStyle(13, FontWeights.SemiBold, palette.Text);
        resources["BodyTextBlockStyle"] = TextStyle(14, FontWeights.Normal, palette.Text);
        resources["BodyStrongTextBlockStyle"] = TextStyle(14, FontWeights.SemiBold, palette.Text);
        resources["SubtitleTextBlockStyle"] = TextStyle(20, FontWeights.SemiBold, palette.Text);
        resources["TitleTextBlockStyle"] = TextStyle(28, FontWeights.SemiBold, palette.Text);
        resources["TitleLargeTextBlockStyle"] = TextStyle(36, FontWeights.SemiBold, palette.Text);
        resources["DisplayTextBlockStyle"] = TextStyle(48, FontWeights.SemiBold, palette.Text);
        resources["ColumnHeaderFocusVisualStyle"] = new Style(typeof(Control));
        resources["ControlContentThemeFontSize"] = 14d;
        resources["SampleText"] = "A Reactor-rendered sample value";
        resources["SampleText2"] = "A second sample value";
    }

    private static Brush FindBrush(Application application, object key, Brush fallback) =>
        application.TryFindResource(key) as Brush ?? fallback;

    private static Style ButtonStyle(Brush background, Brush foreground, Brush border)
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, background));
        style.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        return style;
    }

    private static Style TextStyle(double size, FontWeight weight, Brush foreground)
    {
        var style = new Style(typeof(System.Windows.Controls.TextBlock));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.FontSizeProperty, size));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.FontWeightProperty, weight));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.ForegroundProperty, foreground));
        return style;
    }

    private static SolidColorBrush BrushOf(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)!);
        brush.Freeze();
        return brush;
    }
}
