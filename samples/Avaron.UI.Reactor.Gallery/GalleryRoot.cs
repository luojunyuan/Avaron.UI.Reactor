using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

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
        var (isDarkTheme, setIsDarkTheme) = UseState(false);
        var (demoState, setDemoState) = UseState(GalleryDemoState.Empty);
        var palette = GalleryPalette.For(isDarkTheme);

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
            palette,
            isDarkTheme,
            demoState,
            ChangeDemo,
            Navigate,
            setIsDarkTheme,
            () => setDemoState(GalleryDemoState.Empty));

        return Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(68), new GridLength(1, GridUnitType.Star)],
            Header(backStack.Count > 0, forwardStack.Count > 0, NavigateBack, NavigateForward, searchText, setSearchText, palette)
                .GridCell(0, 0),
            Grid(
                [new GridLength(274), new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                Sidebar(activeId, searchText, expandedIds, Navigate, SetExpanded, palette)
                    .GridCell(0, 0),
                Border(
                    ScrollViewer(page),
                    background: palette.Surface,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(12),
                    padding: new Thickness(28, 24, 28, 36))
                    .GridCell(0, 1)
                    .Margin(new Thickness(0, 0, 20, 20))
            ).GridCell(1, 0)
        );
    }

    private static Element Header(
        bool canGoBack,
        bool canGoForward,
        Action navigateBack,
        Action navigateForward,
        string searchText,
        Action<string> setSearchText,
        GalleryPalette palette)
    {
        var mark = Border(
                TextBlock("R", 18, FontWeights.Bold, Brushes.White, TextWrapping.NoWrap, TextAlignment.Center)
                    .VerticalAlignment(VerticalAlignment.Center),
                background: palette.Accent,
                cornerRadius: new CornerRadius(10),
                padding: new Thickness(8, 2, 8, 2))
            .Width(38)
            .Height(38);

        var identity = HStack(12,
                mark,
                VStack(2,
                    TextBlock("WPF Gallery Reactor", 17, FontWeights.SemiBold, palette.Text),
                    TextBlock(".NET 11  ·  Avaron.UI.Reactor", 11, FontWeights.Normal, palette.Muted)))
            .VerticalAlignment(VerticalAlignment.Center);

        var search = Border(
                HStack(8,
                    Glyph("\uE721", palette.Muted, 15),
                    new TextBoxElement(searchText, setSearchText, Background: palette.Surface, Foreground: palette.Text, Padding: new Thickness(0))
                        .WithKey("gallery-search")
                        .Height(34)
                        .Width(230)
                        .VerticalAlignment(VerticalAlignment.Center)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(8),
                padding: new Thickness(10, 0, 8, 0))
            .Height(40)
            .VerticalAlignment(VerticalAlignment.Center);

        return Grid(
            [GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [new GridLength(68)],
            IconButton("\uE72B", "Back", canGoBack, navigateBack, palette)
                .GridCell(0, 0)
                .Margin(new Thickness(18, 0, 4, 0)),
            IconButton("\uE72A", "Forward", canGoForward, navigateForward, palette)
                .GridCell(0, 1),
            identity
                .GridCell(0, 2)
                .Margin(new Thickness(18, 0, 0, 0)),
            search
                .GridCell(0, 3)
                .Margin(new Thickness(0, 0, 20, 0))
        );
    }

    private static Element Sidebar(
        string activeId,
        string searchText,
        IReadOnlySet<string> expandedIds,
        Action<string> navigate,
        Action<string, bool> setExpanded,
        GalleryPalette palette)
    {
        var entries = GalleryCatalog.Filter(searchText);
        var forceExpand = !string.IsNullOrWhiteSpace(searchText);
        var navItems = entries.Select(entry => NavigationItem(
            entry,
            activeId,
            depth: 0,
            expandedIds,
            forceExpand,
            navigate,
            setExpanded,
            palette)).ToArray();

        var navScroll = ScrollViewer(VStack(3, navItems))
            .VerticalAlignment(VerticalAlignment.Stretch)
            .Margin(new Thickness(7, 0, 7, 0));

        var settings = NavigationButton(
            "\uE713",
            "Settings",
            isSelected: StringComparer.Ordinal.Equals(activeId, "Settings"),
            depth: 0,
            palette,
            () => navigate("Settings"));

        return Grid(
                [new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto],
                TextBlock("LIBRARY", 11, FontWeights.SemiBold, palette.Muted)
                    .Margin(new Thickness(16, 13, 0, 8))
                    .GridCell(0, 0),
                navScroll.GridCell(1, 0),
                VStack(10,
                        Border(null, background: palette.Border)
                            .Height(1)
                            .Margin(new Thickness(10, 0, 10, 0)),
                        settings)
                    .GridCell(2, 0)
                    .Margin(new Thickness(0, 8, 0, 14))
            )
            .Margin(new Thickness(0, 4, 14, 0));
    }

    private static Element NavigationItem(
        GalleryEntry entry,
        string activeId,
        int depth,
        IReadOnlySet<string> expandedIds,
        bool forceExpand,
        Action<string> navigate,
        Action<string, bool> setExpanded,
        GalleryPalette palette)
    {
        var isSelected = StringComparer.Ordinal.Equals(entry.UniqueId, activeId);
        var hasChildren = entry.Items.Count > 0;
        var isExpanded = forceExpand || expandedIds.Contains(entry.UniqueId) || Contains(entry, activeId);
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
                forceExpand,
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
            Glyph(glyph, isSelected ? palette.Accent : palette.Muted, 16)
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

        return Border(button,
                background: isSelected ? palette.AccentSoft : Brushes.Transparent,
                borderBrush: isSelected ? palette.Border : Brushes.Transparent,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(7))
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
