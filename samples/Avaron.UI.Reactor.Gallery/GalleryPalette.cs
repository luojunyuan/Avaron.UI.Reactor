using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
    public static GalleryPalette For(bool isDark) => isDark ? Dark : Light;

    public static GalleryPalette Light { get; } = new(
        BrushOf("#F5F7FA"),
        BrushOf("#F0F3F7"),
        BrushOf("#FFFFFF"),
        BrushOf("#F8FAFC"),
        BrushOf("#DCE2E9"),
        BrushOf("#20252B"),
        BrushOf("#626D79"),
        BrushOf("#1268D3"),
        BrushOf("#E7F1FF"),
        BrushOf("#171B22"),
        BrushOf("#E8EDF4"),
        BrushOf("#16803C"));

    public static GalleryPalette Dark { get; } = new(
        BrushOf("#17191E"),
        BrushOf("#14161A"),
        BrushOf("#202329"),
        BrushOf("#282C33"),
        BrushOf("#3B414B"),
        BrushOf("#F1F3F6"),
        BrushOf("#ADB5C0"),
        BrushOf("#8AB4F8"),
        BrushOf("#25364D"),
        BrushOf("#111419"),
        BrushOf("#E5EAF2"),
        BrushOf("#6FD18B"));

    public static void Install(Application application)
    {
        ArgumentNullException.ThrowIfNull(application);
        // Theme and compatibility resources are authored as ordinary C# objects.
        var resources = application.Resources;
        resources["AccentButtonStyle"] = ButtonStyle(Light.Accent, Brushes.White, Light.Accent);
        resources["BorderlessButtonStyle"] = ButtonStyle(Brushes.Transparent, Light.Text, Brushes.Transparent);
        resources["TitleBarDefaultButtonStyle"] = ButtonStyle(Brushes.Transparent, Light.Text, Brushes.Transparent);
        resources["TitleBarDefaultCloseButtonStyle"] = ButtonStyle(Brushes.Transparent, Light.Text, Brushes.Transparent);
        resources["CaptionTextBlockStyle"] = TextStyle(13, FontWeights.SemiBold, Light.Text);
        resources["BodyTextBlockStyle"] = TextStyle(14, FontWeights.Normal, Light.Text);
        resources["BodyStrongTextBlockStyle"] = TextStyle(14, FontWeights.SemiBold, Light.Text);
        resources["SubtitleTextBlockStyle"] = TextStyle(20, FontWeights.SemiBold, Light.Text);
        resources["TitleTextBlockStyle"] = TextStyle(28, FontWeights.SemiBold, Light.Text);
        resources["TitleLargeTextBlockStyle"] = TextStyle(36, FontWeights.SemiBold, Light.Text);
        resources["DisplayTextBlockStyle"] = TextStyle(48, FontWeights.SemiBold, Light.Text);
        resources["ColumnHeaderFocusVisualStyle"] = new Style(typeof(Control));

        resources["ControlFillColorDefaultBrush"] = BrushOf("#F5F7FA");
        resources["ControlFillColorSecondaryBrush"] = BrushOf("#E9EEF4");
        resources["ControlAltFillColorSecondaryBrush"] = BrushOf("#E4EAF1");
        resources["ControlElevationBorderBrush"] = BrushOf("#CCD4DE");
        resources["OverlayCornerRadius"] = new CornerRadius(12);
        resources["ControlCornerRadius"] = new CornerRadius(8);
        resources["SampleText"] = "A Reactor-rendered sample value";
        resources["SampleText2"] = "A second sample value";

        // The source Gallery's accent examples now resolve through C# resources too.
        resources[SystemColors.AccentColorDark3BrushKey] = BrushOf("#073B78");
        resources[SystemColors.AccentColorDark2BrushKey] = BrushOf("#0A4E9B");
        resources[SystemColors.AccentColorDark1BrushKey] = BrushOf("#0E5CB7");
        resources[SystemColors.AccentColorBrushKey] = BrushOf("#1268D3");
        resources[SystemColors.AccentColorLight1BrushKey] = BrushOf("#4B91E8");
        resources[SystemColors.AccentColorLight2BrushKey] = BrushOf("#8BB8F1");
        resources[SystemColors.AccentColorLight3BrushKey] = BrushOf("#C8DDF8");
    }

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
