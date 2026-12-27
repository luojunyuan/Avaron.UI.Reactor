using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Avaron.UI.Reactor;
using Microsoft.Win32;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Gallery;

internal static partial class GalleryPages
{
    private sealed record GalleryPerson(string FirstName, string LastName, string Company)
    {
        public string Name => FirstName + " " + LastName;
    }

    private sealed record GalleryProduct(
        int ProductId,
        int ProductCode,
        string ProductName,
        string QuantityPerUnit,
        double UnitPrice,
        int UnitsInStock);

    private sealed class GalleryValidatedTextValue
    {
        public string Value { get; set; } = string.Empty;
    }

    private sealed class GalleryAlphabeticValidationRule : ValidationRule
    {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo)
        {
            if (value is not string text || text.Length == 0 ||
                text.All(character => character is >= 'a' and <= 'z' or >= 'A' and <= 'Z'))
            {
                return ValidationResult.ValidResult;
            }

            return new ValidationResult(false, "Only English alphabetic characters (a-z, A-Z) are allowed.");
        }
    }

    public static Element Build(
        GalleryEntry? entry,
        string activeId,
        GalleryPalette palette,
        ThemeMode themeMode,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo,
        Action<string> navigate,
        Action<ThemeMode> setThemeMode,
        Ref<FrameworkElement?> homeTileScrollViewerRef,
        (double HorizontalOffset, double ScrollableWidth) homeTileScrollMetrics,
        Action<double> scrollHomeTiles,
        Action<ScrollChangedEventArgs> updateHomeTileScrollMetrics)
    {
        if (StringComparer.Ordinal.Equals(activeId, "Settings") || entry is null)
        {
            return AlignedSettingsPage(palette, themeMode, setThemeMode);
        }

        if (StringComparer.Ordinal.Equals(activeId, "Home") ||
            StringComparer.Ordinal.Equals(entry.PageName, "DashboardPage"))
        {
            return HomePage(
                palette,
                navigate,
                homeTileScrollViewerRef,
                homeTileScrollMetrics,
                scrollHomeTiles,
                updateHomeTileScrollMetrics);
        }

        if (StringComparer.Ordinal.Equals(entry.PageName, "AllSamplesPage"))
        {
            return AlignedAllControlsPage(palette, navigate);
        }

        if (StringComparer.Ordinal.Equals(entry.PageName, "UserDashboardPage"))
        {
            return AlignedUserDashboardPage(palette, demoState, changeDemo);
        }

        if (StringComparer.Ordinal.Equals(entry.PageName, "WhatsNewPage"))
        {
            return AlignedWhatsNewPage(entry, palette, demoState, changeDemo, navigate);
        }

        if (entry.PageName is "ColorsPage" or "TypographyPage" or "SpacingPage" or "GeometryPage" or "IconsPage")
        {
            return AlignedDesignGuidePage(entry, palette, demoState, changeDemo);
        }

        var samples = GalleryCodeSampleCatalog.ForPage(entry.PageName);
        if (samples.Count > 0)
        {
            return AlignedSamplePage(entry, samples, palette, demoState, changeDemo);
        }

        return entry.Items.Count > 0
            ? AlignedCategoryPage(entry, palette, navigate)
            : AlignedDesignGuidePage(entry, palette, demoState, changeDemo);
    }

    private static Element HomePage(
        GalleryPalette palette,
        Action<string> navigate,
        Ref<FrameworkElement?> tileScrollViewerRef,
        (double HorizontalOffset, double ScrollableWidth) tileScrollMetrics,
        Action<double> scrollTiles,
        Action<ScrollChangedEventArgs> onTileScrollChanged)
    {
        var wallpaper = LoadImage("Assets/win11-dashboard.light.png");
        Brush wallpaperBrush = wallpaper is null
            ? palette.Surface
            : new ImageBrush(wallpaper) { Stretch = Stretch.UniformToFill };
        if (wallpaperBrush.CanFreeze)
        {
            wallpaperBrush.Freeze();
        }

        var fadeMask = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        fadeMask.GradientStops.Add(new GradientStop(Colors.Black, 0.6));
        fadeMask.GradientStops.Add(new GradientStop(Colors.Transparent, 0.9));
        fadeMask.Freeze();

        var heroBackground = WpfNativeControlBuilder.Create<Border>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Border.Background), wallpaperBrush),
                    Set(nameof(UIElement.OpacityMask), fadeMask),
                    Set(nameof(System.Windows.Controls.Border.CornerRadius), new CornerRadius(8, 0, 0, 0))
                ]);

        var hero = VStack(0,
                Text("Avaron.UI.Reactor · .NET 11", 20, FontWeights.SemiBold, Brushes.Black, TextWrapping.NoWrap)
                    .Margin(new Thickness(0, 0, 0, 2)),
                Text("WPF Gallery", 40, FontWeights.SemiBold, Brushes.Black, TextWrapping.NoWrap)
                    .Margin(new Thickness(0, 0, 0, 8)),
                Border(
                    Text("A collection of controls, guidelines and samples to build great WPF applications",
                            14,
                            FontWeights.SemiBold,
                            Brushes.Black),
                    background: Brushes.Transparent,
                    cornerRadius: new CornerRadius(8),
                    padding: new Thickness(0, 8, 12, 8))
                    .MaxWidth(300)
                    .HorizontalAlignment(HorizontalAlignment.Left))
            .Margin(new Thickness(36, 48, 0, 0))
            .HorizontalAlignment(HorizontalAlignment.Left)
            .VerticalAlignment(VerticalAlignment.Top);

        var homeTileStyle = HomeTileButtonStyle(palette);
        var tileScrollViewer = WpfNativeControlBuilder.Create<ScrollViewer>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ScrollViewer.HorizontalScrollBarVisibility), ScrollBarVisibility.Hidden),
                    Set(nameof(System.Windows.Controls.ScrollViewer.VerticalScrollBarVisibility), ScrollBarVisibility.Disabled),
                    Set(nameof(System.Windows.Controls.ScrollViewer.CanContentScroll), false)
                ],
                children:
                [
                    HStack(0,
                        HomeTile(
                            "Getting started",
                            "An overview of app development options, tools, and samples.",
                            GalleryImage("Assets/AppIcons/WPFGallery_48px.png"),
                            palette,
                            new Thickness(24, 0, 6, 0),
                            homeTileStyle,
                            OpenLink("https://learn.microsoft.com/windows/apps/get-started/")),
                        HomeTile(
                            "Windows design",
                            "Design guidelines and toolkits for creating native app experiences.",
                            GalleryImage("Assets/HomeHeaderTiles/Header-WindowsDesign.png"),
                            palette,
                            default,
                            homeTileStyle,
                            OpenLink("https://learn.microsoft.com/windows/apps/design/")),
                        HomeTile(
                            "WPF GitHub",
                            "A robust UI framework for your desktop applications.",
                            GitHubIcon(palette),
                            palette,
                            default,
                            homeTileStyle,
                            OpenLink("https://github.com/dotnet/wpf")),
                        HomeTile(
                            "Code samples",
                            "Find WPF samples that demonstrate specific tasks, features, and APIs.",
                            GitHubIcon(palette),
                            palette,
                            default,
                            homeTileStyle,
                            OpenLink("https://github.com/microsoft/WPF-Samples")),
                        HomeTile(
                            "Partner Center",
                            "Upload your app to the Store.",
                            GalleryImage("Assets/HomeHeaderTiles/Header-Store.dark.png"),
                            palette,
                            default,
                            homeTileStyle,
                            OpenLink("https://developer.microsoft.com/windows/")))
                ],
                events:
                [
                    WpfNativeControlBuilder.On<ScrollViewer, ScrollChangedEventArgs>(
                        "ScrollChanged",
                        (_, args) => onTileScrollChanged(args))
                ])
            .WithElementRef(tileScrollViewerRef);

        var scrollButtonStyle = TileGalleryScrollButtonStyle();
        var showScrollBack = tileScrollMetrics.HorizontalOffset > 0.5;
        var showScrollForward = tileScrollMetrics.ScrollableWidth > tileScrollMetrics.HorizontalOffset + 0.5;
        var tiles = Grid(
                [new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                tileScrollViewer.GridCell(0, 0),
                TileGalleryScrollButton(
                        "\uEDD9",
                        "Scroll left",
                        showScrollBack,
                        scrollButtonStyle,
                        palette,
                        () => scrollTiles(-210))
                    .GridCell(0, 0)
                    .HorizontalAlignment(HorizontalAlignment.Left)
                    .Margin(new Thickness(8, -16, 0, 0)),
                TileGalleryScrollButton(
                        "\uEDDA",
                        "Scroll right",
                        showScrollForward,
                        scrollButtonStyle,
                        palette,
                        () => scrollTiles(210))
                    .GridCell(0, 0)
                    .HorizontalAlignment(HorizontalAlignment.Right)
                    .Margin(new Thickness(0, -16, 8, 0)))
            .Height(220);

        var overviewEntries = GalleryCatalog.Entries
            .Where(static entry => entry.IsGroup &&
                entry.Items.Count > 0 &&
                !StringComparer.Ordinal.Equals(entry.UniqueId, "Design Guidance") &&
                !StringComparer.Ordinal.Equals(entry.UniqueId, "Samples"))
            .ToArray();
        var overviewCards = CatalogTiles(overviewEntries, palette, navigate, new Thickness(-10, 10, 10, 10));

        var recentlyUpdated = GalleryCatalog.Entries
            .SelectMany(static entry => new[] { entry }.Concat(entry.Items))
            .Where(static entry => entry.IsNew || entry.IsUpdated)
            .ToArray();
        var recentCards = CatalogTiles(recentlyUpdated, palette, navigate, new Thickness(-8, 10, 10, 10));
        var sections = VStack(0,
                Text("Overview", 16, FontWeights.SemiBold, palette.Text),
                overviewCards,
                Text("Recently added and updated", 16, FontWeights.SemiBold, palette.Text),
                recentCards)
            .Margin(new Thickness(32, 24, 0, 0));

        return ScrollViewer(
                Grid(
                    [new GridLength(1, GridUnitType.Star)],
                    [new GridLength(220), new GridLength(220), GridLength.Auto],
                    heroBackground.GridCell(0, 0, rowSpan: 2),
                    hero.GridCell(0, 0),
                    tiles.GridCell(1, 0),
                    sections.GridCell(2, 0)))
            .Margin(new Thickness(-24, -16, -24, 12));
    }

    private static Element HomeTile(
        string title,
        string description,
        Element icon,
        GalleryPalette palette,
        Thickness margin,
        Style style,
        Action onClick)
    {
        var content = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(56), new GridLength(1, GridUnitType.Star)],
            Glyph("\uE8A7", palette.Text, 16, HorizontalAlignment.Right, VerticalAlignment.Bottom)
                .GridCell(0, 0, rowSpan: 3)
                .Margin(new Thickness(-12)),
            icon
                .HorizontalAlignment(HorizontalAlignment.Left)
                .VerticalAlignment(VerticalAlignment.Top)
                .GridCell(0, 0),
            VStack(0,
                    Text(title, 18, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                        .Margin(new Thickness(0, 0, 0, 8)),
                    TextWithTrimming(description, 12, palette.Text))
                .Margin(new Thickness(0, 16, 0, 0))
                .GridCell(1, 0));

        var button = WpfNativeControlBuilder.Create<Button>(
                properties:
                [
                    Set(nameof(Control.Style), style),
                    Set("AutomationProperties.Name", title + ". " + description)
                ],
                children: [content],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())
                ])
            .Margin(new Thickness(6));

        return Grid(
                [new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                button)
            .Width(198)
            .Height(220)
            .Margin(margin);
    }

    private static Element GalleryImage(string relativePath) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Image.Source), LoadImage(relativePath)),
                    Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform)
                ])
            .Width(52)
            .Height(52);

    private static Action OpenLink(string url) =>
        () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private static Element GitHubIcon(GalleryPalette palette)
    {
        const string geometryData = "M21.7999992370605,0L19.220495223999,0.26007080078125 16.81787109375,1.00595712661743 14.6436157226563,2.18616962432861 12.7492189407349,3.74921894073486 11.1861696243286,5.64361572265625 10.0059566497803,7.81787109375 9.26007080078125,10.2204961776733 9,12.8000001907349 9.65248012542725,16.8459720611572 11.4694375991821,20.3591785430908 14.2401514053345,23.1291217803955 17.7539005279541,24.9453010559082 18.4305686950684,24.8080005645752 18.6273498535156,24.3296756744385 18.6207065582275,23.4247951507568 18.609375,21.9468746185303 16.4340572357178,22.0373229980469 15.1187467575073,21.4822216033936 14.4708204269409,20.7821025848389 14.2976503372192,20.4375 13.8297338485718,19.5214366912842 13.3685493469238,18.947265625 12.8765497207642,18.5656261444092 12.3995819091797,18.1091804504395 12.4844465255737,17.87890625 12.7874250411987,17.7974605560303 12.9647998809814,17.7875003814697 13.8134965896606,18.0311241149902 14.4276065826416,18.4802703857422 14.8007507324219,18.9127178192139 14.926549911499,19.1062507629395 15.8880548477173,20.1437015533447 16.9443283081055,20.494140625 17.9229640960693,20.416259765625 18.6515502929688,20.1687507629395 18.9645938873291,19.1242198944092 19.4640502929688,18.4593753814697 17.3543262481689,18.0241260528564 15.4833002090454,17.014066696167 14.1450357437134,15.1450166702271 13.6336002349854,12.1328001022339 13.9853601455688,10.2268438339233 14.9500007629395,8.69764995574951 14.7027282714844,7.54188776016235 14.7441072463989,6.53565359115601 15.0765495300293,5.30859994888306 15.2825078964233,5.28076791763306 15.9191312789917,5.34375619888306 17.0145378112793,5.71729135513306 18.596851348877,6.62109994888306 21.799976348877,6.19062519073486 25.004674911499,6.62265014648438 26.5845413208008,5.71818733215332 27.6791000366211,5.34472513198853 28.315746307373,5.28210020065308 28.5218753814697,5.31015014648438 28.8556652069092,6.53784370422363 28.8976573944092,7.5438346862793 28.6499996185303,8.69764995574951 29.6154251098633,10.2268533706665 29.9656257629395,12.1328001022339 29.453296661377,15.1497011184692 28.1123065948486,17.0164012908936 26.2366523742676,18.020601272583 24.120325088501,18.4500007629395 24.7275562286377,19.3355484008789 24.9890747070313,20.8187503814697 24.9804744720459,23.0584030151367 24.9718742370605,24.3312511444092 25.1693305969238,24.8128852844238 25.8531246185303,24.9453010559082 29.3641395568848,23.1273632049561 32.1326217651367,20.3568344116211 33.948070526123,16.8442134857178 34.5999984741211,12.8000001907349 34.3399276733398,10.2204961776733 33.5940399169922,7.81787109375 32.4138298034668,5.64361572265625 30.8507804870605,3.74921894073486 28.9563827514648,2.18616962432861 26.7821273803711,1.00595712661743 24.3795032501221,0.26007080078125 21.7999992370605,0z";
        var path = WpfNativeControlBuilder.Create<System.Windows.Shapes.Path>(properties:
        [
            Set(nameof(System.Windows.Shapes.Path.Data), Geometry.Parse(geometryData)),
            Set(nameof(System.Windows.Shapes.Path.Fill), palette.Text)
        ]);
        return WpfNativeControlBuilder.Create<Viewbox>(
                children: [path])
            .Height(52)
            .Margin(new Thickness(-20, 0, 0, 0));
    }

    private static Style HomeTileButtonStyle(GalleryPalette palette)
    {
        var defaultStyle = Application.Current?.TryFindResource("DefaultButtonStyle") as Style;
        var style = defaultStyle is null ? new Style(typeof(Button)) : new Style(typeof(Button), defaultStyle);
        style.Setters.Add(new Setter(Control.BackgroundProperty, AcrylicTileBackground(palette, 0.8)));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, palette.Border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(8)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(24)));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch));
        style.Triggers.Add(TileBackgroundTrigger(palette, 0.9, UIElement.IsMouseOverProperty));
        style.Triggers.Add(TileBackgroundTrigger(palette, 1.0, ButtonBase.IsPressedProperty));
        return style;
    }

    private static Style TileGalleryScrollButtonStyle()
    {
        var defaultStyle = Application.Current?.TryFindResource("DefaultButtonStyle") as Style;
        var style = defaultStyle is null ? new Style(typeof(Button)) : new Style(typeof(Button), defaultStyle);
        style.Setters.Add(new Setter(Control.WidthProperty, 16d));
        style.Setters.Add(new Setter(Control.HeightProperty, 38d));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(4)));
        return style;
    }

    private static Element TileGalleryScrollButton(
        string glyph,
        string label,
        bool isVisible,
        Style style,
        GalleryPalette palette,
        Action onClick) =>
        WpfNativeControlBuilder.Create<Button>(
                properties:
                [
                    Set(nameof(Control.Style), style),
                    Set("AutomationProperties.Name", label),
                    Set("ToolTip", label)
                ],
                children: [Glyph(glyph, palette.Text, 8)],
                events: [WpfNativeControlBuilder.On<Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .IsVisible(isVisible)
            .VerticalAlignment(VerticalAlignment.Center);

    private static Trigger TileBackgroundTrigger(GalleryPalette palette, double opacity, DependencyProperty property)
    {
        var trigger = new Trigger { Property = property, Value = true };
        trigger.Setters.Add(new Setter(Control.BackgroundProperty, AcrylicTileBackground(palette, opacity)));
        return trigger;
    }

    private static Brush AcrylicTileBackground(GalleryPalette palette, double opacity)
    {
        var fallback = palette.SurfaceAlt is SolidColorBrush fallbackBrush
            ? fallbackBrush.Color
            : Colors.DimGray;
        var resource = Application.Current?.TryFindResource("AcrylicBackgroundFillColorDefault");
        var color = resource switch
        {
            Color resourceColor => resourceColor,
            SolidColorBrush resourceBrush => resourceBrush.Color,
            _ => fallback
        };
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static Element TextWithTrimming(string text, double fontSize, Brush foreground) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
        [
            Set(nameof(System.Windows.Controls.TextBlock.Text), text),
            Set(nameof(System.Windows.Controls.TextBlock.FontSize), fontSize),
            Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
            Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
            Set(nameof(System.Windows.Controls.TextBlock.TextTrimming), TextTrimming.CharacterEllipsis),
            Set(nameof(System.Windows.Controls.TextBlock.LineStackingStrategy), LineStackingStrategy.MaxHeight)
        ]);
    private static Element SettingsPage(
        GalleryPalette palette,
        bool isDarkTheme,
        Action<bool> setIsDarkTheme,
        Action resetDemo)
    {
        return VStack(20,
            PageHeading("Settings", "Adjust the Gallery shell. These options are also implemented with Reactor controls.", palette),
            Border(
                VStack(16,
                    Text("Appearance", 18, FontWeights.SemiBold, palette.Text),
                    new CheckBoxElement("Use dark theme", isDarkTheme, value => setIsDarkTheme(value == true)),
                    Text("Theme changes update the Gallery palette and all currently rendered pages.", 13, foreground: palette.Muted)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(20)),
            Border(
                VStack(14,
                    Text("Demo state", 18, FontWeights.SemiBold, palette.Text),
                    Text("Reset values changed in the live control previews.", 13, foreground: palette.Muted),
                    ActionButton("Reset all previews", resetDemo, palette)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(20)),
            Border(
                VStack(8,
                    Text("About this Gallery", 18, FontWeights.SemiBold, palette.Text),
                    Text("Avaron.UI.Reactor · .NET 11 · WPF", 14, foreground: palette.Accent),
                    Text("Gallery pages, examples, and interactions are all rendered as C# Reactor components.", 13, foreground: palette.Muted)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(20)));
    }

    private static Element AllControlsPage(GalleryPalette palette, Action<string> navigate)
    {
        var entries = GalleryCatalog.Entries
            .Where(static entry => !StringComparer.Ordinal.Equals(entry.UniqueId, "Samples"))
            .SelectMany(static entry => entry.Items)
            .ToArray();

        return VStack(0,
            PageHeading("All Controls", string.Empty, palette)
                .Margin(new Thickness(0, 0, 0, 40)),
            CatalogTiles(entries, palette, navigate, new Thickness(-2, 10, 10, 10)));
    }

    private static Element CategoryPage(GalleryEntry entry, GalleryPalette palette, Action<string> navigate) =>
        VStack(0,
            PageHeading(entry.Title, entry.Description, palette)
                .Margin(new Thickness(0, 0, 0, 40)),
            CatalogTiles(entry.Items, palette, navigate));

    private static Element CatalogTiles(
        IReadOnlyList<GalleryEntry> entries,
        GalleryPalette palette,
        Action<string> navigate,
        Thickness? panelMargin = null)
    {
        var cards = entries
            .Select(entry => NavigationCard(entry, palette, () => navigate(entry.UniqueId)))
            .ToArray();

        return WpfNativeControlBuilder.Create<WrapPanel>(
            properties:
            [
                Set(nameof(WrapPanel.Orientation), Orientation.Horizontal)
            ],
            children: cards)
            .Margin(panelMargin ?? new Thickness(10));
    }

    private static Element NavigationCard(GalleryEntry entry, GalleryPalette palette, Action onClick)
    {
        Element image = string.IsNullOrWhiteSpace(entry.ImagePath)
            ? Glyph(entry.IconGlyph, palette.Text, 50).Width(50).Height(50)
            : GalleryImage(entry.ImagePath).Width(50).Height(50);
        var content = HStack(0,
            image.Margin(new Thickness(0, 0, 8, 0)),
            VStack(0,
                Text(entry.Title, 14, FontWeights.SemiBold, palette.Text, TextWrapping.NoWrap)
                    .Margin(new Thickness(10, 0, 0, 0)),
                Text(entry.Description, 12, foreground: palette.Muted, wrapping: TextWrapping.Wrap)
                    .Width(240)
                    .Margin(new Thickness(10, 0, 0, 0))));

        var properties = new List<WpfNamedProperty>();
        if (Application.Current?.TryFindResource("DefaultButtonStyle") is Style buttonStyle)
        {
            properties.Add(Set(nameof(Control.Style), buttonStyle));
        }

        properties.Add(Set(nameof(Control.HorizontalContentAlignment), HorizontalAlignment.Left));
        properties.Add(Set(nameof(Control.Padding), new Thickness(20, 10, 20, 10)));
        properties.Add(Set("AutomationProperties.Name", $"{entry.Title}Page. {entry.Description}"));

        return WpfNativeControlBuilder.Create<Button>(
                properties: properties,
                children: [content],
                events: [WpfNativeControlBuilder.On<Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Width(360)
            .Height(90)
            .Margin(new Thickness(7));
    }

    private static Element DesignGuidePage(GalleryEntry entry, GalleryPalette palette)
    {
        var title = entry.Title;
        Element content = StringComparer.Ordinal.Equals(entry.PageName, "ColorsPage")
            ? ColorGuide(palette)
            : StringComparer.Ordinal.Equals(entry.PageName, "SpacingPage")
                ? SpacingGuide(palette)
                : StringComparer.Ordinal.Equals(entry.PageName, "IconsPage")
                    ? IconGuide(palette)
                    : GenericGuide(entry, palette);
        return VStack(20,
            PageHeading(title, string.IsNullOrWhiteSpace(entry.Description)
                ? "A design guide composed with Reactor elements."
                : entry.Description, palette),
            content);
    }

    private static Element SamplePage(
        GalleryEntry entry,
        IReadOnlyList<GalleryCodeSample> samples,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var cards = samples.Select((sample, index) => SampleCard(entry, sample, index, palette, demoState, changeDemo))
            .Cast<Element?>().ToArray();
        return VStack(20,
            [
                PageHeading(entry.Title,
                    string.IsNullOrWhiteSpace(entry.Description)
                        ? "Try the live control, then inspect or copy the C# built with Avaron.UI.Reactor."
                        : entry.Description,
                    palette),
                .. cards
            ]);
    }

    private static Element SampleCard(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var codeLines = sample.Code.Count(static character => character == '\n') + 1;
        var codeHeight = Math.Clamp(48 + codeLines * 15, 112, 280);
        var copyKey = $"copy:{index}";
        var wasCopied = demoState.Get(entry.PageName, copyKey, false);
        var copyButton = ActionButton(wasCopied ? "Copied" : "Copy C#", () =>
        {
            try
            {
                Clipboard.SetText(sample.Code);
                changeDemo(entry.PageName, copyKey, true);
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                changeDemo(entry.PageName, copyKey, false);
            }
        }, palette);
        var codeView = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBox.Text), sample.Code.TrimEnd()),
                Set(nameof(System.Windows.Controls.TextBox.IsReadOnly), true),
                Set(nameof(System.Windows.Controls.TextBox.AcceptsReturn), true),
                Set(nameof(System.Windows.Controls.TextBox.AcceptsTab), true),
                Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.NoWrap),
                Set(nameof(System.Windows.Controls.TextBox.FontFamily), new FontFamily("Cascadia Code")),
                Set(nameof(System.Windows.Controls.TextBox.FontSize), 12d),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.CodeText),
                Set(nameof(System.Windows.Controls.Control.Background), palette.CodeBackground),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.CodeBackground),
                Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(0)),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(14)),
                Set(nameof(System.Windows.Controls.Primitives.TextBoxBase.VerticalScrollBarVisibility), ScrollBarVisibility.Auto),
                Set(nameof(System.Windows.Controls.Primitives.TextBoxBase.HorizontalScrollBarVisibility), ScrollBarVisibility.Auto)
            ])
            .Height(codeHeight);

        return Border(
            VStack(14,
                HStack(10,
                    Text(sample.Header, 17, FontWeights.SemiBold, palette.Text)
                        .HorizontalAlignment(HorizontalAlignment.Stretch),
                    Badge("C# · Reactor", palette.AccentSoft, palette.Accent),
                    copyButton),
                Border(BuildPreview(entry, sample, index, palette, demoState, changeDemo),
                    background: palette.SurfaceAlt,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(10),
                    padding: new Thickness(18)),
                codeView),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(14),
            padding: new Thickness(18));
    }
    private static Element BuildPreview(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        return entry.PageName switch
        {
            "ButtonPage" => ButtonPreview(entry, sample, index, palette, state, changeDemo),
            "CheckBoxPage" => CheckBoxPreview(entry, sample, index, palette, state, changeDemo),
            "ComboBoxPage" => ComboBoxPreview(entry, index, palette, state, changeDemo),
            "RadioButtonPage" => RadioPreview(entry, index, palette, state, changeDemo),
            "SliderPage" => SliderPreview(entry, index, palette, state, changeDemo),
            "DataGridPage" => DataGridPreview(palette),
            "ListBoxPage" => ListPreview(entry, index, palette, state, changeDemo, listView: false),
            "ListViewPage" => ListPreview(entry, index, palette, state, changeDemo, listView: true),
            "TreeViewPage" => TreeViewPreview(palette),
            "CalendarPage" => CalendarPreview(palette),
            "DatePickerPage" => DatePickerPreview(entry, index, palette, state, changeDemo),
            "ExpanderPage" => ExpanderPreview(index, palette, state, changeDemo),
            "GridPage" => GridPreview(index, palette),
            "CanvasPage" => CanvasPreview(palette),
            "ResizeGripPage" => ResizeGripPreview(palette),
            "GridSplitterPage" => GridSplitterPreview(palette),
            "GroupBoxPage" => GroupBoxPreview(palette),
            "StackPanelPage" => StackPanelPreview(index, palette),
            "BorderPage" => BorderPreview(index, palette),
            "MenuPage" => MenuPreview(palette),
            "FramePage" => FramePreview(palette),
            "NavigationWindowPage" => NavigationWindowPreview(palette),
            "TabControlPage" => TabControlPreview(palette),
            "ProgressBarPage" => ProgressPreview(entry, index, palette, state, changeDemo),
            "ToolTipPage" => ToolTipPreview(palette),
            "ClipboardPage" => ClipboardPreview(entry, index, palette, state, changeDemo),
            "FileAndFolderDialogsPage" => FileDialogPreview(entry, index, palette, state, changeDemo),
            "MessageBoxPage" => MessageBoxPreview(entry, index, palette, state, changeDemo),
            "HyperlinkPage" => HyperlinkPreview(palette),
            "LabelPage" => LabelPreview(index, palette, state, changeDemo, entry),
            "PasswordBoxPage" => PasswordPreview(palette),
            "RichTextEditPage" => RichTextPreview(palette),
            "TextBlockPage" or "TypographyPage" => TypographyPreview(entry.PageName, index, palette),
            "TextBoxPage" => TextBoxPreview(entry, index, palette, state, changeDemo),
            "ImagePage" => ImagePreview(palette),
            "GeometryPage" => GeometryPreview(palette),
            "WhatsNewPage" => WhatsNewPreview(index, palette),
            _ => GenericPreview(entry, sample, palette)
        };
    }

    private static Element GenericPreview(GalleryEntry entry, GalleryCodeSample sample, GalleryPalette palette) =>
        Border(
            VStack(8,
                Text(entry.Title, 16, FontWeights.SemiBold, palette.Text),
                Text(sample.Header, 13, foreground: palette.Accent),
                Text("This sample is composed with Avaron.UI.Reactor and native WPF controls.", 12, foreground: palette.Muted)),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8),
            padding: new Thickness(16));
    private static Element ButtonPreview(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var isAccent = index == 1;
        var enabledKey = Key(index, "enabled");
        var isEnabled = state.Get(entry.PageName, enabledKey, true);
        var clickKey = Key(index, "clicks");
        var clicks = state.Get(entry.PageName, clickKey, 0);
        var button = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.IsEnabled), isEnabled),
                Set("AutomationProperties.Name", isAccent ? "WPF Accent" : "Standard WPF"),
                .. (isAccent
                    ? new[]
                    {
                        Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("AccentButtonStyle")),
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left)
                    }
                    : new[]
                    {
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left)
                    })
            ],
            children:
            [
                isAccent
                    ? HStack(6, Text("WPF Accent Button", 14))
                    : Text("Standard WPF button", 14, foreground: palette.Text)
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                    changeDemo(entry.PageName, clickKey, clicks + 1))
            ]);

        if (isAccent)
        {
            return button;
        }

        var disableCheckBox = WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), "Disable button"),
                Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), !isEnabled),
                Set("AutomationProperties.Name", "Disable button"),
                Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Center)
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                    changeDemo(entry.PageName, enabledKey, control.IsChecked != true))
            ]);

        return Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [GridLength.Auto],
            button.GridCell(0, 0),
            disableCheckBox.GridCell(0, 1).Margin(new Thickness(16, 0, 0, 0)));
    }

    private static Element CheckBoxPreview(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        if (index == 2)
        {
            var selectAllKey = Key(index, "select-all");
            var optionOneKey = Key(index, "option-one");
            var optionTwoKey = Key(index, "option-two");
            var optionThreeKey = Key(index, "option-three");
            var selectAll = state.Get<bool?>(entry.PageName, selectAllKey, null);
            var optionOne = state.Get(entry.PageName, optionOneKey, false);
            var optionTwo = state.Get(entry.PageName, optionTwoKey, true);
            var optionThree = state.Get(entry.PageName, optionThreeKey, false);

            Element Option(string label, string key, bool value) =>
                WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), label),
                        Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), value),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(24, 0, 0, 0))
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                        {
                            var next = control.IsChecked == true;
                            changeDemo(entry.PageName, key, next);
                            var allSelected = key == optionOneKey
                                ? next && optionTwo && optionThree
                                : key == optionTwoKey
                                    ? optionOne && next && optionThree
                                    : optionOne && optionTwo && next;
                            var allClear = key == optionOneKey
                                ? !next && !optionTwo && !optionThree
                                : key == optionTwoKey
                                    ? !optionOne && !next && !optionThree
                                    : !optionOne && !optionTwo && !next;
                            changeDemo(entry.PageName, selectAllKey, allSelected ? true : allClear ? false : null);
                        })
                    ]);

            var selectAllCheckBox = WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Select all"),
                    Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsThreeState), true),
                    Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), selectAll)
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                    {
                        var next = control.IsChecked;
                        var setAll = next == true;
                        changeDemo(entry.PageName, optionOneKey, setAll);
                        changeDemo(entry.PageName, optionTwoKey, setAll);
                        changeDemo(entry.PageName, optionThreeKey, setAll);
                        changeDemo(entry.PageName, selectAllKey, setAll);
                    })
                ]);

            return VStack(0,
                selectAllCheckBox,
                Option("Option 1", optionOneKey, optionOne),
                Option("Option 2", optionTwoKey, optionTwo),
                Option("Option 3", optionThreeKey, optionThree));
        }

        var key = Key(index, "checked");
        var checkedValue = state.Get<bool?>(entry.PageName, key, index == 1 ? null : false);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), index == 0 ? "Two-state CheckBox" : "Three-state CheckBox"),
                Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsThreeState), index == 1),
                Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), checkedValue),
                Set("AutomationProperties.Name", index == 0 ? "Sample Two State" : "Sample Three State")
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                    changeDemo(entry.PageName, key, control.IsChecked))
            ]);
    }

    private static Element ComboBoxPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "selected");
        var options = index switch
        {
            0 => new[] { "Blue", "Green", "Red", "Yellow" },
            1 => new[] { "Arial", "Comic Sans MS", "Segoe UI", "Times New Roman" },
            _ => new[] { "8", "9", "10", "11", "12", "14", "16", "18", "20", "24", "28", "36", "48", "72" }
        };
        var selected = state.Get(entry.PageName, key, 0);
        var isEditable = index == 2;
        var comboBoxProperties = new List<WpfNamedProperty>
        {
            Set(nameof(System.Windows.FrameworkElement.MinWidth), 200d),
            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
            Set(nameof(System.Windows.Controls.ComboBox.IsEditable), isEditable),
            Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selected),
            Set("AutomationProperties.Name", index switch
            {
                0 => "Sample defined inline",
                1 => "Sample item source set",
                _ => "Editable"
            })
        };
        if (index == 1)
        {
            comboBoxProperties.Add(Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), options));
        }
        else if (index == 2)
        {
            comboBoxProperties.Add(Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), options.Select(int.Parse).ToArray()));
            comboBoxProperties.Add(Set(nameof(System.Windows.Controls.ComboBox.IsTabStop), false));
        }

        var items = index == 0
            ? options.Select(option => WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBoxItem>(
                properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), option)])).Cast<Element?>().ToArray()
            : Array.Empty<Element?>();

        return WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
                properties:
                comboBoxProperties,
                children: items,
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, RoutedEventArgs>("Loaded", (control, _) =>
                        control.SelectedIndex = selected),
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                    {
                        if (control.SelectedIndex >= 0 && control.SelectedIndex != selected)
                        {
                            changeDemo(entry.PageName, key, control.SelectedIndex);
                        }
                    })
                ]);
    }

    private static Element RadioPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "choice");
        var selected = state.Get(entry.PageName, key, 0);
        var rightToLeft = index == 1;
        var groupName = rightToLeft ? "radio_group_two" : "radio_group_one";
        var radios = new[] { "Option 1", "Option 2", "Option 3" }
            .Select((label, optionIndex) => WpfNativeControlBuilder.Create<System.Windows.Controls.RadioButton>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), label),
                    Set(nameof(System.Windows.Controls.RadioButton.GroupName), groupName),
                    Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), optionIndex == selected),
                    Set(nameof(System.Windows.FrameworkElement.FlowDirection), rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
                    Set("AutomationProperties.Name", $"{(rightToLeft ? "Left Flow" : "Default")} Radio Option {optionIndex + 1}")
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.RadioButton, RoutedEventArgs>("Checked", (_, _) =>
                        changeDemo(entry.PageName, key, optionIndex))
                ]))
            .Cast<Element?>().ToArray();

        var radioPanel = WpfNativeControlBuilder.Create<System.Windows.Controls.StackPanel>(
            properties:
            [
                Set(nameof(System.Windows.Controls.StackPanel.Orientation), Orientation.Vertical),
                Set("KeyboardNavigation.TabNavigation", KeyboardNavigationMode.Once),
                Set("KeyboardNavigation.DirectionalNavigation", KeyboardNavigationMode.Cycle)
            ],
            children: radios);

        if (rightToLeft)
        {
            return radioPanel;
        }

        var enabledKey = Key(index, "enabled");
        var isEnabled = state.Get(entry.PageName, enabledKey, true);
        var disableCheckBox = WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), "Disable RadioButton's"),
                Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), !isEnabled),
                Set("AutomationProperties.Name", "Disable RadioButton's"),
                Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Center)
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                    changeDemo(entry.PageName, enabledKey, control.IsChecked != true))
            ]);
        // Keep the native checkbox as a separate grid child, as in the upstream example.
        var enabledRadioItems = new[] { "Option 1", "Option 2", "Option 3" }
            .Select((label, optionIndex) => WpfNativeControlBuilder.Create<System.Windows.Controls.RadioButton>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), label),
                    Set(nameof(System.Windows.Controls.RadioButton.GroupName), groupName),
                    Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), optionIndex == selected),
                    Set(nameof(System.Windows.Controls.Control.IsEnabled), isEnabled),
                    Set("AutomationProperties.Name", $"Default Radio Option {optionIndex + 1}")
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.RadioButton, RoutedEventArgs>("Checked", (_, _) =>
                        changeDemo(entry.PageName, key, optionIndex))
                ]))
            .Cast<Element?>().ToArray();
        var enabledRadios = WpfNativeControlBuilder.Create<System.Windows.Controls.StackPanel>(
            properties:
            [
                Set(nameof(System.Windows.Controls.StackPanel.Orientation), Orientation.Vertical),
                Set("KeyboardNavigation.TabNavigation", KeyboardNavigationMode.Once),
                Set("KeyboardNavigation.DirectionalNavigation", KeyboardNavigationMode.Cycle)
            ],
            children: enabledRadioItems);

        return Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [GridLength.Auto],
            enabledRadios.GridCell(0, 0),
            disableCheckBox.GridCell(0, 1).Margin(new Thickness(16, 0, 0, 0)));
    }

    private static Element SliderPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "value");
        var initialValue = index == 1 ? 500d : 0d;
        var value = state.Get(entry.PageName, key, initialValue);
        var minimum = index == 1 ? 500d : 0d;
        var maximum = index == 1 ? 1000d : 100d;
        var sliderProperties = new List<WpfNamedProperty>
        {
            Set(nameof(System.Windows.FrameworkElement.Width), 200d),
            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0)),
            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
            Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Center),
            Set(nameof(System.Windows.Controls.Primitives.RangeBase.Minimum), minimum),
            Set(nameof(System.Windows.Controls.Primitives.RangeBase.Maximum), maximum),
            Set(nameof(System.Windows.Controls.Primitives.RangeBase.Value), value),
            Set(nameof(System.Windows.Controls.Slider.IsSnapToTickEnabled), true),
            Set("AutomationProperties.Name", index switch
            {
                0 => "Simple",
                1 => "Range and steps specified",
                2 => "Tick marks",
                _ => "Vertical"
            })
        };
        if (index == 1)
        {
            sliderProperties.Add(Set(nameof(System.Windows.Controls.Slider.TickFrequency), 50d));
        }
        else if (index >= 2)
        {
            sliderProperties.Add(Set(nameof(System.Windows.Controls.Slider.TickFrequency), 20d));
        }

        if (index == 2)
        {
            sliderProperties.Add(Set(nameof(System.Windows.Controls.Slider.TickPlacement), TickPlacement.Both));
        }
        else if (index == 3)
        {
            sliderProperties.Add(Set(nameof(System.Windows.Controls.Slider.Orientation), Orientation.Vertical));
            sliderProperties.Add(Set(nameof(System.Windows.Controls.Slider.TickPlacement), TickPlacement.Both));
        }

        var slider = WpfNativeControlBuilder.Create<System.Windows.Controls.Slider>(
            properties: sliderProperties,
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Slider, RoutedPropertyChangedEventArgs<double>>("ValueChanged", (control, _) =>
                    changeDemo(entry.PageName, key, control.Value))
            ]);
        var output = VStack(0,
                Text("Output:", 12, foreground: palette.Text),
                Text(value.ToString("0", System.Globalization.CultureInfo.InvariantCulture), 12, foreground: palette.Text))
            .VerticalAlignment(VerticalAlignment.Center)
            .Margin(new Thickness(16, 0, 0, 0));

        return Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [new GridLength(index == 3 ? 140 : 48)],
            slider.GridCell(0, 0),
            output.GridCell(0, 1));
    }

    private static Element DataGridPreview(GalleryPalette palette)
    {
        var rows = new ObservableCollection<GalleryProduct>();
        var random = new Random(771);
        var adjectives = new[] { "Red", "Blueberry" };
        var names = new[] { "Marmalade", "Dumplings", "Soup" };
        var quantities = new[] { "6", "10", "12", "16", "24", "48" };
        for (var index = 0; index < 50; index++)
        {
            rows.Add(new GalleryProduct(
                index,
                index,
                adjectives[random.Next(adjectives.Length)] + " " + names[random.Next(names.Length)],
                quantities[random.Next(quantities.Length)],
                Math.Round(random.NextDouble() * 20, 3),
                random.Next(100)));
        }

        return WpfNativeControlBuilder.Create<System.Windows.Controls.DataGrid>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), rows),
                Set(nameof(System.Windows.FrameworkElement.Height), 400d),
                Set("AutomationProperties.Name", "Sample Data Grid")
            ]);
    }

    private static IReadOnlyList<GalleryPerson> GenerateGalleryPeople(int seed)
    {
        var random = new Random(seed);
        var firstNames = new[]
        {
            "John", "Winston", "Adrianna", "Spencer", "Phoebe", "Lucas", "Carl",
            "Marissa", "Brandon", "Antoine", "Arielle", "Arielle", "Jamie", "Alexander"
        };
        var surnames = new[]
        {
            "Doe", "Tapia", "Cisneros", "Lynch", "Munoz", "Marsh", "Hudson",
            "Bartlett", "Gregory", "Banks", "Hood", "Fry", "Carroll"
        };
        var companies = new[]
        {
            "Luminary Nexus", "CrestWave Dynamics", "Horizon Ventures",
            "Sapphire Pulse Technologies", "EmberLight Industries",
            "StellarEdge Ventrues", "Elysium Crest Holdings"
        };

        return Enumerable.Range(0, 50)
            .Select(_ => new GalleryPerson(
                firstNames[random.Next(firstNames.Length)],
                surnames[random.Next(surnames.Length)],
                companies[random.Next(companies.Length)]))
            .ToArray();
    }

    private static Element ListPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo,
        bool listView)
    {
        if (!listView)
        {
            if (index == 0)
            {
                var colors = new[] { "Blue", "Green", "Red", "Yellow" };
                var items = colors.Select(value => WpfNativeControlBuilder.Create<System.Windows.Controls.ListBoxItem>(
                    properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), value)])).Cast<Element?>().ToArray();
                return WpfNativeControlBuilder.Create<System.Windows.Controls.ListBox>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), 0),
                        Set("AutomationProperties.Name", "Color ListBox")
                    ],
                    children: items);
            }

            var fonts = new[] { "Arial", "Comic Sans MS", "Courier New", "Segoe UI", "Times New Roman" };
            return WpfNativeControlBuilder.Create<System.Windows.Controls.ListBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), fonts),
                    Set(nameof(System.Windows.FrameworkElement.Height), 164d),
                    Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), 2),
                    Set("AutomationProperties.Name", "Font ListBox")
                ]);
        }

        var people = GenerateGalleryPeople(index == 2 ? 773 : 771);
        if (index == 0)
        {
            var items = people.Select(person => WpfNativeControlBuilder.Create<System.Windows.Controls.ListViewItem>(
                properties: [Set("AutomationProperties.Name", person.Name)],
                children:
                [
                    Text(person.Name, 14, foreground: palette.Text)
                        .Margin(new Thickness(8, 4, 8, 4))
                ])).Cast<Element?>().ToArray();
            return WpfNativeControlBuilder.Create<System.Windows.Controls.ListView>(
                properties:
                [
                    Set(nameof(System.Windows.FrameworkElement.Height), 200d),
                    Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), 2),
                    Set(nameof(System.Windows.Controls.ListBox.SelectionMode), SelectionMode.Single),
                    Set("AutomationProperties.Name", "Basic ListView")
                ],
                children: items,
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.ListView, RoutedEventArgs>("Loaded", (control, _) =>
                        control.SelectedIndex = 2)
                ]);
        }

        if (index == 1)
        {
            var selectionKey = Key(index, "selection-mode");
            var selectionIndex = state.Get(entry.PageName, selectionKey, 0);
            var selectionMode = selectionIndex switch
            {
                1 => SelectionMode.Multiple,
                2 => SelectionMode.Extended,
                _ => SelectionMode.Single
            };
            var rows = people.Select(person =>
            {
                var name = Text(person.Name, 14, FontWeights.Bold, palette.Text)
                    .Margin(new Thickness(12, 6, 0, 0))
                    .GridCell(0, 1);
                var company = Text(person.Company, 12, foreground: palette.Text)
                    .Margin(new Thickness(12, 0, 0, 6))
                    .GridCell(1, 1);
                var avatar = WpfNativeControlBuilder.Create<System.Windows.Shapes.Ellipse>(
                    properties:
                    [
                        Set(nameof(System.Windows.FrameworkElement.Width), 32d),
                        Set(nameof(System.Windows.FrameworkElement.Height), 32d),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(6)),
                        Set(nameof(System.Windows.Shapes.Shape.Fill), palette.Accent)
                    ]).GridCell(0, 0, rowSpan: 2);
                var row = Grid(
                    [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
                    [GridLength.Auto, GridLength.Auto],
                    avatar,
                    name,
                    company)
                    .Margin(new Thickness(8, 0, 8, 0));
                return WpfNativeControlBuilder.Create<System.Windows.Controls.ListViewItem>(
                    properties: [Set("AutomationProperties.Name", person.Name)],
                    children: [row]);
            }).Cast<Element?>().ToArray();

            var list = WpfNativeControlBuilder.Create<System.Windows.Controls.ListView>(
                properties:
                [
                    Set(nameof(System.Windows.FrameworkElement.Height), 200d),
                    Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), 1),
                    Set(nameof(System.Windows.Controls.ListBox.SelectionMode), selectionMode),
                    Set("AutomationProperties.Name", "ListView with Selection Support.")
                ],
                children: rows,
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.ListView, RoutedEventArgs>("Loaded", (control, _) =>
                        control.SelectedIndex = 1)
                ]);
            var modeItems = new[] { "Single", "Multiple", "Extended" }
                .Select(value => WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBoxItem>(
                    properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), value)])).Cast<Element?>().ToArray();
            var selector = WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selectionIndex),
                    Set(nameof(System.Windows.FrameworkElement.MinWidth), 120d),
                    Set("AutomationProperties.Name", "Selection Mode")
                ],
                children: modeItems,
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, RoutedEventArgs>("Loaded", (control, _) =>
                        control.SelectedIndex = selectionIndex),
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                    {
                        if (control.SelectedIndex >= 0 && control.SelectedIndex != selectionIndex)
                        {
                            changeDemo(entry.PageName, selectionKey, control.SelectedIndex);
                        }
                    })
                ]);

            return Grid(
                [new GridLength(1, GridUnitType.Star), GridLength.Auto],
                [GridLength.Auto],
                list.GridCell(0, 0),
                VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Selection mode"),
                            Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                            Set(nameof(System.Windows.Controls.Control.Opacity), 0.8)
                        ]),
                    selector)
                    .Margin(new Thickness(12, 0, 0, 0))
                    .VerticalAlignment(VerticalAlignment.Top)
                    .GridCell(0, 1));
        }

        var gridView = new GridView();
        gridView.Columns.Add(new GridViewColumn
        {
            Header = "First Name",
            Width = 150,
            DisplayMemberBinding = new Binding(nameof(GalleryPerson.FirstName))
        });
        gridView.Columns.Add(new GridViewColumn
        {
            Header = "Last Name",
            Width = 150,
            DisplayMemberBinding = new Binding(nameof(GalleryPerson.LastName))
        });
        gridView.Columns.Add(new GridViewColumn
        {
            Header = "Company",
            Width = 200,
            DisplayMemberBinding = new Binding(nameof(GalleryPerson.Company))
        });

        return WpfNativeControlBuilder.Create<System.Windows.Controls.ListView>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Height), 280d),
                Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), people),
                Set(nameof(System.Windows.Controls.ListView.View), gridView),
                Set("AutomationProperties.Name", "ListView with GridView")
            ]);
    }
    private static Element TreeViewPreview(GalleryPalette palette)
    {
        var featureSchedule = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Feature Schedule")]);
        var projectPlan = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Overall Project Plan")]);
        var workDocuments = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            properties:
            [
                Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Work Documents"),
                Set(nameof(System.Windows.Controls.TreeViewItem.IsExpanded), true),
                Set(nameof(System.Windows.Controls.TreeViewItem.IsSelected), true)
            ],
            children:
            [
                featureSchedule,
                projectPlan
            ]);
        var contractorInfo = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Contractor contact info")]);
        var remodel = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Home Remodel")],
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
                    properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Paint Color Scheme")]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
                    properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Flooring Woodgrain Type")]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
                    properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Kitchen Cabinet Style")])
            ]);
        var personalDocuments = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            properties: [Set(nameof(System.Windows.Controls.HeaderedItemsControl.Header), "Personal Documents")],
            children: [contractorInfo, remodel]);

        return WpfNativeControlBuilder.Create<System.Windows.Controls.TreeView>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TreeView.AllowDrop), true),
                Set("ScrollViewer.CanContentScroll", false),
                Set("AutomationProperties.Name", "Sample TreeView")
            ],
            children: [workDocuments, personalDocuments]);
    }

    private static Element CalendarPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Calendar>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                Set("KeyboardNavigation.IsTabStop", false),
                Set("AutomationProperties.Name", "Default")
            ]);

    private static Element DatePickerPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        DateTime? date = state.Get<DateTime?>(entry.PageName, Key(index, "date"), null);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.DatePicker>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.DatePicker.SelectedDate), date),
                    Set(nameof(System.Windows.FrameworkElement.MinWidth), 200d),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                    Set("AutomationProperties.Name", "Pick a date")
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.DatePicker, SelectionChangedEventArgs>("SelectedDateChanged", (control, _) =>
                    {
                        if (control.SelectedDate is DateTime selectedDate)
                        {
                            changeDemo(entry.PageName, Key(index, "date"), selectedDate.Date);
                        }
                    })
                ]);
    }

    private static Element ExpanderPreview(
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "expanded");
        var expanded = state.Get("ExpanderPage", key, false);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Expander>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Expander.IsExpanded), expanded),
                Set(nameof(System.Windows.Controls.HeaderedContentControl.Header), "This text is in the header"),
                Set(nameof(System.Windows.Controls.ContentControl.Content), "This is in the content"),
                Set("AutomationProperties.Name", "Expander")
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Expander, RoutedEventArgs>("Expanded", (_, _) =>
                    changeDemo("ExpanderPage", key, true)),
                WpfNativeControlBuilder.On<System.Windows.Controls.Expander, RoutedEventArgs>("Collapsed", (_, _) =>
                    changeDemo("ExpanderPage", key, false))
            ]);
    }

    private static Element GridPreview(int index, GalleryPalette palette)
    {
        if (index == 0)
        {
            var names = Enumerable.Range(1, 9).Select(number =>
                    Text("Cell " + number, 14, foreground: palette.Text)
                        .GridCell((number - 1) / 3, (number - 1) % 3))
                .Cast<Element?>().ToArray();
            return WpfNativeControlBuilder.Create<System.Windows.Controls.Grid>(
                properties:
                [
                    Set(nameof(System.Windows.FrameworkElement.Height), 250d),
                    Set(nameof(System.Windows.Controls.Grid.ShowGridLines), true)
                ],
                gridColumns: [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
                gridRows: [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
                children: names);
        }

        var columns = index == 1
            ? new[] { new GridLength(1, GridUnitType.Star), new GridLength(2, GridUnitType.Star), new GridLength(1, GridUnitType.Star) }
            : new[] { new GridLength(100), new GridLength(2, GridUnitType.Star), new GridLength(1, GridUnitType.Star) };
        var rows = new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto };
        var defaultFill = ThemeBrush("ControlFillColorDefaultBrush", palette.SurfaceAlt);
        var secondaryFill = ThemeBrush("ControlFillColorSecondaryBrush", palette.SurfaceAlt);
        var alternateFill = ThemeBrush("ControlAltFillColorSecondaryBrush", palette.SurfaceAlt);

        Element Cell(string text, Brush fill, int row, int column, int columnSpan = 1, VerticalAlignment vertical = VerticalAlignment.Top) =>
            Border(
                    Text(text, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                        .VerticalAlignment(vertical),
                    background: fill,
                    padding: new Thickness(10))
                .Margin(new Thickness(5))
                .GridCell(row, column, columnSpan: columnSpan);

        if (index == 1)
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.Grid>(
                properties: [Set(nameof(System.Windows.FrameworkElement.Height), 300d)],
                gridColumns: columns,
                gridRows: rows,
                children:
                [
                    Cell("Row 0, Column 0", defaultFill, 0, 0),
                    Cell("Row 0, Column 1 (2x width)", defaultFill, 0, 1),
                    Cell("Row 0, Column 2", defaultFill, 0, 2),
                    Cell("Row 1, Spans all columns", secondaryFill, 1, 0, columnSpan: 3),
                    Cell("Row 2, Spans 2 columns", defaultFill, 2, 0, columnSpan: 2),
                    Cell("Row 2, Column 2", defaultFill, 2, 2)
                ]);
        }

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Grid>(
            properties: [Set(nameof(System.Windows.FrameworkElement.Height), 300d)],
            gridColumns: columns,
            gridRows: rows,
            children:
            [
                Cell("Header (100px)", defaultFill, 0, 0),
                Cell("Title (2*)", secondaryFill, 0, 1),
                Cell("Actions (*)", defaultFill, 0, 2),
                Border(
                        Text("Main Content Area (fills available space)", 14, foreground: palette.Text)
                            .VerticalAlignment(VerticalAlignment.Center)
                            .HorizontalAlignment(HorizontalAlignment.Center),
                        background: alternateFill,
                        padding: new Thickness(10))
                    .Margin(new Thickness(5))
                    .GridCell(1, 0, columnSpan: 3),
                Cell("Footer (Auto height, spans all columns)", defaultFill, 2, 0, columnSpan: 3)
            ]);
    }
    private static Element CanvasPreview(GalleryPalette palette)
    {
        var canvas = WpfNativeControlBuilder.Create<System.Windows.Controls.Canvas>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 420d),
                Set(nameof(System.Windows.FrameworkElement.Height), 150d),
                Set(nameof(System.Windows.Controls.Panel.Background), palette.Surface),
                Set(nameof(System.Windows.FrameworkElement.ClipToBounds), true)
            ],
            children:
            [
                WpfNativeControlBuilder.Create<Ellipse>(properties:
                [
                    Set(nameof(FrameworkElement.Width), 76d), Set(nameof(FrameworkElement.Height), 76d),
                    Set(nameof(Shape.Fill), palette.Accent), Set("Canvas.Left", 24d), Set("Canvas.Top", 32d)
                ]),
                WpfNativeControlBuilder.Create<Rectangle>(properties:
                [
                    Set(nameof(FrameworkElement.Width), 108d), Set(nameof(FrameworkElement.Height), 54d),
                    Set(nameof(Shape.Fill), palette.AccentSoft), Set("Canvas.Left", 128d), Set("Canvas.Top", 20d)
                ]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.Text), "Canvas.Left / Canvas.Top"),
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                    Set(nameof(FrameworkElement.Width), 170d),
                    Set("Canvas.Left", 242d), Set("Canvas.Top", 65d)
                ])
            ]);
        return Border(canvas,
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8),
            padding: new Thickness(5));
    }

    private static Element ResizeGripPreview(GalleryPalette palette) =>
        VStack(0,
            Text("Resize grip control is only used along with a Window in WPF. It can not be used in other places as such. To see the resize grip in action click the button.",
                    14,
                    foreground: palette.Text,
                    wrapping: TextWrapping.Wrap)
                .Margin(new Thickness(0, 10, 0, 40)),
            WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                    properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), "Open window with resize grip")],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                        {
                            var window = new Window
                            {
                                Width = 500,
                                Height = 300,
                                ResizeMode = ResizeMode.CanResizeWithGrip,
                                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                                Background = palette.Surface,
                                Content = new ReactorHost(new PreviewMessageComponent(
                                    "ResizeGrip is present at the bottom right corner of the window",
                                    palette))
                            };
                            window.Show();
                        })
                    ])
                .HorizontalAlignment(HorizontalAlignment.Center));

    private static Element GridSplitterPreview(GalleryPalette palette)
    {
        const string sampleText = "Lorem Ipsum is simply dummy text of the printing and typesetting industry. Lorem Ipsum has been the industry's standard dummy text ever since the 1500s.";
        const string sampleText2 = "When an unknown printer took a galley of type and scrambled it to make a type specimen book.";

        var contentGrid = WpfNativeControlBuilder.Create<System.Windows.Controls.Grid>(
            properties: [Set(nameof(System.Windows.Controls.Panel.Background), ThemeBrush("ControlAltFillColorSecondaryBrush", palette.SurfaceAlt))],
            gridColumns:
            [
                new GridLength(1, GridUnitType.Star),
                GridLength.Auto,
                new GridLength(1, GridUnitType.Star)
            ],
            gridRows:
            [
                new GridLength(1, GridUnitType.Star), GridLength.Auto,
                new GridLength(1, GridUnitType.Star), GridLength.Auto,
                new GridLength(1, GridUnitType.Star), GridLength.Auto,
                new GridLength(1, GridUnitType.Star)
            ],
            children:
            [
                Text(sampleText, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap).GridCell(0, 0),
                Text(sampleText2, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap).GridCell(0, 2),
                Text(sampleText, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap).GridCell(2, 2),
                Text(sampleText2, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap).GridCell(2, 0),
                Text(sampleText2, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap).GridCell(4, 2),
                Text(sampleText, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap).GridCell(4, 0),
                WpfNativeControlBuilder.Create<System.Windows.Controls.GridSplitter>(
                    properties: [Set(nameof(System.Windows.Controls.GridSplitter.ResizeDirection), GridResizeDirection.Columns)])
                    .GridCell(0, 1, rowSpan: 5),
                WpfNativeControlBuilder.Create<System.Windows.Controls.GridSplitter>(
                    properties: [Set(nameof(System.Windows.Controls.GridSplitter.ResizeDirection), GridResizeDirection.Rows)])
                    .GridCell(1, 0, columnSpan: 3),
                WpfNativeControlBuilder.Create<System.Windows.Controls.GridSplitter>(
                    properties: [Set(nameof(System.Windows.Controls.GridSplitter.ResizeDirection), GridResizeDirection.Rows)])
                    .GridCell(3, 0)
            ]);

        var innerBorder = WpfNativeControlBuilder.Create<System.Windows.Controls.Border>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Border.BorderBrush), ThemeBrush("ControlElevationBorderBrush", palette.Border)),
                Set(nameof(System.Windows.Controls.Border.BorderThickness), new Thickness(2)),
                Set(nameof(System.Windows.Controls.Border.Padding), new Thickness(10)),
                Set(nameof(System.Windows.Controls.Border.CornerRadius), new CornerRadius(4))
            ],
            children: [contentGrid])
            .GridCell(1, 0);

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Grid>(
            properties: [Set(nameof(System.Windows.FrameworkElement.Height), 400d)],
            gridColumns: [new GridLength(1, GridUnitType.Star)],
            gridRows: [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.Text), "Grid Splitter"),
                    Set(nameof(System.Windows.Controls.TextBlock.Style), Application.Current?.TryFindResource("TitleTextBlockStyle")),
                    Set(nameof(System.Windows.Controls.TextBlock.Margin), new Thickness(0, 0, 0, 10))
                ]).GridCell(0, 0),
                innerBorder
            ]);
    }

    private static Element GroupBoxPreview(GalleryPalette palette)
    {
        var nameTextBox = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 280d),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(10, 0, 0, 20)),
                Set("AutomationProperties.Name", "Name Field")
            ]);
        var genderTextBox = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 280d),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(10, 0, 0, 20)),
                Set("AutomationProperties.Name", "Gender Field")
            ]);
        var form = VStack(0,
            HStack(0, Text("Name:", 14, foreground: palette.Text).Width(100), nameTextBox),
            HStack(0,
                Text("Gender:", 14, foreground: palette.Text).Width(100).Margin(new Thickness(0, 10, 0, 0)),
                genderTextBox),
            WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "Submit"),
                        Set(nameof(System.Windows.FrameworkElement.Width), 100d),
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Right),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 10, 0, 0))
                    ])
                .HorizontalAlignment(HorizontalAlignment.Right));

        return WpfNativeControlBuilder.Create<System.Windows.Controls.GroupBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.HeaderedContentControl.Header), "User Information"),
                Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Center),
                Set(nameof(System.Windows.FrameworkElement.MaxWidth), 400d)
            ],
            children: [form]);
    }

    private static Element StackPanelPreview(int index, GalleryPalette palette)
    {
        Element RectangleView(Brush fill) => WpfNativeControlBuilder.Create<System.Windows.Shapes.Rectangle>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 100d),
                Set(nameof(System.Windows.FrameworkElement.Height), 30d),
                Set(nameof(System.Windows.Shapes.Shape.Fill), fill),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(5))
            ]);

        var blocks = new[]
        {
            RectangleView(Brushes.CornflowerBlue),
            RectangleView(Brushes.LightCoral),
            RectangleView(Brushes.MediumSeaGreen)
        };
        return index == 1
            ? HStack(0, blocks).VerticalAlignment(VerticalAlignment.Center)
            : VStack(0, blocks);
    }

    private static Element BorderPreview(int index, GalleryPalette palette)
    {
        if (index == 0)
        {
            return Border(
                Text("Content inside a Border", 14, foreground: palette.Text),
                borderBrush: Brushes.Gray,
                borderThickness: new Thickness(2),
                padding: new Thickness(10));
        }

        if (index == 1)
        {
            return Border(
                WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.Text), "Rounded Border"),
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), Brushes.Black)
                ]),
                background: Brushes.LightBlue,
                borderBrush: Brushes.CornflowerBlue,
                borderThickness: new Thickness(2),
                cornerRadius: new CornerRadius(10),
                padding: new Thickness(15));
        }

        return Border(
            Text("Different border thickness (Left=1, Top=2, Right=4, Bottom=8)", 14, foreground: palette.Text),
            borderBrush: Brushes.DarkSlateGray,
            borderThickness: new Thickness(1, 2, 4, 8),
            padding: new Thickness(10));
    }

    private static Element MenuPreview(GalleryPalette palette)
    {
        Element MenuItem(string label, params Element?[] children) =>
            WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(
                properties: [Set(nameof(System.Windows.Controls.HeaderedContentControl.Header), label)],
                children: children);

        var file = MenuItem("File",
            MenuItem("New"),
            MenuItem("New window"),
            MenuItem("Open"),
            MenuItem("Save"),
            MenuItem("Save As"),
            WpfNativeControlBuilder.Create<System.Windows.Controls.Separator>(),
            MenuItem("Exit"));
        var edit = MenuItem("Edit",
            MenuItem("Undo"),
            WpfNativeControlBuilder.Create<System.Windows.Controls.Separator>(),
            MenuItem("Cut"),
            MenuItem("Copy"),
            MenuItem("Paste"),
            WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(
                properties: [Set(nameof(System.Windows.Controls.Control.IsEnabled), false)]),
            WpfNativeControlBuilder.Create<System.Windows.Controls.Separator>(),
            MenuItem("Search with browser"),
            MenuItem("Find"),
            MenuItem("Find next"),
            WpfNativeControlBuilder.Create<System.Windows.Controls.Separator>(),
            MenuItem("Select All"));
        var menu = WpfNativeControlBuilder.Create<System.Windows.Controls.Menu>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Background), ThemeBrush("MenuFlyoutPresenterBackground", palette.Surface)),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text)
            ],
            children:
            [
                file,
                edit,
                WpfNativeControlBuilder.Create<System.Windows.Controls.Separator>(),
                WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(
                    properties: [Set("AutomationProperties.Name", "Bold"), Set(nameof(System.Windows.Controls.HeaderedContentControl.Tag), "Bold")],
                    header: Glyph("\uE8DD", palette.Text, 12)),
                WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(
                    properties: [Set("AutomationProperties.Name", "Italic"), Set(nameof(System.Windows.Controls.HeaderedContentControl.Tag), "Italic")],
                    header: Glyph("\uE8DB", palette.Text, 12)),
                WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(
                    properties: [Set("AutomationProperties.Name", "Underlined"), Set(nameof(System.Windows.Controls.HeaderedContentControl.Tag), "Underlined")],
                    header: Glyph("\uE8DC", palette.Text, 12))
            ]);
        return VStack(0, Text(string.Empty, 12, foreground: palette.Text), menu);
    }

    private static Element FramePreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Open window to view Frame"),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Center)
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => OpenFramePreviewWindow(palette))
                ]);

    private static Element NavigationWindowPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Open window to view NavigationWindow"),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Center)
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => OpenNavigationWindowPreview(palette))
                ]);

    private static Element TabControlPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TabControl>(
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.TabItem>(
                    properties: [Set("AutomationProperties.Name", "Hello Tab")],
                    header: HStack(0, Text("Hello", 14, foreground: palette.Text)),
                    children: [Text("World", 14, foreground: palette.Text).Margin(new Thickness(12))]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TabItem>(
                    properties:
                    [
                        Set("AutomationProperties.Name", "The cake Tab"),
                        Set(nameof(System.Windows.Controls.TabItem.IsSelected), true)
                    ],
                    header: HStack(0, Text("The cake", 14, foreground: palette.Text)),
                    children: [Text("Is a lie.", 14, foreground: palette.Text).Margin(new Thickness(12))])
            ]);

    private static Element ProgressPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var isIndeterminate = index == 1;
        var key = Key(index, "value");
        var value = state.Get(entry.PageName, key, 40d);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.ProgressBar>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Primitives.RangeBase.Value), value),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(24)),
                Set(nameof(System.Windows.FrameworkElement.Height), 4d),
                Set(nameof(System.Windows.Controls.ProgressBar.IsIndeterminate), isIndeterminate),
                Set("AutomationProperties.Name", isIndeterminate ? "An indeterminate" : "A determinate")
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.ProgressBar, RoutedPropertyChangedEventArgs<double>>("ValueChanged", (control, _) =>
                    changeDemo(entry.PageName, key, control.Value))
            ]);
    }

    private static Element ToolTipPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), "Button with a simple ToolTip."),
                Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                Set("ToolTipService.InitialShowDelay", 100),
                Set("ToolTipService.Placement", PlacementMode.MousePoint),
                Set("AutomationProperties.Name", "TooltipButton"),
                Set("ToolTipService.ToolTip", "Simple ToolTip")
            ]);

    private static void OpenFramePreviewWindow(GalleryPalette palette)
    {
        var frame = new System.Windows.Controls.Frame
        {
            NavigationUIVisibility = NavigationUIVisibility.Visible
        };
        frame.Navigate(CreateNavigationSamplePage(
            "This is Page 1",
            palette,
            () => frame.Navigate(CreateNavigationSamplePage("This is Page 2", palette, null))));
        var window = new Window
        {
            Title = "FrameWindow",
            Width = 800,
            Height = 450,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = frame
        };
        window.Show();
    }

    private static void OpenNavigationWindowPreview(GalleryPalette palette)
    {
        var window = new NavigationWindow
        {
            Width = 800,
            Height = 450,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        window.Navigate(CreateNavigationSamplePage("This is Page 1", palette,
            () => window.Navigate(CreateNavigationSamplePage("This is Page 2", palette, null))));
        window.Show();
    }

    private static Page CreateNavigationSamplePage(string title, GalleryPalette palette, Action? navigateToPage2) =>
        new()
        {
            Title = title,
            Background = palette.Surface,
            Content = new ReactorHost(new PreviewNavigationPageComponent(title, palette, navigateToPage2))
        };
    private static Element ClipboardPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var messageKey = Key(index, "status");
        var message = state.Get(entry.PageName, messageKey, string.Empty);
        switch (index)
        {
            case 0:
            {
                var textKey = Key(index, "text");
                var textValue = state.Get(entry.PageName, textKey, "Hello, Clipboard!");
                return VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.TextBox.Text), textValue),
                            Set(nameof(System.Windows.FrameworkElement.Width), 300d),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10)),
                            Set("AutomationProperties.Name", "Copy To Clipboard TextBox")
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.TextBox, TextChangedEventArgs>("TextChanged", (control, _) =>
                                changeDemo(entry.PageName, textKey, control.Text))
                        ]),
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Copy to Clipboard"),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            {
                                try
                                {
                                    Clipboard.SetText(textValue);
                                    changeDemo(entry.PageName, messageKey, "Text copied to Clipboard.");
                                }
                                catch (System.Runtime.InteropServices.ExternalException)
                                {
                                    changeDemo(entry.PageName, messageKey, "Clipboard is currently unavailable.");
                                }
                            })
                        ]),
                    Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
            }
            case 1:
            {
                var pastedText = state.Get(entry.PageName, Key(index, "text"), string.Empty);
                return VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Paste from Clipboard"),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            {
                                try
                                {
                                    changeDemo(entry.PageName, Key(index, "text"), Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty);
                                }
                                catch (System.Runtime.InteropServices.ExternalException)
                                {
                                    changeDemo(entry.PageName, messageKey, "Clipboard is currently unavailable.");
                                }
                            })
                        ]),
                    Text("Pasted Content:", 14, FontWeights.SemiBold, palette.Text)
                        .Margin(new Thickness(0, 0, 0, 5)),
                    WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.TextBox.Text), pastedText),
                            Set(nameof(System.Windows.Controls.TextBox.IsReadOnly), true),
                            Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.Wrap),
                            Set(nameof(System.Windows.FrameworkElement.MinHeight), 60d),
                            Set(nameof(System.Windows.FrameworkElement.Width), 300d),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set("AutomationProperties.Name", "Paste content textbox")
                        ]));
            }
            case 2:
                return VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Clear Clipboard"),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            {
                                try
                                {
                                    Clipboard.Clear();
                                    changeDemo(entry.PageName, messageKey, "Clipboard cleared.");
                                }
                                catch (System.Runtime.InteropServices.ExternalException)
                                {
                                    changeDemo(entry.PageName, messageKey, "Clipboard is currently unavailable.");
                                }
                            })
                        ]),
                    Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
            case 3:
                return VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Check Clipboard Formats"),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            {
                                try
                                {
                                    var formats = $"Text: {Clipboard.ContainsText()}  Image: {Clipboard.ContainsImage()}  Files: {Clipboard.ContainsFileDropList()}";
                                    changeDemo(entry.PageName, messageKey, formats);
                                }
                                catch (System.Runtime.InteropServices.ExternalException)
                                {
                                    changeDemo(entry.PageName, messageKey, "Clipboard is currently unavailable.");
                                }
                            })
                        ]),
                    Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
            case 4:
            {
                var image = LoadImage("Assets/ControlImages/Clipboard.png");
                return VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.Image.Source), image),
                            Set(nameof(System.Windows.FrameworkElement.Width), 100d),
                            Set(nameof(System.Windows.FrameworkElement.Height), 100d),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ]),
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Copy Image to Clipboard"),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            {
                                try
                                {
                                    if (image is not null)
                                    {
                                        Clipboard.SetImage(image);
                                        changeDemo(entry.PageName, messageKey, "Image copied to Clipboard.");
                                    }
                                }
                                catch (System.Runtime.InteropServices.ExternalException)
                                {
                                    changeDemo(entry.PageName, messageKey, "Clipboard is currently unavailable.");
                                }
                            })
                        ]),
                    Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
            }
            default:
            {
                var pastedImage = state.Get<ImageSource?>(entry.PageName, Key(index, "image"), null);
                var imageElement = WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.Image.Source), pastedImage),
                        Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform),
                        Set(nameof(UIElement.Visibility), pastedImage is null ? Visibility.Collapsed : Visibility.Visible)
                    ]);
                return VStack(0,
                    WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                        properties:
                        [
                            Set(nameof(System.Windows.Controls.ContentControl.Content), "Paste Image from Clipboard"),
                            Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                            Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                        ],
                        events:
                        [
                            WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            {
                                try
                                {
                                    changeDemo(entry.PageName, Key(index, "image"), Clipboard.ContainsImage() ? Clipboard.GetImage() : null);
                                    changeDemo(entry.PageName, messageKey, Clipboard.ContainsImage() ? string.Empty : "No image is available.");
                                }
                                catch (System.Runtime.InteropServices.ExternalException)
                                {
                                    changeDemo(entry.PageName, messageKey, "Clipboard is currently unavailable.");
                                }
                            })
                        ]),
                    Text("Pasted Image:", 14, FontWeights.SemiBold, palette.Text)
                        .Margin(new Thickness(0, 0, 0, 5)),
                    Border(imageElement,
                        borderBrush: Brushes.Gray,
                        borderThickness: new Thickness(1))
                        .Width(200)
                        .Height(200)
                        .HorizontalAlignment(HorizontalAlignment.Left),
                    Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                        .Margin(new Thickness(0, 10, 0, 0)));
            }
        }
    }

    private static Element FileDialogPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "dialog");
        var initialMessage = index switch
        {
            0 => "No file selected",
            1 => "No files selected",
            2 => "No file saved",
            _ => "No folder selected"
        };
        var message = state.Get(entry.PageName, key, initialMessage);

        if (index == 2)
        {
            var contentKey = Key(index, "content");
            var content = state.Get(entry.PageName, contentKey, "Enter text here to save to a file...");
            return VStack(0,
                WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.TextBox.Text), content),
                        Set(nameof(System.Windows.Controls.TextBox.AcceptsReturn), true),
                        Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.Wrap),
                        Set(nameof(System.Windows.FrameworkElement.MinHeight), 80d),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10)),
                        Set("AutomationProperties.Name", "Save File Text Box"),
                        Set("AutomationProperties.HelpText", "The text in the textbox will be saved to a file on button click")
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.TextBox, TextChangedEventArgs>("TextChanged", (control, _) =>
                            changeDemo(entry.PageName, contentKey, control.Text))
                    ]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "Save a file"),
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                        {
                            var dialog = new SaveFileDialog
                            {
                                Title = "Save file",
                                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                                DefaultExt = "txt"
                            };
                            if (dialog.ShowDialog() == true)
                            {
                                try
                                {
                                    File.WriteAllText(dialog.FileName, content);
                                    changeDemo(entry.PageName, key, dialog.FileName);
                                }
                                catch (IOException)
                                {
                                    changeDemo(entry.PageName, key, "The file could not be saved.");
                                }
                            }
                        })
                    ]),
                Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
        }

        var buttonText = index switch
        {
            0 => "Pick a single file",
            1 => "Pick multiple files",
            _ => "Pick a folder"
        };
        return VStack(0,
            WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), buttonText),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                    Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                    {
                        try
                        {
                            string? selected = index switch
                            {
                                0 => PickSingleFile(),
                                1 => PickMultipleFiles(),
                                _ => PickFolder()
                            };
                            if (selected is not null)
                            {
                                changeDemo(entry.PageName, key, selected);
                            }
                        }
                        catch (System.Runtime.InteropServices.ExternalException)
                        {
                            changeDemo(entry.PageName, key, "The dialog could not be opened.");
                        }
                    })
                ]),
            Text(message, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));

        static string? PickSingleFile()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select a file",
                Filter = "All files (*.*)|*.*|Text files (*.txt)|*.txt",
                Multiselect = false
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        static string? PickMultipleFiles()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select multiple files",
                Filter = "All files (*.*)|*.*|Text files (*.txt)|*.txt",
                Multiselect = true
            };
            return dialog.ShowDialog() == true ? string.Join(Environment.NewLine, dialog.FileNames) : null;
        }

        static string? PickFolder()
        {
            var dialog = new OpenFolderDialog { Title = "Select a folder" };
            return dialog.ShowDialog() == true ? dialog.FolderName : null;
        }
    }

    private static Element MessageBoxPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "messagebox");
        var defaultResult = index switch
        {
            0 or 1 => "No message shown yet",
            2 => "No button clicked yet",
            3 => "No image example shown yet",
            4 => "No common message shown yet",
            _ => "No selection made"
        };
        var result = state.Get(entry.PageName, key, defaultResult);

        void Show(string message, string title, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult defaultButton = MessageBoxResult.OK)
        {
            var response = MessageBox.Show(message, title, buttons, image, defaultButton);
            changeDemo(entry.PageName, key, index switch
            {
                2 => "Result: " + response,
                3 => "Result: " + response,
                4 => "Result: " + response,
                5 => "Result: " + response,
                _ => "Result: " + response
            });
        }

        if (index == 0)
        {
            return VStack(0,
                WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "Simple MessageBox"),
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            changeDemo(entry.PageName, key, "Result: " + MessageBox.Show("This is a simple message box!")))
                    ]),
                Text(result, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
        }

        if (index == 1)
        {
            return VStack(0,
                WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "Custom MessageBox"),
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                            changeDemo(entry.PageName, key, "Result: " + MessageBox.Show(
                                "This is a detailed description of what happened or what action is needed.",
                                "Custom Title")))
                    ]),
                Text(result, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
        }

        if (index is 2 or 3)
        {
            var isButtonChoice = index == 2;
            var selectionKey = Key(index, "selection");
            var selection = state.Get(entry.PageName, selectionKey, 0);
            var items = isButtonChoice
                ? new[] { "OK", "OK/Cancel", "Abort/Retry/Ignore", "Yes/No/Cancel", "Yes/No", "Retry/Cancel", "Cancel/Try/Continue" }
                : new[] { "None", "Error", "Question", "Warning", "Information" };
            var selectionBox = WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selection),
                    Set(nameof(System.Windows.FrameworkElement.MinWidth), 150d),
                    Set("AutomationProperties.Name", isButtonChoice ? "MessageBox Button Selector" : "MessageBox Image Selector")
                ],
                children: items.Select(value => WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBoxItem>(
                    properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), value)])).Cast<Element?>().ToArray(),
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, RoutedEventArgs>("Loaded", (control, _) =>
                        control.SelectedIndex = selection),
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                    {
                        if (control.SelectedIndex >= 0 && control.SelectedIndex != selection)
                        {
                            changeDemo(entry.PageName, selectionKey, control.SelectedIndex);
                        }
                    })
                ]);
            var actionButton = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Show MessageBox"),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                    Set("AutomationProperties.Name", isButtonChoice ? "MessageBox with Different Buttons" : "MessageBox with different images"),
                    Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 0, 0, 10))
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                    {
                        if (isButtonChoice)
                        {
                            var buttons = selection switch
                            {
                                1 => MessageBoxButton.OKCancel,
                                2 => MessageBoxButton.AbortRetryIgnore,
                                3 => MessageBoxButton.YesNoCancel,
                                4 => MessageBoxButton.YesNo,
                                5 => MessageBoxButton.RetryCancel,
                                6 => MessageBoxButton.CancelTryContinue,
                                _ => MessageBoxButton.OK
                            };
                            Show("Message", "Title", buttons, MessageBoxImage.None);
                        }
                        else
                        {
                            var image = selection switch
                            {
                                1 => MessageBoxImage.Error,
                                2 => MessageBoxImage.Question,
                                3 => MessageBoxImage.Warning,
                                4 => MessageBoxImage.Information,
                                _ => MessageBoxImage.None
                            };
                            Show("Message", "Title", MessageBoxButton.OK, image);
                        }
                    })
                ]);
            var selectorPanel = VStack(0,
                    Text(isButtonChoice ? "Button Type:" : "Icon Type:", 14, foreground: palette.Text)
                        .Margin(new Thickness(0, 0, 0, 5)),
                    selectionBox)
                .Margin(new Thickness(10, 0, 0, 0));
            return Grid(
                [new GridLength(1, GridUnitType.Star), GridLength.Auto],
                [GridLength.Auto],
                VStack(0, actionButton, Text(result, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap)).GridCell(0, 0),
                selectorPanel.GridCell(0, 1));
        }

        if (index == 4)
        {
            var buttons = WpfNativeControlBuilder.Create<System.Windows.Controls.WrapPanel>(
                properties: [Set(nameof(System.Windows.Controls.WrapPanel.Margin), new Thickness(0, 0, 0, 10))],
                children:
                [
                    MessageButton("Information", () => Show("This is an information message.", "Information", MessageBoxButton.OK, MessageBoxImage.Information), new Thickness(0, 0, 5, 0)),
                    MessageButton("Error", () => Show("An error occurred!", "Error", MessageBoxButton.OK, MessageBoxImage.Error), new Thickness(0, 0, 5, 0)),
                    MessageButton("Warning", () => Show("Warning: This action may have consequences.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning))
                ]);
            return VStack(0, buttons, Text(result, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));
        }

        return VStack(0,
            MessageButton("Show with 'No' as default", () => Show(
                    "Do you want to save changes? Press Enter to select the default 'No' button.",
                    "Save Changes",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question,
                    MessageBoxResult.No),
                new Thickness(0, 0, 0, 10)),
            Text(result, 14, foreground: palette.Text, wrapping: TextWrapping.Wrap));

        static Element MessageButton(string content, Action action, Thickness margin = default) =>
            WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), content),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                    Set(nameof(System.Windows.FrameworkElement.Margin), margin)
                ],
                events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => action())]);
    }
    private static Element HyperlinkPreview(GalleryPalette palette)
    {
        var link = new Uri("https://www.microsoft.com");
        var hyperlink = new WpfInlineSpec(
            typeof(System.Windows.Documents.Hyperlink),
            Properties:
            [
                Set(nameof(System.Windows.Documents.Hyperlink.NavigateUri), link),
                Set(nameof(System.Windows.Documents.Hyperlink.Foreground), palette.Accent),
                Set(nameof(System.Windows.Documents.Hyperlink.TextDecorations), TextDecorations.Underline)
            ],
            Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), "Microsoft")],
            Events:
            [
                new WpfInlineEventHandler(nameof(System.Windows.Documents.Hyperlink.RequestNavigate), (_, args) =>
                {
                    if (args is RequestNavigateEventArgs request)
                    {
                        request.Handled = true;
                        Process.Start(new ProcessStartInfo(request.Uri.AbsoluteUri) { UseShellExecute = true });
                    }
                })
            ]);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties:
                [
                    Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(20)),
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text)
                ],
                inlines: [hyperlink]);
    }

    private static Element LabelPreview(
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo,
        GalleryEntry entry)
    {
        if (index == 1)
        {
            var label = WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "I am a Label of the TextBox below."),
                        Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                        Set(nameof(System.Windows.Controls.Control.Opacity), 0.8)
                    ])
                .GridCell(0, 0);
            var textBox = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                    properties: [Set("AutomationProperties.Name", "Simple Text Box")])
                .GridCell(1, 0);
            return Grid(
                [new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto, GridLength.Auto],
                label,
                textBox);
        }

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), "I am a Label."),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.Opacity), 0.8)
            ]);
    }

    private static Element PasswordPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.PasswordBox>(
            properties: [Set("AutomationProperties.Name", "Simple Password Box")]);

    private static Element RichTextPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.RichTextBox>(
            properties: [Set("AutomationProperties.Name", "simple rich text editor")]);

    private static Element TypographyPreview(string pageName, int index, GalleryPalette palette)
    {
        if (StringComparer.Ordinal.Equals(pageName, "TypographyPage"))
        {
            return VStack(5,
                Text("Display · Avaron", 31, FontWeights.SemiBold, palette.Text),
                Text("Title · Reactor components", 23, FontWeights.SemiBold, palette.Text),
                Text("Subtitle · Declarative WPF", 18, FontWeights.Medium, palette.Text),
                Text("Body · Compose immutable element trees in C#.", 14, foreground: palette.Text),
                Text("Caption · Avaron.UI.Reactor", 12, foreground: palette.Muted));
        }

        if (index == 0)
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties: [Set(nameof(System.Windows.Controls.TextBlock.Text), "I am a text block.")]);
        }

        if (index == 1)
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Comic Sans MS")),
                    Set(nameof(System.Windows.Controls.TextBlock.FontStyle), FontStyles.Italic),
                    Set(nameof(System.Windows.Controls.TextBlock.Text), "I am a styled TextBlock.")
                ]);
        }

        if (index == 2)
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties: [Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d)],
                inlines:
                [
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), "Text in a TextBlock doesn't have to be a simple string.",
                        Properties:
                        [
                            Set(nameof(System.Windows.Documents.Run.FontFamily), new FontFamily("Times New Roman")),
                            Set(nameof(System.Windows.Documents.Run.Foreground), palette.Text)
                        ]),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(Span), Children:
                    [
                        new WpfInlineSpec(typeof(System.Windows.Documents.Run), "Text can be "),
                        new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), "bold")]),
                        new WpfInlineSpec(typeof(System.Windows.Documents.Run), ", "),
                        new WpfInlineSpec(typeof(Italic), Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), "italic")]),
                        new WpfInlineSpec(typeof(System.Windows.Documents.Run), ", or "),
                        new WpfInlineSpec(typeof(Underline), Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), "underlined")]),
                        new WpfInlineSpec(typeof(System.Windows.Documents.Run), ".")
                    ])
                ]);
        }

        const string wrappedText = "The TextBlock control provides flexible text support for WPF applications. " +
            "The element is targeted primarily toward basic UI scenarios that do not require more than one paragraph of text. " +
            "It supports a number of properties that enable precise control of presentation, such as FontFamily, FontSize, " +
            "FontWeight, TextEffects, and TextWrapping.";
        return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
                Set(nameof(System.Windows.Controls.TextBlock.Text), wrappedText)
            ]);
    }

    private static Element TextBoxPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        if (index == 0)
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                properties: [Set("AutomationProperties.Name", "simple TextBox")]);
        }

        if (index == 1)
        {
            var source = new GalleryValidatedTextValue();
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                properties:
                [
                    Set(nameof(FrameworkElement.DataContext), source),
                    Set(nameof(System.Windows.Controls.TextBox.Text), new WpfBindingValue(
                        nameof(GalleryValidatedTextValue.Value),
                        Mode: BindingMode.TwoWay,
                        UpdateSourceTrigger: UpdateSourceTrigger.PropertyChanged,
                        ValidationRules: [new GalleryAlphabeticValidationRule()])),
                    Set("AutomationProperties.Name", "validated TextBox")
                ]);
        }

        if (index == 2)
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.TextBox.AcceptsReturn), true),
                    Set("AutomationProperties.Name", "multi-line TextBox"),
                    Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.Wrap)
                ]);
        }

        return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>();
    }

    private static Element ImagePreview(GalleryPalette palette)
    {
        var image = LoadImage("Assets/win11-dashboard.light.png");
        return image is null
            ? GenericGuide(new GalleryEntry { Title = "Image", Description = "The local sample image could not be loaded." }, palette)
            : WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Image.Source), image),
                    Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform),
                    Set(nameof(System.Windows.FrameworkElement.Width), 520d),
                    Set(nameof(System.Windows.FrameworkElement.Height), 220d),
                    Set(nameof(System.Windows.FrameworkElement.SnapsToDevicePixels), true)
                ]);
    }

    private static Element GeometryPreview(GalleryPalette palette) =>
        HStack(14,
            GeometryTile("2", new CornerRadius(2), palette),
            GeometryTile("8", new CornerRadius(8), palette),
            GeometryTile("16", new CornerRadius(16), palette),
            GeometryTile("Pill", new CornerRadius(30), palette));

    private static Element GeometryTile(string label, CornerRadius radius, GalleryPalette palette) =>
        Border(Text(label, 14, FontWeights.SemiBold, palette.Accent, alignment: TextAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center),
            background: palette.AccentSoft,
            borderBrush: palette.Accent,
            borderThickness: new Thickness(1),
            cornerRadius: radius,
            padding: new Thickness(22, 14, 22, 14));

    private static Element WhatsNewPreview(int index, GalleryPalette palette)
    {
        if (index == 1)
        {
            var colors = new[] { "#073B78", "#0A4E9B", "#1268D3", "#4B91E8", "#8BB8F1", "#C8DDF8" };
            return HStack(0, colors.Select(color => Border(null, background: BrushOf(color), padding: new Thickness(20, 22, 20, 22))).ToArray());
        }

        if (index == 2)
        {
            return VStack(8,
                Text("-->", 17, FontWeights.Normal, palette.Text),
                Text("<!--", 17, FontWeights.Normal, palette.Text),
                Text("<--", 17, FontWeights.Normal, palette.Text));
        }

        return GridPreview(2, palette);
    }

    private static Element ColorGuide(GalleryPalette palette)
    {
        var swatches = new (string Name, Brush Color)[]
        {
            ("Window", palette.Window), ("Surface", palette.Surface), ("Accent", palette.Accent),
            ("Accent soft", palette.AccentSoft), ("Border", palette.Border), ("Muted", palette.Muted)
        };
        return Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, GridLength.Auto],
            swatches.Select((swatch, index) => Border(
                    VStack(8,
                        Border(null, background: swatch.Color, cornerRadius: new CornerRadius(6)).Height(48),
                        Text(swatch.Name, 12, FontWeights.SemiBold, palette.Text)),
                    background: palette.Surface,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(10),
                    padding: new Thickness(12))
                .GridCell(index / 3, index % 3)
                .Margin(new Thickness(index % 3 == 0 ? 0 : 6, 0, index % 3 == 2 ? 0 : 6, 12)))
                .Cast<Element?>().ToArray());
    }

    private static Element SpacingGuide(GalleryPalette palette) =>
        VStack(12,
            Text("Reactor layouts use explicit margins and stack spacing.", 14, foreground: palette.Text),
            Border(Text("8 px spacing", 12, FontWeights.SemiBold, palette.Text), background: palette.AccentSoft, padding: new Thickness(10)),
            Border(Text("16 px spacing", 12, FontWeights.SemiBold, palette.Text), background: palette.AccentSoft, padding: new Thickness(18)),
            Border(Text("24 px spacing", 12, FontWeights.SemiBold, palette.Text), background: palette.AccentSoft, padding: new Thickness(26)));

    private static Element IconGuide(GalleryPalette palette)
    {
        var icons = new[] { "\uE80F", "\uE8A5", "\uE713", "\uE721", "\uE74D", "\uE72B", "\uE76C", "\uE894" };
        return Grid(
            Enumerable.Repeat(new GridLength(1, GridUnitType.Star), 4).ToArray(),
            [GridLength.Auto, GridLength.Auto],
            icons.Select((icon, index) => Border(
                    VStack(8, Glyph(icon, palette.Accent, 23), Text("U+" + ((int)icon[0]).ToString("X4"), 11, foreground: palette.Muted, alignment: TextAlignment.Center)),
                    background: palette.Surface,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(8),
                    padding: new Thickness(12))
                .GridCell(index / 4, index % 4)
                .Margin(new Thickness(index % 4 == 0 ? 0 : 5, 0, index % 4 == 3 ? 0 : 5, 10)))
                .Cast<Element?>().ToArray());
    }

    private static Element GenericGuide(GalleryEntry entry, GalleryPalette palette) =>
        EmptyState(entry.Title, string.IsNullOrWhiteSpace(entry.Description)
            ? "This page is built from Reactor elements."
            : entry.Description, palette);
    private static Element UserDashboardPage(
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = "filter";
        var filter = state.Get("UserDashboardPage", key, "");
        var rows = new[]
        {
            ("Amelia Parker", "Design", "Online"),
            ("Noah Williams", "Engineering", "Away"),
            ("Sofia Chen", "Product", "Online"),
            ("Lucas Martin", "Engineering", "Offline")
        }.Where(row => string.IsNullOrWhiteSpace(filter) || row.Item1.Contains(filter, StringComparison.OrdinalIgnoreCase) || row.Item2.Contains(filter, StringComparison.OrdinalIgnoreCase));

        var tableRows = rows.Select((row, index) => Border(
                Grid(
                    [new GridLength(1.2, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(110)],
                    [GridLength.Auto],
                    Text(row.Item1, 13, FontWeights.SemiBold, palette.Text).GridCell(0, 0),
                    Text(row.Item2, 13, foreground: palette.Muted).GridCell(0, 1),
                    Badge(row.Item3, row.Item3 == "Online" ? palette.AccentSoft : palette.SurfaceAlt, row.Item3 == "Online" ? palette.Accent : palette.Muted).GridCell(0, 2)),
                background: index % 2 == 0 ? palette.Surface : palette.SurfaceAlt,
                padding: new Thickness(12))).ToArray();

        var tableHeader = Grid(
            [new GridLength(1.2, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(110)],
            [GridLength.Auto],
            Text("Name", 12, FontWeights.Bold, palette.Muted).GridCell(0, 0),
            Text("Team", 12, FontWeights.Bold, palette.Muted).GridCell(0, 1),
            Text("Status", 12, FontWeights.Bold, palette.Muted).GridCell(0, 2)).GridCell(0, 0);
        var tableChildren = new Element?[] { tableHeader }
            .Concat(tableRows.Select((row, index) => row.GridCell(index + 1, 0)))
            .ToArray();

        return VStack(18,
            PageHeading("User Dashboard", "A sample dashboard composed entirely from Reactor controls and layout elements.", palette),
            Grid(
                [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto],
                MetricCard("Active users", "2,418", "+12% this month", palette).GridCell(0, 0),
                MetricCard("Projects", "36", "8 in progress", palette).GridCell(0, 1),
                MetricCard("Tasks complete", "84%", "Across all teams", palette).GridCell(0, 2)),
            Border(
                VStack(12,
                    HStack(12,
                        Text("Team members", 18, FontWeights.SemiBold, palette.Text),
                        new TextBoxElement(filter, value => changeDemo("UserDashboardPage", key, value), Background: palette.Surface, Foreground: palette.Text, Padding: new Thickness(8))
                            .Width(240)),
                    Grid([new GridLength(1, GridUnitType.Star)], Enumerable.Repeat(GridLength.Auto, tableRows.Length + 1).ToArray(), tableChildren)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(18)));
    }

    private static Element EmptyState(string title, string description, GalleryPalette palette) =>
        Border(
            VStack(10,
                Glyph("\uE8A5", palette.Accent, 25),
                Text(title, 17, FontWeights.SemiBold, palette.Text),
                Text(description, 13, foreground: palette.Muted, wrapping: TextWrapping.Wrap)),
            background: palette.SurfaceAlt,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(22));

    private static Element PageHeading(string title, string subtitle, GalleryPalette palette) =>
        VStack(7,
            Text(title, 27, FontWeights.Bold, palette.Text),
            string.IsNullOrWhiteSpace(subtitle)
                ? null
                : Text(subtitle, 14, foreground: palette.Muted, wrapping: TextWrapping.Wrap));

    private static Element MetricCard(string label, string value, string detail, GalleryPalette palette) =>
        Border(
            VStack(8,
                Text(label, 12, FontWeights.SemiBold, palette.Muted),
                Text(value, 25, FontWeights.Bold, palette.Text),
                Text(detail, 12, foreground: palette.Accent, wrapping: TextWrapping.Wrap)),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(17));

    private static Element Badge(string label, Brush background, Brush foreground) =>
        Border(Text(label, 11, FontWeights.SemiBold, foreground, TextWrapping.NoWrap, TextAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center),
            background: background,
            cornerRadius: new CornerRadius(20),
            padding: new Thickness(10, 5, 10, 5));

    private static Element ActionButton(string label, Action onClick, GalleryPalette palette, bool primary = false)
    {
        var background = primary ? palette.Accent : palette.Surface;
        var foreground = primary ? Brushes.White : palette.Text;
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Control.Background), background),
                    Set(nameof(System.Windows.Controls.Control.Foreground), foreground),
                    Set(nameof(System.Windows.Controls.Control.BorderBrush), primary ? palette.Accent : palette.Border),
                    Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(1)),
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(13, 7, 13, 7)),
                    Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Center),
                    Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                    Set("AutomationProperties.Name", label)
                ],
                children: [Text(label, 13, FontWeights.SemiBold, foreground, TextWrapping.NoWrap, TextAlignment.Center)],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())
                ])
            .MinWidth(82)
            .VerticalAlignment(VerticalAlignment.Center);
    }

    private static Element Glyph(
        string value,
        Brush foreground,
        double size,
        HorizontalAlignment horizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment verticalAlignment = VerticalAlignment.Center) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), value),
                Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), size),
                Set(nameof(System.Windows.Controls.TextBlock.FontWeight), FontWeights.Normal),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
                Set(nameof(System.Windows.Controls.TextBlock.TextAlignment), TextAlignment.Center),
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.NoWrap),
                Set(nameof(System.Windows.Controls.TextBlock.HorizontalAlignment), horizontalAlignment),
                Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), verticalAlignment)
            ]);

    private static TextBlockElement Text(
        string text,
        double fontSize = 14,
        FontWeight? weight = null,
        Brush? foreground = null,
        TextWrapping wrapping = TextWrapping.Wrap,
        TextAlignment alignment = TextAlignment.Left) =>
        new(text, fontSize, weight, foreground, wrapping, alignment);

    private static WpfNamedProperty Set(string name, object? value) =>
        WpfNativeControlBuilder.Set(name, value);

    private static string Key(int index, string name) => $"{index}:{name}";

    private static BitmapImage? LoadImage(string relativePath)
    {
        try
        {
            var path = GalleryCatalog.ResolveImagePath(relativePath);
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri($"pack://application:,,,/{path}", UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            if (image.CanFreeze)
            {
                image.Freeze();
            }

            return image;
        }
        catch (Exception exception) when (exception is IOException or UriFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static SolidColorBrush BrushOf(string value)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)!);
        brush.Freeze();
        return brush;
    }

    private sealed class PreviewMessageComponent : Component
    {
        private readonly string _message;
        private readonly GalleryPalette _palette;

        public PreviewMessageComponent(string message, GalleryPalette palette)
        {
            _message = message;
            _palette = palette;
        }

        public override Element Render() =>
            Text(_message, 16, foreground: _palette.Text, wrapping: TextWrapping.Wrap)
                .HorizontalAlignment(HorizontalAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center);
    }

    private sealed class PreviewNavigationPageComponent : Component
    {
        private readonly string _title;
        private readonly GalleryPalette _palette;
        private readonly Action? _navigateToPage2;

        public PreviewNavigationPageComponent(string title, GalleryPalette palette, Action? navigateToPage2)
        {
            _title = title;
            _palette = palette;
            _navigateToPage2 = navigateToPage2;
        }

        public override Element Render()
        {
            var pageTitle = Text(_title, 20, foreground: _palette.Text)
                .Margin(new Thickness(10));
            if (_navigateToPage2 is not { } navigateToPage2)
            {
                return VStack(0, pageTitle)
                    .HorizontalAlignment(HorizontalAlignment.Center)
                    .VerticalAlignment(VerticalAlignment.Center);
            }

            var link = new WpfInlineSpec(
                typeof(System.Windows.Documents.Hyperlink),
                Properties:
                [
                    Set(nameof(System.Windows.Documents.Hyperlink.NavigateUri), new Uri("Page2.xaml", UriKind.Relative)),
                    Set(nameof(System.Windows.Documents.Hyperlink.Foreground), _palette.Accent),
                    Set(nameof(System.Windows.Documents.Hyperlink.TextDecorations), TextDecorations.Underline)
                ],
                Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), "This is the link to Page 2")],
                Events:
                [
                    new WpfInlineEventHandler(nameof(System.Windows.Documents.Hyperlink.RequestNavigate), (_, args) =>
                    {
                        if (args is RequestNavigateEventArgs request)
                        {
                            request.Handled = true;
                            navigateToPage2();
                        }
                    })
                ]);
            var linkText = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), _palette.Text),
                    Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Center)
                ],
                inlines: [link]);

            return VStack(0, pageTitle, linkText)
                .HorizontalAlignment(HorizontalAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center);
        }
    }

    private sealed class PreviewWindowComponent : Component
    {
        private readonly GalleryPalette _palette;

        public PreviewWindowComponent(GalleryPalette palette) => _palette = palette;

        public override Element Render() =>
            Border(
                VStack(12,
                    Text("NavigationWindow content", 22, FontWeights.Bold, _palette.Text),
                    Text("This child view is supplied by a ReactorHost.", 14, foreground: _palette.Muted),
                    Badge("C# · Reactor", _palette.AccentSoft, _palette.Accent)),
                background: _palette.Surface,
                padding: new Thickness(24));
    }
}
