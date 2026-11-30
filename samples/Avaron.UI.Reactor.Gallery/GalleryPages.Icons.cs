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
    private sealed record GalleryIconsPageState(
        string SearchText,
        int CurrentPage,
        int PageSizeIndex,
        string SelectedCode)
    {
        public static GalleryIconsPageState Initial { get; } = new(string.Empty, 1, 1, string.Empty);
    }

    private static Element AlignedIconsPage(
        GalleryEntry entry,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var pageState = demoState.Get("IconsPage", "view", GalleryIconsPageState.Initial);
        var pageSizes = new[] { 100, 250, 500, 1000, int.MaxValue };
        var pageSizeIndex = Math.Clamp(pageState.PageSizeIndex, 0, pageSizes.Length - 1);
        var pageSize = pageSizes[pageSizeIndex];
        var matchingIcons = GalleryIconCatalog.All
            .Where(icon => string.IsNullOrWhiteSpace(pageState.SearchText) ||
                icon.Name.Contains(pageState.SearchText, StringComparison.OrdinalIgnoreCase) ||
                icon.Tags.Any(tag => tag.Contains(pageState.SearchText, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        var totalPages = pageSize == int.MaxValue
            ? 1
            : Math.Max(1, (int)Math.Ceiling(matchingIcons.Length / (double)pageSize));
        var currentPage = Math.Clamp(pageState.CurrentPage, 1, totalPages);
        var displayedIcons = pageSize == int.MaxValue
            ? matchingIcons
            : matchingIcons.Skip((currentPage - 1) * pageSize).Take(pageSize).ToArray();
        var selectedIcon = displayedIcons.FirstOrDefault(icon =>
            StringComparer.Ordinal.Equals(icon.Code, pageState.SelectedCode)) ?? displayedIcons.FirstOrDefault();

        void UpdateState(GalleryIconsPageState next) => changeDemo("IconsPage", "view", next);
        void SetSearch(string value)
        {
            var results = GalleryIconCatalog.All
                .Where(icon => string.IsNullOrWhiteSpace(value) ||
                    icon.Name.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                    icon.Tags.Any(tag => tag.Contains(value, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            UpdateState(pageState with
            {
                SearchText = value,
                CurrentPage = 1,
                SelectedCode = results.FirstOrDefault()?.Code ?? string.Empty
            });
        }

        var instructions = WpfNativeControlBuilder.Create<System.Windows.Controls.Expander>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Expander.IsExpanded), false),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(2, -8, 0, 0)),
                Set("AutomationProperties.Name", "Instructions on how to use Segoe Fluent Icons")
            ],
            header: Text("Instructions on how to use Segoe Fluent Icons", 14, foreground: palette.Text),
            children:
            [
                RichTextBlock(
                    [
                        new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(Run), Text: "How to get the font")]),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Run), Text: "On Windows 11: There's nothing you need to do, the font comes with Windows."),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Run), Text: "On Windows 10: Segoe Fluent Icons is not included by default on Windows 10. You can download it "),
                        LinkInline("here", "https://learn.microsoft.com/windows/apps/design/downloads/#fonts"),
                        new WpfInlineSpec(typeof(Run), Text: "."),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(Run), Text: "How to use the font")]),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Run), Text: "An icon with a 16-epx font size is the equivalent of a 16x16-epx icon, to make sizing and positioning more predictable. For optimal appearance, use these specific sizes: 16, 20, 24, 32, 40, 48, and 64. Deviating from these font sizes could lead to less crisp or blurry outcomes."),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Run), Text: "All glyphs in Segoe Fluent Icons have the same fixed width with a consistent height and left origin point, so "),
                        LinkInline("layering", "https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font#layering-and-mirroring"),
                        new WpfInlineSpec(typeof(Run), Text: " and colorization effects can be achieved by drawing glyphs directly on top of each other."),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(Run), Text: "XAML")]),
                        new WpfInlineSpec(typeof(LineBreak)),
                        new WpfInlineSpec(typeof(Run), Text: "<Grid>\n  <TextBlock FontFamily=\"{StaticResource SymbolThemeFontFamily}\" Text=\"&amp;#xEB51;\" Foreground=\"#C72335\"/>\n  <TextBlock FontFamily=\"{StaticResource SymbolThemeFontFamily}\" Text=\"&amp;#xEB51;\"/>\n</Grid>")
                    ],
                    palette,
                    new Thickness(12))
            ]);

        var searchBox = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBox.Text), pageState.SearchText),
                Set(nameof(System.Windows.FrameworkElement.Width), 500d),
                Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Left),
                Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Center),
                Set("AutomationProperties.Name", "Search Icons by Name, Tag")
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.TextBox, TextChangedEventArgs>("TextChanged", (control, _) =>
                {
                    if (!StringComparer.Ordinal.Equals(control.Text, pageState.SearchText))
                    {
                        SetSearch(control.Text);
                    }
                })
            ]);
        var searchPlaceholder = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), "Search Icons by Name, Tag"),
                Set(nameof(System.Windows.Controls.TextBlock.Style), Application.Current?.TryFindResource("BodyTextBlockStyle")),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Muted),
                Set(nameof(System.Windows.Controls.TextBlock.Margin), new Thickness(14, 0, 0, 0)),
                Set(nameof(UIElement.IsHitTestVisible), false),
                Set(nameof(UIElement.Visibility), string.IsNullOrEmpty(pageState.SearchText) ? Visibility.Visible : Visibility.Collapsed)
            ]);
        var search = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(36)],
            searchBox,
            searchPlaceholder);

        var iconCards = displayedIcons.Select(icon => IconCard(
            icon,
            selectedIcon is not null && StringComparer.Ordinal.Equals(icon.Code, selectedIcon.Code),
            palette,
            () => UpdateState(pageState with { SelectedCode = icon.Code })))
            .ToArray();
        var iconList = WpfNativeControlBuilder.Create<System.Windows.Controls.ScrollViewer>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ScrollViewer.HorizontalScrollBarVisibility), ScrollBarVisibility.Disabled),
                Set(nameof(System.Windows.Controls.ScrollViewer.VerticalScrollBarVisibility), ScrollBarVisibility.Visible),
                Set(nameof(System.Windows.Controls.ScrollViewer.Padding), new Thickness(4))
            ],
            children:
            [
                WpfNativeControlBuilder.Create<WrapPanel>(
                    properties:
                    [
                        Set(nameof(WrapPanel.Orientation), Orientation.Horizontal),
                        Set(nameof(FrameworkElement.Margin), new Thickness(10)),
                        Set(nameof(FrameworkElement.HorizontalAlignment), HorizontalAlignment.Stretch),
                        Set(nameof(FrameworkElement.VerticalAlignment), VerticalAlignment.Stretch)
                    ],
                    children: iconCards)
            ]);

        var iconListBackground = Border(iconList,
            background: ThemeBrush("SubtleFillColorSecondaryBrush", palette.SurfaceAlt),
            cornerRadius: new CornerRadius(8, 0, 0, 8));
        var selectedDetails = selectedIcon is null
            ? Border(null, background: ThemeBrush("ButtonBackground", palette.SurfaceAlt))
            : IconDetails(selectedIcon, palette, tag => SetSearch(tag));
        var mainGrid = Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(300)],
            [new GridLength(1, GridUnitType.Star)],
            iconListBackground.GridCell(0, 0),
            selectedDetails.GridCell(0, 1));

        var previousPageButton = PageIconButton("\uF08D", "Previous Page", currentPage > 1,
            palette, () =>
            {
                if (currentPage > 1)
                {
                    var nextPage = currentPage - 1;
                    var firstCode = DisplayedCodeAt(matchingIcons, nextPage, pageSize);
                    UpdateState(pageState with { CurrentPage = nextPage, SelectedCode = firstCode });
                }
            });
        var nextPageButton = PageIconButton("\uF08F", "Next Page", currentPage < totalPages,
            palette, () =>
            {
                if (currentPage < totalPages)
                {
                    var nextPage = currentPage + 1;
                    var firstCode = DisplayedCodeAt(matchingIcons, nextPage, pageSize);
                    UpdateState(pageState with { CurrentPage = nextPage, SelectedCode = firstCode });
                }
            });

        var pageSizeOptions = new[] { "100", "250", "500", "1000", "All" };
        var sizePicker = WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), pageSizeOptions),
                Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), pageSizeIndex),
                Set("AutomationProperties.Name", "Icons per page"),
                Set(nameof(FrameworkElement.Margin), new Thickness(10, 0, 0, 0))
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, RoutedEventArgs>("Loaded", (control, _) =>
                    control.SelectedIndex = pageSizeIndex),
                WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                {
                    if (control.SelectedIndex >= 0 && control.SelectedIndex < pageSizes.Length && control.SelectedIndex != pageSizeIndex)
                    {
                        var nextSize = pageSizes[control.SelectedIndex];
                        var nextCode = matchingIcons.FirstOrDefault()?.Code ?? string.Empty;
                        UpdateState(pageState with { PageSizeIndex = control.SelectedIndex, CurrentPage = 1, SelectedCode = nextCode });
                    }
                })
            ]);

        var footer = Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [new GridLength(36)],
            HStack(4,
                previousPageButton,
                Text($"Page {currentPage} of {totalPages}", 14, foreground: palette.Text)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .Margin(new Thickness(0, 0, 4, 0)),
                nextPageButton)
                .GridCell(0, 0),
            HStack(0,
                Text("Icons per page", 14, foreground: palette.Text).VerticalAlignment(VerticalAlignment.Center),
                sizePicker)
                .GridCell(0, 1));

        var body = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto],
            instructions.GridCell(0, 0),
            Text("Fluent Icons Library", 14, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(2, 24, 0, 10))
                .GridCell(1, 0),
            search.GridCell(2, 0),
            mainGrid.GridCell(3, 0).Margin(new Thickness(2, 10, 2, 10)),
            footer.GridCell(4, 0));

        return AlignedFixedPageFrame(PageTitle(entry), PageDescription(entry), body, palette, headerBottomMargin: 32);
    }

    private static string DisplayedCodeAt(IReadOnlyList<GalleryIconInfo> matchingIcons, int page, int pageSize)
    {
        var skip = pageSize == int.MaxValue ? 0 : (page - 1) * pageSize;
        return matchingIcons.Skip(skip).FirstOrDefault()?.Code ?? string.Empty;
    }

    private static Element IconCard(GalleryIconInfo icon, bool selected, GalleryPalette palette, Action onSelect)
    {
        var card = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.TextBlock.Text), icon.Character),
                        Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
                        Set(nameof(System.Windows.Controls.TextBlock.FontSize), 28d),
                        Set(nameof(System.Windows.FrameworkElement.Width), 28d),
                        Set(nameof(System.Windows.FrameworkElement.Height), 28d),
                        Set(nameof(System.Windows.Controls.TextBlock.HorizontalAlignment), HorizontalAlignment.Center),
                        Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), VerticalAlignment.Center),
                        Set("AutomationProperties.Name", icon.Name + " Icon")
                    ])
                .GridCell(0, 0),
            WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.TextBlock.Style), Application.Current?.TryFindResource("CaptionTextBlockStyle")),
                        Set(nameof(System.Windows.Controls.TextBlock.Text), icon.Name),
                        Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                        Set(nameof(System.Windows.Controls.TextBlock.TextTrimming), TextTrimming.CharacterEllipsis),
                        Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.NoWrap),
                        Set(nameof(System.Windows.Controls.TextBlock.TextAlignment), TextAlignment.Center),
                        Set(nameof(System.Windows.FrameworkElement.HorizontalAlignment), HorizontalAlignment.Center),
                        Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Bottom),
                        Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(6, -4, 6, 8)),
                        Set(nameof(UIElement.Focusable), false)
                    ])
                .GridCell(1, 0));

        var cardSurface = Border(card,
            background: ThemeBrush("ButtonBackground", palette.Surface),
            cornerRadius: new CornerRadius(8),
            padding: new Thickness(4));
        var selectionBorder = Border(null,
            borderBrush: selected ? palette.Accent : Brushes.Transparent,
            borderThickness: new Thickness(2),
            cornerRadius: new CornerRadius(8));
        var border = Grid(
                [new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                cardSurface.GridCell(0, 0),
                selectionBorder.GridCell(0, 0))
            .Width(104)
            .Height(104)
            .Margin(new Thickness(5));

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Center),
                Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                Set("AutomationProperties.Name", icon.Name)
            ],
            children: [border],
            events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onSelect())])
            .Width(114)
            .Height(114)
            .Margin(new Thickness(0));
    }

    private static Element IconDetails(GalleryIconInfo icon, GalleryPalette palette, Action<string> filterByTag)
    {
        var tagButtonStyle = IconTagButtonStyle(palette);
        var tags = icon.Tags.Select(tag => WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), tagButtonStyle),
                Set("AutomationProperties.Name", "Filter by tag " + tag)
            ],
            children: [Text(tag, 12, foreground: palette.Text)],
            events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => filterByTag(tag))]))
            .ToArray();

        var glyph = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), icon.Character),
                Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 50d),
                Set(nameof(System.Windows.Controls.TextBlock.Margin), new Thickness(0, 12, 0, 32)),
                Set(nameof(System.Windows.Controls.TextBlock.HorizontalAlignment), HorizontalAlignment.Left),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                Set("AutomationProperties.Name", icon.Name + " Icon")
            ]);

        var detailContent = VStack(0,
            Text(icon.Name, 20, FontWeights.SemiBold, palette.Text),
            glyph,
            Text("Icon Name", 14, foreground: palette.Text),
            IconDataField(icon.Name, "Icon Name", palette),
            Text("Unicode point", 14, foreground: palette.Text),
            IconDataField(icon.Code, "Unicode Point", palette),
            Text("Text glyph", 14, foreground: palette.Text),
            IconDataField(icon.TextGlyph, "Text Glyph", palette),
            Text("Code glyph", 14, foreground: palette.Text),
            IconDataField(icon.CodeGlyph, "Code Glyph", palette),
            tags.Length == 0 ? null : Text("Tags", 14, foreground: palette.Text),
            tags.Length == 0 ? null : WpfNativeControlBuilder.Create<WrapPanel>(
                properties:
                [
                    Set(nameof(WrapPanel.Orientation), Orientation.Horizontal),
                    Set(nameof(FrameworkElement.Margin), new Thickness(0, 0, 0, 12))
                ],
                children: tags.Cast<Element?>().ToArray()),
            Text("XAML", 14, foreground: palette.Text),
            IconDataField(
                $"<TextBlock FontFamily=\"{{StaticResource SymbolThemeFontFamily}}\" Text=\"{icon.TextGlyph}\"/>",
                "XAML Code",
                palette));

        var detailScroll = WpfNativeControlBuilder.Create<System.Windows.Controls.ScrollViewer>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ScrollViewer.VerticalScrollBarVisibility), ScrollBarVisibility.Auto)
            ],
            children: [detailContent.Margin(new Thickness(16))]);
        return Border(detailScroll, background: ThemeBrush("ButtonBackground", palette.SurfaceAlt));
    }

    private static Style IconTagButtonStyle(GalleryPalette palette)
    {
        var defaultStyle = Application.Current?.TryFindResource("DefaultButtonStyle") as Style;
        var style = defaultStyle is null
            ? new Style(typeof(System.Windows.Controls.Button))
            : new Style(typeof(System.Windows.Controls.Button), defaultStyle);
        style.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty,
            ThemeBrush("ButtonBackground", palette.SurfaceAlt)));
        style.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, palette.Text));
        style.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty,
            ThemeBrush("ControlStrokeColorSecondaryBrush", palette.Border)));
        style.Setters.Add(new Setter(System.Windows.Controls.Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(12)));
        style.Setters.Add(new Setter(System.Windows.Controls.Control.PaddingProperty, new Thickness(8, 2, 8, 2)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 4, 4, 4)));
        style.Setters.Add(new Setter(System.Windows.Controls.Control.HorizontalContentAlignmentProperty,
            HorizontalAlignment.Center));
        style.Setters.Add(new Setter(System.Windows.Controls.Control.VerticalContentAlignmentProperty,
            VerticalAlignment.Center));
        return style;
    }

    private static Element IconDataField(string value, string label, GalleryPalette palette)
    {
        var copy = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8)),
                Set("AutomationProperties.Name", "Copy " + label + " to clipboard"),
                Set("ToolTip", "Copy to clipboard")
            ],
            children: [Glyph("\uE8C8", palette.Text, 16)],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                {
                    try
                    {
                        Clipboard.SetText(value);
                    }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                    }
                })
            ]);

        var valueText = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), value),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
                Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), VerticalAlignment.Center),
                Set(nameof(System.Windows.Controls.TextBlock.MinHeight), 32d),
                Set(nameof(System.Windows.Controls.TextBlock.Padding), new Thickness(0, 6, 0, 6))
            ]);
        return Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [GridLength.Auto],
            valueText.GridCell(0, 0),
            copy.GridCell(0, 1))
            .Margin(new Thickness(0, 0, 0, 12));
    }

    private static Element PageIconButton(string glyph, string label, bool isEnabled, GalleryPalette palette, Action onClick) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                Set(nameof(System.Windows.Controls.Control.IsEnabled), isEnabled),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8)),
                Set("AutomationProperties.Name", label),
                Set("ToolTip", label)
            ],
            children: [Glyph(glyph, palette.Text, 12)],
            events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())]);
}
