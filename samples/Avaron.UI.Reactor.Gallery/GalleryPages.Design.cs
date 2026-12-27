using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Gallery;

internal static partial class GalleryPages
{
    private static Element AlignedDesignGuidePage(
        GalleryEntry entry,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo) => entry.PageName switch
        {
            "ColorsPage" => AlignedColorsPage(entry, palette, demoState, changeDemo),
            "TypographyPage" => AlignedTypographyPage(entry, palette),
            "SpacingPage" => AlignedSpacingPage(entry, palette),
            "GeometryPage" => AlignedGeometryPage(entry, palette),
            "IconsPage" => AlignedIconsPage(entry, palette, demoState, changeDemo),
            _ => AlignedPageFrame(PageTitle(entry), PageDescription(entry),
                EmptyState(entry.Title, entry.Description, palette), palette)
        };

    private static Element AlignedColorsPage(
        GalleryEntry entry,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var sections = GalleryDesignColorCatalog.Sections;
        var selectedName = demoState.Get("ColorsPage", "section", "Text");
        var selectedIndex = Math.Max(0, sections.ToList().FindIndex(section =>
            StringComparer.Ordinal.Equals(section.Name, selectedName)));
        var selectedSection = sections[selectedIndex];

        var sectionPicker = WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 200d),
                Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), sections.Select(section => section.Name).ToArray()),
                Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selectedIndex),
                Set("AutomationProperties.Name", "Page Selector")
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, RoutedEventArgs>("Loaded", (control, _) =>
                    control.SelectedIndex = selectedIndex),
                WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                {
                    if (control.SelectedIndex >= 0 && control.SelectedIndex < sections.Count &&
                        !StringComparer.Ordinal.Equals(sections[control.SelectedIndex].Name, selectedName))
                    {
                        changeDemo("ColorsPage", "section", sections[control.SelectedIndex].Name);
                    }
                })
            ]);

        var body = VStack(0,
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(Run), Text: "Color provides an intuitive way of communicating information to users in your app: it can be used to indicate interactivity, give feedback to user actions, and give your interface a sense of visual continuity."),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(Run), Text: "Using Colors")]),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(Run), Text: "The colors below are provided as part of WPF .NET 9 onwards. You can reference them in your app using DynamicResource bindings. For example: Color=\"{DynamicResource CardBackgroundFillColorDefault}\"")
                ],
                palette,
                new Thickness(0, 0, 0, 24)),
            sectionPicker,
            VStack(0, selectedSection.Groups.Select(group => AlignedColorGroup(group, palette)).ToArray()));

        return AlignedPageFrame(PageTitle(entry), PageDescription(entry), body, palette, headerBottomMargin: 32);
    }

    private static Element AlignedColorGroup(GalleryColorGroup group, GalleryPalette palette)
    {
        var preview = ColorGroupPreview(group, palette);
        var example = Border(
            Grid(
                [new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto, GridLength.Auto, GridLength.Auto],
                Text(group.Title, 20, FontWeights.SemiBold, palette.Text)
                    .Margin(new Thickness(0, 0, 0, 12))
                    .GridCell(0, 0),
                Text(group.Description, 12, foreground: palette.Muted, wrapping: TextWrapping.Wrap)
                    .GridCell(1, 0),
                preview
                    .HorizontalAlignment(HorizontalAlignment.Center)
                    .Margin(new Thickness(0, 12, 0, 12))
                    .GridCell(2, 0)),
            background: ThemeBrush("SolidBackgroundFillColorBaseBrush", palette.Surface),
            borderBrush: ThemeBrush("CardStrokeColorDefaultBrush", palette.Border),
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8),
            padding: new Thickness(12))
            .Margin(new Thickness(0, 36, 0, 0));

        var tileElements = group.Tiles.Select(tile => ColorTileView(tile, palette)).ToArray();
        var tileGrid = WpfNativeControlBuilder.Create<UniformGrid>(
            properties: [Set(nameof(System.Windows.Controls.Primitives.UniformGrid.Columns), Math.Max(1, group.Tiles.Count))],
            children: tileElements);
        var tilePanel = Border(
            tileGrid,
            background: ThemeBrush("ControlExampleDisplayBrush", palette.SurfaceAlt),
            borderBrush: ThemeBrush("CardStrokeColorDefaultBrush", palette.Border),
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8))
            .Margin(new Thickness(0, 8, 0, 8));

        return VStack(0, example, tilePanel);
    }

    private static Element ColorGroupPreview(GalleryColorGroup group, GalleryPalette palette)
    {
        if (group.Preview == "TextBlock")
        {
            var foregroundKey = group.Title switch
            {
                "Accent Text" => "AccentTextFillColorPrimaryBrush",
                "Text On Accent" => "TextOnAccentFillColorPrimaryBrush",
                _ => "TextFillColorPrimaryBrush"
            };
            return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.Text), "Aa"),
                    Set(nameof(System.Windows.Controls.TextBlock.FontSize), 42d),
                    Set(nameof(System.Windows.Controls.TextBlock.FontWeight), FontWeights.SemiBold),
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), new WpfResourceValue(foregroundKey, IsDynamic: true))
                ]);
        }

        if (group.Preview == "Button")
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Text"),
                    Set(nameof(System.Windows.Controls.Control.Background), new WpfResourceValue("ControlFillColorDefaultBrush", IsDynamic: true))
                ]);
        }

        if (group.Preview == "CheckBox")
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Control Alt Fill"),
                    Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), false)
                ]);
        }

        if (group.Preview == "Slider")
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.Slider>(
                properties:
                [
                    Set(nameof(System.Windows.FrameworkElement.MinWidth), 240d),
                    Set(nameof(System.Windows.Controls.Primitives.RangeBase.Maximum), 100d),
                    Set(nameof(System.Windows.Controls.Primitives.RangeBase.Value), 40d)
                ]);
        }

        if (group.Preview == "ScrollBar")
        {
            return WpfNativeControlBuilder.Create<System.Windows.Controls.Primitives.ScrollBar>(
                properties:
                [
                    Set(nameof(System.Windows.FrameworkElement.Width), 200d),
                    Set(nameof(System.Windows.FrameworkElement.Height), 20d),
                    Set(nameof(System.Windows.Controls.Primitives.ScrollBar.Orientation), Orientation.Horizontal),
                    Set(nameof(UIElement.Visibility), Visibility.Visible)
                ]);
        }

        if (group.Preview == "HighContrast")
        {
            var sample = group.Tiles.Take(4).Select(tile => ColorTileView(tile, palette)).ToArray();
            return HStack(8, sample);
        }

        return Border(null,
            background: ThemeBrush("AccentFillColorDefaultBrush", palette.Accent),
            cornerRadius: new CornerRadius(4))
            .Width(160)
            .Height(40);
    }

    private static Element ColorTileView(GalleryColorTile tile, GalleryPalette palette)
    {
        var background = TileBrush(tile, palette);
        var foreground = TileForeground(tile, palette);
        var name = string.IsNullOrWhiteSpace(tile.Name) ? tile.Resource : tile.Name;
        var copyButton = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(4)),
                Set(nameof(System.Windows.Controls.Control.Background), Brushes.Transparent),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), Brushes.Transparent),
                Set(nameof(System.Windows.Controls.Control.Foreground), foreground),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 12, 12, 0)),
                Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Right),
                Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Top),
                Set("AutomationProperties.Name", "Copy brush name " + tile.Resource),
                Set("ToolTip", "Copy brush name")
            ],
            children: [Glyph("\uE8C8", foreground, 16)],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                {
                    try
                    {
                        Clipboard.SetText(tile.Resource);
                    }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                    }
                })
            ]);

        var warning = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), "\uE7BA"),
                Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 16d),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), ThemeBrush("SystemFillColorCriticalBrush", palette.Accent)),
                Set("ToolTip", "This brush might not (yet) be available in WPF."),
                Set(nameof(UIElement.Visibility), tile.Warning ? Visibility.Visible : Visibility.Collapsed)
            ]);

        var tileContent = Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(30), GridLength.Auto],
            [GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto],
            DesignTextBlock(name, "BodyStrongTextBlockStyle", foreground, new Thickness(12, 12, 0, 6))
                .GridCell(0, 0),
            copyButton.GridCell(0, 1, rowSpan: 4, columnSpan: 2),
            DesignTextBlock(tile.Explanation, "CaptionTextBlockStyle", foreground, new Thickness(12, -4, 0, 0))
                .GridCell(1, 0),
            Border(null).MinHeight(30).GridCell(2, 0),
            DesignTextBlock(tile.Resource, "CaptionTextBlockStyle", foreground, new Thickness(12, 0, 0, 18))
                .GridCell(3, 0, columnSpan: 2),
            warning
                .Margin(new Thickness(0, 0, 12, 0))
                .GridCell(3, 2));

        var colorTile = Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [GridLength.Auto],
            tileContent.GridCell(0, 0),
            Border(null,
                    borderBrush: ThemeBrush("CardStrokeColorDefaultBrush", palette.Border),
                    borderThickness: new Thickness(1))
                .Width(1)
                .HorizontalAlignment(HorizontalAlignment.Right)
                .GridCell(0, 1));

        return Border(
            colorTile,
            background: background,
            borderBrush: Brushes.Transparent,
            borderThickness: new Thickness(0),
            cornerRadius: ReadCornerRadius(tile.Radius));
    }

    private static Brush TileBrush(GalleryColorTile tile, GalleryPalette palette)
    {
        if (!string.IsNullOrWhiteSpace(tile.Color) && tile.Color.StartsWith('#'))
        {
            return ParseBrush(tile.Color, palette.SurfaceAlt);
        }

        return ThemeBrush(tile.Resource, palette.SurfaceAlt);
    }

    private static Brush TileForeground(GalleryColorTile tile, GalleryPalette palette)
    {
        if (!string.IsNullOrWhiteSpace(tile.Foreground) && tile.Foreground.StartsWith('#'))
        {
            return ParseBrush(tile.Foreground, palette.Text);
        }

        var key = ExtractResourceKey(tile.Foreground);
        return key is null ? palette.Text : ThemeBrush(key, palette.Text);
    }

    private static string? ExtractResourceKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        foreach (var prefix in new[] { "{DynamicResource ", "{StaticResource " })
        {
            if (trimmed.StartsWith(prefix, StringComparison.Ordinal) && trimmed.EndsWith('}'))
            {
                return trimmed[prefix.Length..^1].Trim();
            }
        }

        return trimmed;
    }

    private static Element DesignTextBlock(
        string text,
        string styleKey,
        Brush foreground,
        Thickness? margin = null,
        double? opacity = null,
        FontFamily? fontFamily = null)
    {
        var properties = new List<WpfNamedProperty>
        {
            Set(nameof(System.Windows.Controls.TextBlock.Text), text),
            Set(nameof(System.Windows.Controls.TextBlock.Style), Application.Current?.TryFindResource(styleKey)),
            Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground)
        };
        if (margin is Thickness value)
        {
            properties.Add(Set(nameof(System.Windows.Controls.TextBlock.Margin), value));
        }
        if (opacity is double opacityValue)
        {
            properties.Add(Set(nameof(UIElement.Opacity), opacityValue));
        }
        if (fontFamily is not null)
        {
            properties.Add(Set(nameof(System.Windows.Controls.TextBlock.FontFamily), fontFamily));
        }

        return WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties: properties);
    }

    private static Brush ParseBrush(string color, Brush fallback)
    {
        try
        {
            if (ColorConverter.ConvertFromString(color) is Color parsed)
            {
                var brush = new SolidColorBrush(parsed);
                brush.Freeze();
                return brush;
            }
        }
        catch (FormatException)
        {
        }

        return fallback;
    }

    private static CornerRadius ReadCornerRadius(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new CornerRadius(0);
        }

        var parts = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(part => double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var radius) ? radius : 0)
            .ToArray();
        return parts.Length switch
        {
            1 => new CornerRadius(parts[0]),
            4 => new CornerRadius(parts[0], parts[1], parts[2], parts[3]),
            _ => new CornerRadius(0)
        };
    }

    private static Element AlignedSpacingPage(GalleryEntry entry, GalleryPalette palette)
    {
        var dark = PaletteIsDark(palette);
        var cardImage = "Assets/Design/Cards." + (dark ? "dark" : "light") + ".png";
        var dialogImage = "Assets/Design/Dialog." + (dark ? "dark" : "light") + ".png";
        var images = HStack(12,
            SpacingImage("Page with cards layout", cardImage, "Example of spacing in a page with cards layout", palette),
            SpacingImage("Form layout", dialogImage, "Example of spacing in a form layout", palette))
            .Margin(new Thickness(0, 0, 0, 16));

        var rows = new (string Value, double Width, string Usage)[]
        {
            ("4px", 4, "Spacing used for compact sizing."),
            ("8px", 8, "Spacing between UI controls, control + label."),
            ("12px", 12, "Spacing between control + header, surface and edge text, text sections."),
            ("16px", 16, "Padding used in list styles, cards."),
            ("24px", 24, "Spacing between content sections."),
            ("32px", 32, "Padding on pages."),
            ("48px", 48, "Spacing between page sections with title.")
        };

        var header = Grid(
            [new GridLength(100), new GridLength(100), new GridLength(400)],
            [new GridLength(32)],
            Text("Value", 12, foreground: palette.Muted).Margin(new Thickness(16, 0, 0, 0)).GridCell(0, 0),
            Text("Usage", 12, foreground: palette.Muted).GridCell(0, 2));
        var rowElements = new List<Element?> { header.GridCell(0, 0) };
        for (var index = 0; index < rows.Length; index++)
        {
            var item = rows[index];
            var row = Grid(
                [new GridLength(90), new GridLength(100), new GridLength(400)],
                [new GridLength(60)],
                Text(item.Value, 14, foreground: palette.Text).Margin(new Thickness(16, 0, 0, 0)).VerticalAlignment(VerticalAlignment.Center).GridCell(0, 0),
                Border(null,
                    background: ThemeBrush("AccentFillColorDefaultBrush", palette.Accent),
                    cornerRadius: new CornerRadius(4))
                    .Width(item.Width)
                    .Height(24)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .Margin(new Thickness(0, 8, 0, 8))
                    .GridCell(0, 1),
                Text(item.Usage, 12, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 2));
            var rowSurface = index is 0 or 2 or 4 or 6
                ? ThemeBrush("CardBackgroundFillColorDefaultBrush", palette.SurfaceAlt)
                : Brushes.Transparent;
            rowElements.Add(Border(row, background: rowSurface).GridCell(index + 1, 0));
        }

        var valuesTable = Grid(
            [new GridLength(1, GridUnitType.Star)],
            Enumerable.Repeat(GridLength.Auto, rows.Length + 1).ToArray(),
            rowElements.ToArray());
        var spacingTable = Border(
            valuesTable,
            background: ThemeBrush("SolidBackgroundFillColorBaseBrush", palette.Surface),
            borderBrush: ThemeBrush("CardStrokeColorDefaultBrush", palette.Border),
            borderThickness: new Thickness(1, 1, 1, 0),
            cornerRadius: new CornerRadius(8, 8, 0, 0),
            padding: new Thickness(16))
            .Margin(new Thickness(0, 10, 0, 10));

        var body = VStack(0,
            Text("Consistent spacing helps create visual harmony and improves the readability and usability of your application.",
                14, foreground: palette.Text, wrapping: TextWrapping.Wrap),
            Text("Use the following spacing values to maintain a consistent layout throughout your app.",
                14, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                .Margin(new Thickness(0, 0, 0, 12)),
            images,
            spacingTable);

        return AlignedPageFrame(PageTitle(entry), PageDescription(entry), body, palette,
            headerBottomMargin: 32, horizontalScroll: true);
    }

    private static Element SpacingImage(string title, string imagePath, string automationName, GalleryPalette palette)
    {
        var image = LoadImage(imagePath);
        Element imageElement = image is null
            ? Border(null).Width(320).Height(500)
            : WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Image.Source), image),
                    Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform),
                    Set("AutomationProperties.Name", automationName)
                ])
                .Height(500);

        return VStack(0,
                Text(title, 20, FontWeights.SemiBold)
                    .HorizontalAlignment(HorizontalAlignment.Center),
                Border(imageElement, borderBrush: ThemeBrush("CardStrokeColorDefaultBrush", palette.Border),
                    borderThickness: new Thickness(1))
                    .Height(500))
            .VerticalAlignment(VerticalAlignment.Top);
    }

    private static Element AlignedGeometryPage(GalleryEntry entry, GalleryPalette palette)
    {
        var image = LoadImage("Assets/Design/Geometry." + (PaletteIsDark(palette) ? "dark" : "light") + ".png");
        Element geometryImage = image is null
            ? Border(null).Width(500).Height(300)
            : WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Image.Source), image),
                    Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform),
                    Set("AutomationProperties.Name", "Example of corner radius.")
                ]);

        var sample = GalleryCodeSampleCatalog.ForPage(entry.PageName).FirstOrDefault();
        var body = VStack(0,
            Text("Geometry describes the shape, size and position of UI elements on screen.", 14, foreground: palette.Text),
            Text("These fundamental design elements help experiences feel coherent across the entire design system.", 14, foreground: palette.Text),
            Text("You can reference built-in corner radii styles using: CornerRadius=\"{StaticResource ControlCornerRadius}\" .", 14, foreground: palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            Border(geometryImage, borderBrush: palette.Border, borderThickness: new Thickness(1))
                .Width(500)
                .Height(300)
                .HorizontalAlignment(HorizontalAlignment.Left),
            AlignedControlExample(null, GeometryRadiusTable(palette), sample?.Code ?? string.Empty, palette,
                new Thickness(0)));

        return AlignedPageFrame(PageTitle(entry), string.Empty, body, palette,
            headerBottomMargin: 32, horizontalScroll: true);
    }

    private static Element GeometryRadiusTable(GalleryPalette palette)
    {
        var columns = new[] { new GridLength(148), new GridLength(400), new GridLength(1, GridUnitType.Star) };
        var header = Grid(columns, [new GridLength(44)],
            Text("Corner radius", 12, foreground: palette.Muted).Margin(new Thickness(16, 0, 0, 0)).VerticalAlignment(VerticalAlignment.Center).GridCell(0, 0),
            Text("Usage", 12, foreground: palette.Muted).Margin(new Thickness(16, 0, 0, 0)).VerticalAlignment(VerticalAlignment.Center).GridCell(0, 1),
            Text("Style", 12, foreground: palette.Muted).Margin(new Thickness(16, 0, 0, 0)).VerticalAlignment(VerticalAlignment.Center).GridCell(0, 2));

        var values = new[]
        {
            ("8px", "Top-level containers such as app windows, flyouts, cards and dialogs.", "OverlayCornerRadius", new CornerRadius(8)),
            ("4px", "In-page elements such as controls and list backplates.", "ControlCornerRadius", new CornerRadius(4)),
            ("0px", "Straight edges that intersect with other straight edges.", "N/A", new CornerRadius(0))
        };
        var rows = new List<Element?> { header.GridCell(0, 0) };
        for (var index = 0; index < values.Length; index++)
        {
            var item = values[index];
            var radiusPreview = Border(null,
                background: ThemeBrush("AccentFillColorDefaultBrush", palette.Accent),
                cornerRadius: item.Item4)
                .Width(20)
                .Height(20)
                .VerticalAlignment(VerticalAlignment.Center)
                .Margin(new Thickness(16, 0, 0, 0));
            var row = Grid(columns, [new GridLength(60)],
                HStack(16,
                    radiusPreview,
                    Text(item.Item1, 14, foreground: palette.Text).VerticalAlignment(VerticalAlignment.Center))
                    .GridCell(0, 0),
                Text(item.Item2, 12, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                    .Margin(new Thickness(16, 0, 0, 0))
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 1),
                Text(item.Item3, 12, foreground: palette.Text, wrapping: TextWrapping.Wrap)
                    .Margin(new Thickness(16, 0, 0, 0))
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 2));
            var background = index is 0 or 2
                ? ThemeBrush("CardBackgroundFillColorDefaultBrush", palette.SurfaceAlt)
                : Brushes.Transparent;
            rows.Add(Border(row, background: background).GridCell(index + 1, 0));
        }

        return Grid([new GridLength(1, GridUnitType.Star)], Enumerable.Repeat(GridLength.Auto, rows.Count).ToArray(), rows.ToArray());
    }

    private static Element AlignedTypographyPage(GalleryEntry entry, GalleryPalette palette)
    {
        var sample = GalleryCodeSampleCatalog.ForPage(entry.PageName).FirstOrDefault();
        var table = TypographyRampTable(palette);
        var body = VStack(0,
            Text("Type helps provide structure and hierarchy to UI. The default font for Windows is Segoe UI Variable.", 14, foreground: palette.Text),
            Text("Best practice is to use Regular weight for most text, use Semibold for titles.", 14, foreground: palette.Text),
            Text("The minimum values should be 12px Regular, 14px Semibold.", 14, foreground: palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            AlignedControlExample("Type ramp", table, sample?.Code ?? string.Empty, palette, new Thickness(10)));

        return AlignedPageFrame(PageTitle(entry), PageDescription(entry), body, palette,
            headerBottomMargin: 32, horizontalScroll: true);
    }

    private static Element TypographyRampTable(GalleryPalette palette)
    {
        var columns = new[] { new GridLength(272), new GridLength(136), new GridLength(112), new GridLength(164) };
        var header = Grid(columns, [GridLength.Auto],
            DesignTextBlock("Example", "CaptionTextBlockStyle", palette.Text, new Thickness(16, 0, 0, 0), opacity: 0.7).GridCell(0, 0),
            DesignTextBlock("Variable Font", "CaptionTextBlockStyle", palette.Text, opacity: 0.7).GridCell(0, 1),
            DesignTextBlock("Size/Line height", "CaptionTextBlockStyle", palette.Text, opacity: 0.7).GridCell(0, 2),
            DesignTextBlock("Style", "CaptionTextBlockStyle", palette.Text, opacity: 0.7).GridCell(0, 3))
            .Margin(new Thickness(0, 0, 0, 24));

        var rows = new List<Element?> { header.GridCell(0, 0) };
        var data = new (string Example, string ExampleStyle, string Font, string Metrics, string Style)[]
        {
            ("Caption", "CaptionTextBlockStyle", "Small, Regular", "12/16 epx", "CaptionTextBlockStyle"),
            ("Body", "BodyTextBlockStyle", "Text, Regular", "14/20 epx", "BodyTextBlockStyle"),
            ("Body Strong", "BodyStrongTextBlockStyle", "Text, SemiBold", "14/20 epx", "CaptionTextBlockStyle"),
            ("Subtitle", "SubtitleTextBlockStyle", "Display, SemiBold", "20/28 epx", "SubtitleTextBlockStyle"),
            ("Title", "TitleTextBlockStyle", "Display, SemiBold", "28/36 epx", "TitleTextBlockStyle"),
            ("Title Large", "TitleLargeTextBlockStyle", "Display, SemiBold", "40/52 epx", "TitleLargeTextBlockStyle"),
            ("Display", "DisplayTextBlockStyle", "Display, SemiBold", "68/92 epx", "DisplayTextBlockStyle")
        };

        for (var index = 0; index < data.Length; index++)
        {
            var item = data[index];
            var row = Grid(columns, [GridLength.Auto],
                DesignTextBlock(item.Example, item.ExampleStyle, palette.Text, new Thickness(16, 0, 0, 0))
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 0),
                DesignTextBlock(item.Font, "CaptionTextBlockStyle", palette.Text)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 1),
                DesignTextBlock(item.Metrics, "CaptionTextBlockStyle", palette.Text)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 2),
                DesignTextBlock(item.Style, "CaptionTextBlockStyle", palette.Text,
                        fontFamily: index == data.Length - 1 ? new FontFamily("Consolas") : null)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .GridCell(0, 3));
            var background = index is 0 or 2 or 4 or 6
                ? ThemeBrush("CardBackgroundFillColorDefaultBrush", palette.SurfaceAlt)
                : Brushes.Transparent;
            var rowSurface = Border(row, background: background)
                .MinHeight(68)
                .Margin(index >= 4 ? new Thickness(0, 0, 0, 24) : new Thickness(0));
            rows.Add(rowSurface.GridCell(index + 1, 0));
        }

        return Grid([new GridLength(1, GridUnitType.Star)], Enumerable.Repeat(GridLength.Auto, rows.Count).ToArray(), rows.ToArray());
    }

    private static bool PaletteIsDark(GalleryPalette palette) =>
        palette.Window is SolidColorBrush brush && brush.Color.R < 128;
}
