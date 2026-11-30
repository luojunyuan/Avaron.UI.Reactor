using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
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
    Brush NavigationSelection,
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
            Window = FindOpaqueBrush(application, "SolidBackgroundFillColorBaseBrush", fallback.Window),
            Sidebar = Brushes.Transparent,
            Surface = FindBrush(application, "LayerFillColorDefaultBrush", fallback.Surface),
            SurfaceAlt = FindBrush(application, "ControlFillColorSecondaryBrush", fallback.SurfaceAlt),
            NavigationSelection = FindBrush(application, "ControlFillColorDefaultBrush", fallback.NavigationSelection),
            Border = FindBrush(application, "CardStrokeColorDefaultBrush", fallback.Border),
            Text = FindBrush(application, "TextFillColorPrimaryBrush", fallback.Text),
            Muted = FindBrush(application, "TextFillColorSecondaryBrush", fallback.Muted),
            Accent = FindBrush(application, SystemColors.AccentColorBrushKey, fallback.Accent)
        };
    }

    public static GalleryPalette Light { get; } = new(
        BrushOf("#F3F3F3"),
        Brushes.Transparent,
        BrushOf("#FFFFFF"),
        BrushOf("#F6F6F6"),
        BrushOf("#E5E5E5"),
        BrushOf("#1A1A1A"),
        BrushOf("#616161"),
        BrushOf("#005FB8"),
        BrushOf("#E5F1FB"),
        BrushOf("#E5E5E5"),
        BrushOf("#F5F5F5"),
        BrushOf("#242424"),
        BrushOf("#16803C"));

    public static GalleryPalette Dark { get; } = new(
        BrushOf("#202020"),
        Brushes.Transparent,
        BrushOf("#292728"),
        BrushOf("#1F1D1E"),
        BrushOf("#3C383A"),
        BrushOf("#F5F3F4"),
        BrushOf("#C1BFC0"),
        BrushOf("#F2B5CB"),
        BrushOf("#383034"),
        BrushOf("#323232"),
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
        var gallerySurfaceBorderStyle = new Style(typeof(System.Windows.Controls.Border));
        gallerySurfaceBorderStyle.Setters.Add(new Setter(
            System.Windows.Controls.Border.BackgroundProperty,
            new DynamicResourceExtension("LayerFillColorDefaultBrush")));
        resources["GallerySurfaceBorderStyle"] = gallerySurfaceBorderStyle;
        var defaultButtonStyle = application.TryFindResource("DefaultButtonStyle") as Style;
        var borderlessButtonStyle = BorderlessButtonStyle(application, palette);
        resources["AccentButtonStyle"] = AccentButtonStyle(defaultButtonStyle, palette);
        resources["BorderlessButtonStyle"] = borderlessButtonStyle;
        resources["CompactBorderlessButtonStyle"] = CompactBorderlessButtonStyle(borderlessButtonStyle);
        resources["TitleBarDefaultButtonStyle"] = TitleBarButtonStyle(borderlessButtonStyle);
        resources["TitleBarDefaultCloseButtonStyle"] = TitleBarCloseButtonStyle(application, borderlessButtonStyle);
        resources["CaptionTextBlockStyle"] = TextStyle(12, FontWeights.Normal, palette.Text);
        resources["BodyTextBlockStyle"] = TextStyle(14, FontWeights.Normal, palette.Text);
        resources["BodyStrongTextBlockStyle"] = TextStyle(14, FontWeights.SemiBold, palette.Text);
        resources["SubtitleTextBlockStyle"] = TextStyle(20, FontWeights.SemiBold, palette.Text);
        resources["TitleTextBlockStyle"] = TextStyle(28, FontWeights.SemiBold, palette.Text);
        resources["TitleLargeTextBlockStyle"] = TextStyle(40, FontWeights.SemiBold, palette.Text);
        resources["DisplayTextBlockStyle"] = TextStyle(68, FontWeights.SemiBold, palette.Text);
        resources["ColumnHeaderFocusVisualStyle"] = new Style(typeof(Control));
        resources["ControlContentThemeFontSize"] = 14d;
        resources["SampleText"] = "A Reactor-rendered sample value";
        resources["SampleText2"] = "A second sample value";
    }

    private static Brush FindBrush(Application application, object key, Brush fallback) =>
        application.TryFindResource(key) as Brush ?? fallback;

    private static Brush FindOpaqueBrush(Application application, object key, Brush fallback)
    {
        if (application.TryFindResource(key) is not SolidColorBrush source)
        {
            return fallback;
        }

        var color = source.Color;
        var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static Style AccentButtonStyle(Style? defaultButtonStyle, GalleryPalette palette)
    {
        var style = CreateButtonStyle(defaultButtonStyle);
        style.Setters.Add(new Setter(Control.BackgroundProperty, palette.Accent));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, palette.Accent));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        return style;
    }

    private static Style BorderlessButtonStyle(Application application, GalleryPalette palette)
    {
        var style = new Style(typeof(Button));
        var cornerRadius = application.TryFindResource("ControlCornerRadius") is CornerRadius resourceRadius
            ? resourceRadius
            : new CornerRadius(4);
        style.Setters.Add(new Setter(Control.MinWidthProperty, 48d));
        style.Setters.Add(new Setter(Control.MinHeightProperty, 32d));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(System.Windows.Controls.Border.CornerRadiusProperty, cornerRadius));
        style.Setters.Add(new Setter(Control.ForegroundProperty, palette.Text));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(Control.TemplateProperty, BorderlessButtonTemplate()));
        style.Triggers.Add(BackgroundTrigger(
            FindBrush(application, "ControlAltFillColorTertiaryBrush", palette.SurfaceAlt),
            UIElement.IsMouseOverProperty));
        style.Triggers.Add(BackgroundTrigger(
            FindBrush(application, "ControlAltFillColorQuarternaryBrush", palette.SurfaceAlt),
            ButtonBase.IsPressedProperty));
        return style;
    }

    private static ControlTemplate BorderlessButtonTemplate()
    {
        var border = new FrameworkElementFactory(typeof(System.Windows.Controls.Border), "EnclosingBorder");
        border.SetValue(System.Windows.Controls.Border.BackgroundProperty,
            new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(System.Windows.Controls.Border.BorderBrushProperty,
            new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(System.Windows.Controls.Border.BorderThicknessProperty,
            new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty,
            new TemplateBindingExtension(System.Windows.Controls.Border.CornerRadiusProperty));
        border.SetValue(UIElement.SnapsToDevicePixelsProperty,
            new TemplateBindingExtension(UIElement.SnapsToDevicePixelsProperty));

        var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
        contentPresenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,
            new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        contentPresenter.SetValue(FrameworkElement.VerticalAlignmentProperty,
            new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        contentPresenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        contentPresenter.SetValue(UIElement.SnapsToDevicePixelsProperty,
            new TemplateBindingExtension(UIElement.SnapsToDevicePixelsProperty));
        border.AppendChild(contentPresenter);

        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    private static Style CompactBorderlessButtonStyle(Style borderlessButtonStyle)
    {
        var style = CreateButtonStyle(borderlessButtonStyle);
        style.Setters.Add(new Setter(Control.MinWidthProperty, 0d));
        style.Setters.Add(new Setter(Control.MinHeightProperty, 0d));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        return style;
    }

    private static Style TitleBarButtonStyle(Style borderlessButtonStyle)
    {
        var style = CreateButtonStyle(borderlessButtonStyle);
        style.Setters.Add(new Setter(WindowChrome.IsHitTestVisibleInChromeProperty, true));
        style.Setters.Add(new Setter(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(0)));
        return style;
    }

    private static Style TitleBarCloseButtonStyle(Application application, Style borderlessButtonStyle)
    {
        var style = CreateButtonStyle(borderlessButtonStyle);
        style.Setters.Add(new Setter(WindowChrome.IsHitTestVisibleInChromeProperty, true));
        style.Setters.Add(new Setter(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(0)));
        var trigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        trigger.Setters.Add(new Setter(Control.BackgroundProperty, BrushOf("#C42B1C")));
        trigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Triggers.Add(trigger);
        return style;
    }

    private static Trigger BackgroundTrigger(Brush background, DependencyProperty property)
    {
        var trigger = new Trigger { Property = property, Value = true };
        trigger.Setters.Add(new Setter(Control.BackgroundProperty, background));
        return trigger;
    }

    private static Style CreateButtonStyle(Style? basedOn) =>
        basedOn is null ? new Style(typeof(Button)) : new Style(typeof(Button), basedOn);

    private static Style TextStyle(double size, FontWeight weight, Brush foreground)
    {
        var style = new Style(typeof(System.Windows.Controls.TextBlock));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.FontSizeProperty, size));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.FontWeightProperty, weight));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.ForegroundProperty, foreground));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        style.Setters.Add(new Setter(System.Windows.Controls.TextBlock.LineStackingStrategyProperty, LineStackingStrategy.MaxHeight));
        return style;
    }

    private static SolidColorBrush BrushOf(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)!);
        brush.Freeze();
        return brush;
    }
}
