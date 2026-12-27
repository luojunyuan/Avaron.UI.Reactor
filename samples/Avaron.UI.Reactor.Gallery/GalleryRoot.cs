using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;
using Native = Avaron.UI.Reactor.GeneratedWpfFactories;

namespace Avaron.UI.Reactor.Gallery;

internal sealed class GalleryRoot : Component
{
    public override Element Render()
    {
        var (activeId, setActiveId) = UseState("Home");
        var (backStack, setBackStack) = UseState<IReadOnlyList<string>>(Array.Empty<string>());
        var (expandedIds, setExpandedIds) = UseState<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal));
        var homeTileScrollViewerRef = UseElementRef();
        var (homeTileScrollMetrics, setHomeTileScrollMetrics) = UseState((HorizontalOffset: 0d, ScrollableWidth: 1d));
        var (themeMode, setThemeMode) = UseState(ThemeMode.System);
        var (demoState, setDemoState) = UseState(GalleryDemoState.Empty);
        var isDarkTheme = themeMode == ThemeMode.Dark ||
            (themeMode == ThemeMode.System && GalleryPalette.IsSystemDarkTheme);
        var palette = GalleryPalette.For(isDarkTheme);

        void ScrollHomeTiles(double offset)
        {
            if (homeTileScrollViewerRef.Current is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToHorizontalOffset(Math.Clamp(
                    scrollViewer.HorizontalOffset + offset,
                    0,
                    scrollViewer.ScrollableWidth));
            }
        }

        void UpdateHomeTileScrollMetrics(ScrollChangedEventArgs args)
        {
            var scrollableWidth = Math.Max(0, args.ExtentWidth - args.ViewportWidth);
            if (Math.Abs(homeTileScrollMetrics.HorizontalOffset - args.HorizontalOffset) < 0.5 &&
                Math.Abs(homeTileScrollMetrics.ScrollableWidth - scrollableWidth) < 0.5)
            {
                return;
            }

            setHomeTileScrollMetrics((args.HorizontalOffset, scrollableWidth));
        }

        void SetThemeMode(ThemeMode nextThemeMode)
        {
            setThemeMode(nextThemeMode);
            if (Application.Current is { } application)
            {
                application.ThemeMode = nextThemeMode;
                if (application.MainWindow is GalleryWindow window)
                {
                    var useDarkTheme = nextThemeMode == ThemeMode.Dark ||
                        (nextThemeMode == ThemeMode.System && GalleryPalette.IsSystemDarkTheme);
                    window.UpdateWindowBackground(GalleryPalette.For(useDarkTheme));
                }
            }
        }

        void Navigate(string id)
        {
            if (StringComparer.Ordinal.Equals(activeId, id))
            {
                return;
            }

            setBackStack([.. backStack, activeId]);
            setActiveId(id);
            setExpandedIds(ExpandAncestors(id, expandedIds));
        }

        void NavigateBack()
        {
            if (backStack.Count == 0)
            {
                return;
            }

            setActiveId(backStack[^1]);
            setBackStack(backStack.Take(backStack.Count - 1).ToArray());
        }

        void SetExpanded(string id, bool expanded)
        {
            var next = new HashSet<string>(expandedIds, StringComparer.Ordinal);
            if (expanded)
            {
                next.Add(id);
            }
            else
            {
                next.Remove(id);
            }

            setExpandedIds(next);
        }

        void ChangeDemo(string pageName, string key, object? value) =>
            setDemoState(demoState.Set(pageName, key, value));

        var entry = GalleryCatalog.Pages.FirstOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.UniqueId, activeId));
        var page = GalleryPages.Build(
            entry,
            activeId,
            palette,
            themeMode,
            demoState,
            ChangeDemo,
            Navigate,
            SetThemeMode,
            homeTileScrollViewerRef,
            homeTileScrollMetrics,
            ScrollHomeTiles,
            UpdateHomeTileScrollMetrics);
        return Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(44), new GridLength(1, GridUnitType.Star)],
            TitleBar(backStack.Count > 0, NavigateBack, palette)
                .GridCell(0, 0),
            Grid(
                [new GridLength(258), new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                Border(
                    Sidebar(activeId, expandedIds, Navigate, SetExpanded, palette),
                    background: palette.Sidebar)
                    .GridCell(0, 0),
                WpfNativeControlBuilder.Create<System.Windows.Controls.Border>(
                        properties:
                        [
                            WpfNativeControlBuilder.Set(nameof(FrameworkElement.Style), Application.Current?.TryFindResource("GallerySurfaceBorderStyle")),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Border.BorderBrush), palette.Border),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Border.BorderThickness), new Thickness(1)),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Border.CornerRadius), new CornerRadius(8, 0, 0, 0)),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Border.Padding), new Thickness(24, 16, 24, 0))
                        ],
                        children: [page])
                    .GridCell(0, 1)
                    .Margin(new Thickness(4, 0, 0, 0))
            ).GridCell(1, 0)
        );
    }

    private static Element TitleBar(
        bool canGoBack,
        Action navigateBack,
        GalleryPalette palette)
    {
        return Grid(
            [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            [new GridLength(44)],
            CaptionButton("\uE72B", "Back", canGoBack, navigateBack, palette)
                .GridCell(0, 0)
                .Margin(new Thickness(8, 0, 8, 0)),
            HStack(0,
                    Native.WpfImage(
                            source: LoadImage("Assets/AppIcons/WPFGallery_48px.png"),
                            stretch: Stretch.Uniform)
                        .Width(20)
                        .VerticalAlignment(VerticalAlignment.Center),
                    TextBlock("WPF Gallery", 12, FontWeights.Normal, palette.Text)
                        .Margin(new Thickness(16, 0, 0, 0)))
                .VerticalAlignment(VerticalAlignment.Center)
                .GridCell(0, 1)
                .Margin(new Thickness(4, 0, 0, 0))
        );
    }

    private static Element CaptionButton(
        string glyph,
        string automationName,
        bool isEnabled,
        Action onClick,
        GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(Control.Style), Application.Current?.TryFindResource("BorderlessButtonStyle")),
                    WpfNativeControlBuilder.Set(nameof(Control.MinWidth), 36d),
                    WpfNativeControlBuilder.Set(nameof(Control.Padding), new Thickness(0)),
                    WpfNativeControlBuilder.Set(nameof(Control.IsEnabled), isEnabled),
                    WpfNativeControlBuilder.Set(nameof(Control.HorizontalContentAlignment), HorizontalAlignment.Center),
                    WpfNativeControlBuilder.Set(nameof(Control.VerticalContentAlignment), VerticalAlignment.Center),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", automationName),
                    WpfNativeControlBuilder.Set("ToolTip", automationName),
                    WpfNativeControlBuilder.Set("WindowChrome.IsHitTestVisibleInChrome", true)
                ],
                children: [Glyph(glyph, isEnabled ? palette.Text : palette.Muted, 12)],
                events: [WpfNativeControlBuilder.On<Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Width(36)
            .Height(36)
            .VerticalAlignment(VerticalAlignment.Center);
    private static Element Sidebar(
        string activeId,
        IReadOnlySet<string> expandedIds,
        Action<string> navigate,
        Action<string, bool> setExpanded,
        GalleryPalette palette)
    {
        var navItems = GalleryCatalog.Entries.Select(entry => NavigationItem(
            entry,
            activeId,
            depth: 0,
            expandedIds,
            navigate,
            setExpanded,
            palette)).ToArray();

        var navScroll = ScrollViewer(VStack(4, navItems))
            .VerticalAlignment(VerticalAlignment.Stretch)
            .Margin(new Thickness(5, 8, 0, 0));

        var settings = NavigationButton(
            "\uE713",
            "Settings",
            isSelected: StringComparer.Ordinal.Equals(activeId, "Settings"),
            depth: 0,
            palette,
            () => navigate("Settings"),
            rowHeight: 36);

        return Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            navScroll.GridCell(0, 0),
            VStack(10,
                    Border(null, background: palette.Border)
                        .Height(1)
                        .Margin(new Thickness(8, 0, 8, 0)),
                    settings)
                .GridCell(1, 0)
                .Margin(new Thickness(0, 8, 0, 10))
        );
    }
    private static Element NavigationItem(
        GalleryEntry entry,
        string activeId,
        int depth,
        IReadOnlySet<string> expandedIds,
        Action<string> navigate,
        Action<string, bool> setExpanded,
        GalleryPalette palette)
    {
        var isSelected = StringComparer.Ordinal.Equals(entry.UniqueId, activeId);
        var hasChildren = entry.Items.Count > 0;
        var isExpanded = expandedIds.Contains(entry.UniqueId) || Contains(entry, activeId);
        var row = NavigationButton(
            entry.IconGlyph,
            entry.Title,
            isSelected,
            depth,
            palette,
            () => navigate(entry.UniqueId),
            hasChildren ? (isExpanded ? "\uE70D" : "\uE76C") : null,
            hasChildren ? (isExpanded ? "Collapse " : "Expand ") + entry.Title : null,
            hasChildren ? () => setExpanded(entry.UniqueId, !isExpanded) : null);

        var children = isExpanded && hasChildren
            ? VStack(4, entry.Items.Select(child => NavigationItem(
                child,
                activeId,
                depth + 1,
                expandedIds,
                navigate,
                setExpanded,
                palette)).ToArray())
            : null;

        return VStack(0, row, children).WithKey("nav:" + entry.UniqueId);
    }

    private static Element NavigationButton(
        string glyph,
        string title,
        bool isSelected,
        int depth,
        GalleryPalette palette,
        Action onClick,
        string? expandGlyph = null,
        string? expandAutomationName = null,
        Action? toggleExpanded = null,
        double rowHeight = 38)
    {
        var icon = string.IsNullOrEmpty(glyph)
            ? Border(null).Width(0)
            : Glyph(glyph, palette.Text, 16).Width(18).Height(20)
                .HorizontalAlignment(HorizontalAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center);
        // Keep an even line box so layout rounding doesn't compound across
        // the nested button and glyph when the OS uses fallback font metrics.
        var content = HStack(16,
            icon,
            TextBlock(title, 14, FontWeights.Normal, palette.Text, TextWrapping.NoWrap)
                .VerticalAlignment(VerticalAlignment.Center))
            .Height(24)
            .Margin(new Thickness(8, 0, 6, 0));

        var button = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Stretch),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", title)
                ],
                children: [content],
                events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Height(rowHeight)
            .VerticalAlignment(VerticalAlignment.Center);

        var expansionControl = expandGlyph is null
            ? Border(null).Width(16).Height(rowHeight)
            : IconButton(
                expandGlyph,
                expandAutomationName ?? title,
                palette,
                toggleExpanded ?? (() => { }));

        var itemContent = Grid(
            [new GridLength(16), new GridLength(1, GridUnitType.Star)],
            [new GridLength(rowHeight)],
            expansionControl.GridCell(0, 0),
            button.GridCell(0, 1))
            .Margin(new Thickness(6, 0, 0, 0));
        var indicator = Border(null,
                background: isSelected ? palette.Accent : Brushes.Transparent,
                cornerRadius: new CornerRadius(2))
            .Width(3)
            .Height(18)
            .Margin(new Thickness(1, 0, 0, 0));

        var row = Grid(
            [new GridLength(3), new GridLength(1, GridUnitType.Star)],
            [new GridLength(rowHeight)],
            indicator.GridCell(0, 0),
            itemContent.GridCell(0, 1));

        return Border(row,
                background: isSelected ? palette.NavigationSelection : Brushes.Transparent,
                borderBrush: Brushes.Transparent,
                borderThickness: new Thickness(0),
                cornerRadius: new CornerRadius(4))
            .Margin(new Thickness(4 + depth * 16, 0, 1, 0));
    }

    private static Element IconButton(
        string glyph,
        string automationName,
        GalleryPalette palette,
        Action onClick)
    {
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Center),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", automationName),
                    WpfNativeControlBuilder.Set("ToolTip", automationName)
                ],
                children: [Glyph(glyph, palette.Text, 10)],
                events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Width(16)
            .Height(38)
            .VerticalAlignment(VerticalAlignment.Center)
            .HorizontalAlignment(HorizontalAlignment.Center);
    }

    private static Element Glyph(
        string text,
        Brush foreground,
        double size,
        HorizontalAlignment horizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment verticalAlignment = VerticalAlignment.Center) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
        [
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.Text), text),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.FontSize), size),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.TextAlignment), TextAlignment.Center),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.NoWrap),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.HorizontalAlignment), horizontalAlignment),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), verticalAlignment)
        ]);

    private static TextBlockElement TextBlock(
        string text,
        double fontSize = 14,
        FontWeight? weight = null,
        Brush? foreground = null,
        TextWrapping wrapping = TextWrapping.Wrap,
        TextAlignment alignment = TextAlignment.Left) =>
        new(text, fontSize, weight, foreground, wrapping, alignment);

    private static BitmapImage LoadImage(string relativePath)
    {
        var uri = new Uri(
            $"pack://application:,,,/{GalleryCatalog.ResolveImagePath(relativePath)}",
            UriKind.Absolute);
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = uri;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static bool Contains(GalleryEntry entry, string id) =>
        StringComparer.Ordinal.Equals(entry.UniqueId, id) ||
        entry.Items.Any(child => Contains(child, id));

    private static IReadOnlySet<string> ExpandAncestors(string id, IReadOnlySet<string> previous)
    {
        var expanded = new HashSet<string>(previous, StringComparer.Ordinal);
        foreach (var entry in GalleryCatalog.Entries)
        {
            AddAncestors(entry, id, expanded);
        }

        return expanded;
    }

    private static bool AddAncestors(GalleryEntry parent, string id, ISet<string> expanded)
    {
        foreach (var child in parent.Items)
        {
            if (StringComparer.Ordinal.Equals(child.UniqueId, id) || AddAncestors(child, id, expanded))
            {
                expanded.Add(parent.UniqueId);
                return true;
            }
        }

        return false;
    }
}
