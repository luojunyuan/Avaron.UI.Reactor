using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;
using Native = Avaron.UI.Reactor.GeneratedWpfFactories;

namespace Avaron.UI.Reactor.Gallery;

internal sealed class GalleryRoot : Component
{
    private readonly GalleryPageViewModelStore _viewModels = new();
    private readonly GalleryWindow _window;

    public GalleryRoot(GalleryWindow window) => _window = window;

    public override Element Render()
    {
        var (activeId, setActiveId) = UseState("Home");
        var (backStack, setBackStack) = UseState<IReadOnlyList<string>>(Array.Empty<string>());
        var (forwardStack, setForwardStack) = UseState<IReadOnlyList<string>>(Array.Empty<string>());
        var (expandedIds, setExpandedIds) = UseState<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal));
        var (isMaximized, setIsMaximized) = UseState(_window.WindowState == WindowState.Maximized);
        var (showCaptionButtons, setShowCaptionButtons) = UseState(GalleryWindow.ShouldShowCustomCaptionButtons);
        var pageTitleRef = UseElementRef();

        UseEffect(() =>
        {
            void UpdateWindowState()
            {
                setIsMaximized(_window.WindowState == WindowState.Maximized);
                setShowCaptionButtons(GalleryWindow.ShouldShowCustomCaptionButtons);
            }

            EventHandler onWindowStateChanged = (_, _) => UpdateWindowState();
            PropertyChangedEventHandler onSystemParametersChanged = (_, args) =>
            {
                if (args.PropertyName == nameof(SystemParameters.HighContrast))
                {
                    UpdateWindowState();
                }
            };

            _window.StateChanged += onWindowStateChanged;
            _window.Activated += onWindowStateChanged;
            _window.Deactivated += onWindowStateChanged;
            SystemParameters.StaticPropertyChanged += onSystemParametersChanged;
            return () =>
            {
                _window.StateChanged -= onWindowStateChanged;
                _window.Activated -= onWindowStateChanged;
                _window.Deactivated -= onWindowStateChanged;
                SystemParameters.StaticPropertyChanged -= onSystemParametersChanged;
            };
        }, _window);

        var selectedEntry = GalleryCatalog.Pages.FirstOrDefault(entry =>
            StringComparer.Ordinal.Equals(entry.UniqueId, activeId));
        var pageTitle = selectedEntry?.Title ?? "Settings";
        UseAnnounce(pageTitleRef, pageTitle, AutomationLiveSetting.Polite, activeId);

        void Navigate(string id, bool adjustFocus = true)
        {
            if (StringComparer.Ordinal.Equals(activeId, id))
            {
                return;
            }

            _viewModels.RequestPageFocus(adjustFocus);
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

            var id = backStack[^1];
            _viewModels.RequestPageFocus(shouldFocus: true);
            setBackStack(backStack.Take(backStack.Count - 1).ToArray());
            setForwardStack([.. forwardStack, activeId]);
            setActiveId(id);
            setExpandedIds(ExpandAncestors(id, expandedIds));
        }

        void NavigateForward()
        {
            if (forwardStack.Count == 0)
            {
                return;
            }

            var id = forwardStack[^1];
            _viewModels.RequestPageFocus(shouldFocus: true);
            setForwardStack(forwardStack.Take(forwardStack.Count - 1).ToArray());
            setBackStack([.. backStack, activeId]);
            setActiveId(id);
            setExpandedIds(ExpandAncestors(id, expandedIds));
        }

        void NavigateToPage(Type pageType, bool adjustFocus)
        {
            var entry = GalleryCatalog.Pages.FirstOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.PageName, pageType.Name));
            if (entry is not null)
            {
                Navigate(entry.UniqueId, adjustFocus);
            }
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

        _viewModels.SetNavigation(
            NavigateToPage,
            NavigateBack,
            NavigateForward,
            () => backStack.Count > 0,
            () => forwardStack.Count > 0);
        var pageName = selectedEntry?.PageName ?? "SettingsPage";
        _viewModels.SetActivePage(pageName);
        var pageContent = GalleryPages.Build(selectedEntry, _viewModels);
        var pageFrame = WpfNativeControlBuilder.Create<Frame>(
            properties:
            [
                WpfNativeControlBuilder.Set(nameof(Frame.NavigationUIVisibility), NavigationUIVisibility.Hidden)
            ],
            children: [pageContent]);

        return Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(44), new GridLength(1, GridUnitType.Star)],
            TitleBar(backStack.Count > 0, isMaximized, showCaptionButtons, NavigateBack, pageTitleRef)
                .GridCell(0, 0),
            Grid(
                [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
                [new GridLength(1, GridUnitType.Star)],
                Sidebar(activeId, id => Navigate(id), expandedIds, SetExpanded)
                    .GridCell(0, 0),
                WpfNativeControlBuilder.Create<Border>(
                    properties:
                    [
                        WpfNativeControlBuilder.Set("Background", new WpfResourceValue("LayerFillColorDefaultBrush", IsDynamic: true)),
                        WpfNativeControlBuilder.Set("BorderBrush", new WpfResourceValue("CardStrokeColorDefaultBrush", IsDynamic: true)),
                        WpfNativeControlBuilder.Set("BorderThickness", new Thickness(1)),
                        WpfNativeControlBuilder.Set("CornerRadius", new CornerRadius(8, 0, 0, 0)),
                        WpfNativeControlBuilder.Set("Padding", new Thickness(24, 16, 24, 0))
                    ],
                    children: [pageFrame])
                    .GridCell(0, 1)
                    .Margin(new Thickness(4, 0, 0, 0)))
                .GridCell(1, 0));
    }

    private static Element TitleBar(
        bool canNavigateBack,
        bool isMaximized,
        bool showCaptionButtons,
        Action goBack,
        Ref<FrameworkElement?> pageTitleRef)
    {
        return Grid(
            [GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto],
            [new GridLength(44)],
            WpfNativeControlBuilder.Create<Button>(
                    properties:
                    [
                        WpfNativeControlBuilder.Set("IsEnabled", canNavigateBack),
                        WpfNativeControlBuilder.Set("MinWidth", 36d),
                        WpfNativeControlBuilder.Set("Padding", new Thickness(0)),
                        WpfNativeControlBuilder.Set("Style", GalleryPalette.ResourceStyle("BorderlessButtonStyle")),
                        WpfNativeControlBuilder.Set("AutomationProperties.Name", "Back"),
                        WpfNativeControlBuilder.Set("ToolTip", "Back"),
                        WpfNativeControlBuilder.Set("WindowChrome.IsHitTestVisibleInChrome", true)
                    ],
                    children:
                    [
                        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                        [
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.Text), "\uE72B"),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.FontSize), 12d),
                            WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), VerticalAlignment.Center)
                        ])
                    ],
                    events: [WpfNativeControlBuilder.On<Button, RoutedEventArgs>("Click", (_, _) => goBack())])
                .Width(36)
                .Height(36)
                .GridCell(0, 0)
                .Margin(new Thickness(8, 0, 8, 0))
                .VerticalAlignment(VerticalAlignment.Center),
            HStack(0,
                    Native.WpfImage(source: LoadImage("Assets/AppIcons/WPFGallery_48px.png"), stretch: Stretch.Uniform)
                        .Width(20)
                        .VerticalAlignment(VerticalAlignment.Center),
                    WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                    [
                        WpfNativeControlBuilder.Set("Text", "WPF Gallery Reactor"),
                        WpfNativeControlBuilder.Set("Style", GalleryPalette.ResourceStyle("CaptionTextBlockStyle")),
                        WpfNativeControlBuilder.Set("AutomationProperties.HeadingLevel", AutomationHeadingLevel.Level1),
                        WpfNativeControlBuilder.Set("VerticalAlignment", VerticalAlignment.Center)
                    ])
                    .Margin(new Thickness(16, 0, 0, 0))
                    .WithElementRef(pageTitleRef))
                .GridCell(0, 1)
                .Margin(new Thickness(4, 0, 0, 0)),
            ChromeButton("\uE921", () => SetWindowState(WindowState.Minimized), 10)
                .GridCell(0, 2)
                .IsVisible(showCaptionButtons),
            ChromeButton(isMaximized ? "\uE923" : "\uE922", () => ToggleMaximize(), 10)
                .GridCell(0, 3)
                .IsVisible(showCaptionButtons),
            ChromeButton("\uE711", () => Application.Current?.MainWindow?.Close(), 16)
                .GridCell(0, 4)
                .IsVisible(showCaptionButtons));
    }

    private static Element ChromeButton(string glyph, Action onClick, double fontSize) =>
        WpfNativeControlBuilder.Create<Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set("Content", glyph),
                    WpfNativeControlBuilder.Set("Style", GalleryPalette.ResourceStyle(
                        glyph == "\uE711" ? "TitleBarDefaultCloseButtonStyle" : "TitleBarDefaultButtonStyle")),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", glyph switch
                    {
                        "\uE921" => "Minimize",
                        "\uE922" or "\uE923" => "Maximize",
                        _ => "Close"
                    }),
                    WpfNativeControlBuilder.Set("FontFamily", new FontFamily("Segoe Fluent Icons")),
                    WpfNativeControlBuilder.Set("FontSize", fontSize),
                    WpfNativeControlBuilder.Set("Padding", new Thickness(0)),
                    WpfNativeControlBuilder.Set("ToolTip", glyph switch
                    {
                        "\uE921" => "Minimize",
                        "\uE922" or "\uE923" => "Maximize",
                        _ => "Close"
                    }),
                    WpfNativeControlBuilder.Set("WindowChrome.IsHitTestVisibleInChrome", true)
                ],
                events: [WpfNativeControlBuilder.On<Button, RoutedEventArgs>("Click", (_, _) => onClick())])
            .Width(48)
            .Height(32)
            .VerticalAlignment(VerticalAlignment.Center);

    private static void SetWindowState(WindowState state)
    {
        if (Application.Current?.MainWindow is { } window)
        {
            window.WindowState = state;
        }
    }

    private static void ToggleMaximize()
    {
        if (Application.Current?.MainWindow is not { } window)
        {
            return;
        }

        window.WindowState = window.WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private static Element Sidebar(
        string activeId,
        Action<string> navigate,
        IReadOnlySet<string> expandedIds,
        Action<string, bool> setExpanded)
    {
        var items = GalleryCatalog.Entries
            .Select(entry => NavigationItem(entry, activeId, navigate, expandedIds, setExpanded))
            .ToArray();

        var tree = WpfNativeControlBuilder.Create<TreeView>(
                properties:
                [
                    WpfNativeControlBuilder.Set("Background", Brushes.Transparent),
                    WpfNativeControlBuilder.Set("BorderBrush", Brushes.Transparent),
                    WpfNativeControlBuilder.Set("BorderThickness", new Thickness(0)),
                    WpfNativeControlBuilder.Set("Padding", new Thickness(0)),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", "Navigation Pane")
                ],
                children: items)
            .VerticalAlignment(VerticalAlignment.Stretch)
            .Margin(new Thickness(8, 8, 0, 0));

        var settingsContent = HStack(8,
                Native.WpfTextBlock(text: "\uE713", fontFamily: new FontFamily("Segoe Fluent Icons"))
                    .VerticalAlignment(VerticalAlignment.Center),
                Native.WpfTextBlock(text: "Settings")
                    .VerticalAlignment(VerticalAlignment.Center))
            .Margin(new Thickness(11, 0, 0, 0));
        var settingsButton = WpfNativeControlBuilder.Create<Button>(
                properties:
                [
                    WpfNativeControlBuilder.Set("Padding", new Thickness(0)),
                    WpfNativeControlBuilder.Set("HorizontalContentAlignment", HorizontalAlignment.Left),
                    WpfNativeControlBuilder.Set("VerticalContentAlignment", VerticalAlignment.Center),
                    WpfNativeControlBuilder.Set("Style", GalleryPalette.ResourceStyle("BorderlessButtonStyle")),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", "Settings"),
                    WpfNativeControlBuilder.Set("ToolTip", "Settings")
                ],
                children: [settingsContent],
                events: [WpfNativeControlBuilder.On<Button, RoutedEventArgs>("Click", (button, _) =>
                {
                    navigate("Settings");
                    UIElementAutomationPeer.CreatePeerForElement(button)?.RaiseNotificationEvent(
                        AutomationNotificationKind.Other,
                        AutomationNotificationProcessing.ImportantMostRecent,
                        "Settings Page Opened",
                        "ButtonClickedActivity");
                })])
            .Width(250)
            .Height(36)
            .Margin(new Thickness(0, 4, 0, 0));

        return Grid(
                [GridLength.Auto],
                [GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto],
                Border(null).GridCell(0, 0),
                tree.GridCell(1, 0),
                VStack(0,
                        Separator(),
                        settingsButton)
                    .GridCell(2, 0)
                    .Margin(new Thickness(8, 10, 0, 10))
        );
    }

    private static Element NavigationItem(
        GalleryEntry entry,
        string activeId,
        Action<string> navigate,
        IReadOnlySet<string> expandedIds,
        Action<string, bool> setExpanded)
    {
        var children = entry.Items
            .Select(child => NavigationItem(child, activeId, navigate, expandedIds, setExpanded))
            .ToArray();
        var isAncestor = entry.Items.Any(item => Contains(item, activeId));
        var isExpanded = expandedIds.Contains(entry.UniqueId) || isAncestor;
        var header = Grid(
            [GridLength.Auto, new GridLength(16), new GridLength(1, GridUnitType.Star)],
            [new GridLength(1, GridUnitType.Star)],
            WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                [
                    WpfNativeControlBuilder.Set("Text", entry.IconGlyph),
                    WpfNativeControlBuilder.Set("FontFamily", new FontFamily("Segoe Fluent Icons")),
                    WpfNativeControlBuilder.Set("FontSize", 16d),
                    WpfNativeControlBuilder.Set("TextWrapping", TextWrapping.NoWrap),
                    WpfNativeControlBuilder.Set("MaxWidth", 16d),
                    WpfNativeControlBuilder.Set("AutomationProperties.Name", entry.Title + " Page")
                ])
                .IsVisible(!string.IsNullOrWhiteSpace(entry.IconGlyph))
                .VerticalAlignment(VerticalAlignment.Center)
                .GridCell(0, 0),
            Native.WpfTextBlock(text: entry.Title, fontSize: 14d, textWrapping: TextWrapping.NoWrap)
                .VerticalAlignment(VerticalAlignment.Center)
                .GridCell(0, 2))
            .MinHeight(34)
            .VerticalAlignment(VerticalAlignment.Center);

        return WpfNativeControlBuilder.Create<TreeViewItem>(
            properties:
            [
                WpfNativeControlBuilder.Set("Tag", entry.UniqueId),
                WpfNativeControlBuilder.Set("IsExpanded", isExpanded),
                WpfNativeControlBuilder.Set("IsSelected", StringComparer.Ordinal.Equals(entry.UniqueId, activeId)),
                WpfNativeControlBuilder.Set(nameof(TreeViewItem.MinHeight), 42d),
                WpfNativeControlBuilder.Set(nameof(Control.VerticalContentAlignment), VerticalAlignment.Center)
            ],
            children: children,
            header: header,
            events:
            [
                WpfNativeControlBuilder.On<TreeViewItem, RoutedEventArgs>("Selected", (item, args) =>
                {
                    if (ReferenceEquals(args.OriginalSource, item) && item.Tag is string id)
                    {
                        navigate(id);
                    }
                }),
                WpfNativeControlBuilder.On<TreeViewItem, RoutedEventArgs>("Expanded", (_, _) => setExpanded(entry.UniqueId, true)),
                WpfNativeControlBuilder.On<TreeViewItem, RoutedEventArgs>("Collapsed", (_, _) => setExpanded(entry.UniqueId, false)),
                WpfNativeControlBuilder.On<TreeViewItem, MouseButtonEventArgs>("PreviewMouseLeftButtonUp", (item, args) =>
                {
                    if (args.OriginalSource is not ToggleButton && item.IsSelected && item.HasItems)
                    {
                        item.IsExpanded = !item.IsExpanded;
                    }
                })
            ]);
    }

    private static IReadOnlySet<string> ExpandAncestors(string id, IReadOnlySet<string> previous)
    {
        var expanded = new HashSet<string>(previous, StringComparer.Ordinal);
        foreach (var entry in GalleryCatalog.Entries)
        {
            if (AddAncestors(entry, id, expanded))
            {
                break;
            }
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

    private static bool Contains(GalleryEntry entry, string id) =>
        entry.Items.Any(item => StringComparer.Ordinal.Equals(item.UniqueId, id) || Contains(item, id));

    private static BitmapImage LoadImage(string path)
    {
        var uri = new Uri($"pack://application:,,,/{GalleryCatalog.ResolveImagePath(path)}", UriKind.Absolute);
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = uri;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
