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
        var (forwardStack, setForwardStack) = UseState<IReadOnlyList<string>>(Array.Empty<string>());
        var (expandedIds, setExpandedIds) = UseState<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal));
        var (searchText, setSearchText) = UseState(string.Empty);
        var (isDarkTheme, setIsDarkTheme) = UseState(GalleryPalette.IsSystemDarkTheme);
        var (demoState, setDemoState) = UseState(GalleryDemoState.Empty);
        var palette = GalleryPalette.For(isDarkTheme);

        void SetDarkTheme(bool useDarkTheme)
        {
            setIsDarkTheme(useDarkTheme);
            if (Application.Current is { } application)
            {
                application.ThemeMode = useDarkTheme ? ThemeMode.Dark : ThemeMode.Light;
                if (application.MainWindow is { } window)
                {
                    window.Background = GalleryPalette.For(useDarkTheme).Window;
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
            setForwardStack(Array.Empty<string>());
            setActiveId(id);
            setExpandedIds(ExpandAncestors(id, expandedIds));
        }

        void NavigateBack()
        {
            if (backStack.Count == 0)
            {
                return;
            }

            setForwardStack([.. forwardStack, activeId]);
            setActiveId(backStack[^1]);
            setBackStack(backStack.Take(backStack.Count - 1).ToArray());
        }

        void NavigateForward()
        {
            if (forwardStack.Count == 0)
            {
                return;
            }

            setBackStack([.. backStack, activeId]);
            setActiveId(forwardStack[^1]);
            setForwardStack(forwardStack.Take(forwardStack.Count - 1).ToArray());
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
            searchText,
            setSearchText,
            palette,
            isDarkTheme,
            demoState,
            ChangeDemo,
            Navigate,
            SetDarkTheme,
            () => setDemoState(GalleryDemoState.Empty));

        return Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(44), new GridLength(1, GridUnitType.Star)],
            TitleBar(backStack.Count > 0, forwardStack.Count > 0, NavigateBack, NavigateForward, palette)
                .GridCell(0, 0),
            Grid(
                [new GridLength(256), new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                Border(
                    Sidebar(activeId, expandedIds, Navigate, SetExpanded, palette),
                    background: palette.Sidebar)
                    .GridCell(0, 0),
                Border(
                    ScrollViewer(page),
                    background: palette.Surface,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(8, 0, 0, 0),
                    padding: new Thickness(24, 16, 24, 0))
                    .GridCell(0, 1)
                    .Margin(new Thickness(4, 0, 0, 0))
            ).GridCell(1, 0)
        );
    }

    private static Element TitleBar(
        bool canGoBack,
        bool canGoForward,
        Action navigateBack,
        Action navigateForward,
        GalleryPalette palette)
    {
        return Grid(
            [GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            [new GridLength(44)],
            CaptionButton("\uE72B", "Back", canGoBack, navigateBack, palette)
                .GridCell(0, 0)
                .Margin(new Thickness(8, 0, 8, 0)),
            CaptionButton("\uE72A", "Forward", canGoForward, navigateForward, palette)
                .GridCell(0, 1)
                .IsVisible(canGoForward),
            HStack(0,
                    Native.WpfImage(
                            source: LoadImage("Assets/AppIcons/WPFGallery_48px.png"),
                            stretch: Stretch.Uniform)
                        .Width(20)
                        .VerticalAlignment(VerticalAlignment.Center),
                    TextBlock("WPF Gallery Reactor", 13, FontWeights.SemiBold, palette.Text)
                        .Margin(new Thickness(16, 0, 0, 0)))
                .VerticalAlignment(VerticalAlignment.Center)
                .GridCell(0, 2)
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
                    WpfNativeControlBuilder.Set(nameof(Control.Background), Brushes.Transparent),
                    WpfNativeControlBuilder.Set(nameof(Control.BorderBrush), Brushes.Transparent),
                    WpfNativeControlBuilder.Set(nameof(Control.BorderThickness), new Thickness(0)),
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

        var navScroll = ScrollViewer(VStack(3, navItems))
            .VerticalAlignment(VerticalAlignment.Stretch)
            .Margin(new Thickness(5, 0, 5, 0));

        var settings = NavigationButton(
            "\uE713",
            "Settings",
            isSelected: StringComparer.Ordinal.Equals(activeId, "Settings"),
            depth: 0,
            palette,
            () => navigate("Settings"));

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
        var mainButton = NavigationButton(entry.IconGlyph, entry.Title, isSelected, depth, palette, () => navigate(entry.UniqueId));

        Element row = mainButton;
        if (hasChildren)
        {
            row = Grid(
                [new GridLength(1, GridUnitType.Star), new GridLength(34)],
                [new GridLength(38)],
                mainButton.GridCell(0, 0),
                IconButton(isExpanded ? "\uE70D" : "\uE76C", isExpanded ? "Collapse " + entry.Title : "Expand " + entry.Title,
                        isEnabled: true,
                        () => setExpanded(entry.UniqueId, !isExpanded),
                        palette,
                        width: 30,
                        selected: isSelected)
                    .GridCell(0, 1)
                    .Margin(new Thickness(0, 0, 4, 0)));
        }

        var children = isExpanded && hasChildren
            ? VStack(2, entry.Items.Select(child => NavigationItem(
                child,
                activeId,
                depth + 1,
                expandedIds,
                navigate,
                setExpanded,
                palette)).ToArray())
            : null;

        return VStack(1, row, children).WithKey("nav:" + entry.UniqueId);
    }

    private static Element NavigationButton(
        string glyph,
        string title,
        bool isSelected,
        int depth,
        GalleryPalette palette,
        Action onClick)
    {
        var content = HStack(11,
            Glyph(glyph, isSelected ? palette.Text : palette.Muted, 16)
                .Width(18)
                .HorizontalAlignment(HorizontalAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center),
            TextBlock(title, 13, isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                    isSelected ? palette.Text : palette.Text, TextWrapping.NoWrap)
                .VerticalAlignment(VerticalAlignment.Center))
            .Margin(new Thickness(12 + depth * 12, 0, 6, 0));

        var button = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Background), Brushes.Transparent),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.BorderBrush), Brushes.Transparent),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(0)),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Stretch),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", title)
                ],
                children: [content],
                events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Height(38)
            .VerticalAlignment(VerticalAlignment.Center);

        var indicator = Border(null,
                background: isSelected ? palette.Accent : Brushes.Transparent,
                cornerRadius: new CornerRadius(2))
            .Width(3)
            .Height(18)
            .Margin(new Thickness(1, 0, 0, 0));

        var row = Grid(
            [new GridLength(3), new GridLength(1, GridUnitType.Star)],
            [new GridLength(38)],
            indicator.GridCell(0, 0),
            button.GridCell(0, 1));

        return Border(row,
                background: isSelected ? palette.AccentSoft : Brushes.Transparent,
                borderBrush: Brushes.Transparent,
                borderThickness: new Thickness(0),
                cornerRadius: new CornerRadius(6))
            .Margin(new Thickness(4, 0, 3, 0));
    }

    private static Element IconButton(
        string glyph,
        string automationName,
        bool isEnabled,
        Action onClick,
        GalleryPalette palette,
        double width = 36,
        bool selected = false)
    {
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Background), selected ? palette.AccentSoft : palette.Surface),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Foreground), isEnabled ? palette.Text : palette.Muted),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(1)),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.IsEnabled), isEnabled),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Center),
                    WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", automationName),
                    WpfNativeControlBuilder.Set("ToolTip", automationName)
                ],
                children: [Glyph(glyph, palette.Text, 15)],
                events: [WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Width(width)
            .Height(36)
            .VerticalAlignment(VerticalAlignment.Center)
            .Margin(new Thickness(0, 0, 4, 0));
    }

    private static Element Glyph(string text, Brush foreground, double size) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
        [
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.Text), text),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.FontSize), size),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.TextAlignment), TextAlignment.Center),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.NoWrap),
            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), VerticalAlignment.Center)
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
