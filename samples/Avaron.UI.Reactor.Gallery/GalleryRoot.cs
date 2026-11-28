using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;
using Native = Avaron.UI.Reactor.GeneratedWpfFactories;

namespace Avaron.UI.Reactor.Gallery;

internal sealed class GalleryRoot : Component
{
    public override Element Render()
    {
        var (activeId, setActiveId) = UseState("Home");
        var (search, setSearch) = UseState(string.Empty);
        var (previousId, setPreviousId) = UseState<string?>(null);
        var (forwardId, setForwardId) = UseState<string?>(null);
        var (clickCount, setClickCount) = UseState(0);
        var (name, setName) = UseState("Ada Lovelace");
        var (isChecked, setIsChecked) = UseState(true);
        var (sliderValue, setSliderValue) = UseState(36d);
        var (selectedIndex, setSelectedIndex) = UseState(0);
        var (selectedRadio, setSelectedRadio) = UseState("WPF");
        var (selectedDate, setSelectedDate) = UseState<DateTime?>(DateTime.Today);
        var (darkTheme, setDarkTheme) = UseState(false);
        var (colorSectionIndex, setColorSectionIndex) = UseState(0);
        var (searchFocusGeneration, setSearchFocusGeneration) = UseState(0);
        var searchRef = UseElementRef();
        var pageTitleRef = UseElementRef();
        GalleryPalette.SetDarkTheme(darkTheme);

        UseFocus(searchRef, searchFocusGeneration > 0, searchFocusGeneration);
        var pageTitle = GalleryCatalog.Pages.FirstOrDefault(entry => entry.UniqueId == activeId)?.Title ?? "Settings";
        UseAnnounce(pageTitleRef, pageTitle, AutomationLiveSetting.Polite, activeId);

        void Navigate(string id)
        {
            if (StringComparer.Ordinal.Equals(activeId, id))
            {
                return;
            }

            setPreviousId(activeId);
            setForwardId(null);
            setActiveId(id);
        }

        void NavigateBack()
        {
            if (previousId is null)
            {
                return;
            }

            setForwardId(activeId);
            setActiveId(previousId);
            setPreviousId(null);
        }

        void NavigateForward()
        {
            if (forwardId is null)
            {
                return;
            }

            setPreviousId(activeId);
            setActiveId(forwardId);
            setForwardId(null);
        }

        var selectedEntry = GalleryCatalog.Pages.FirstOrDefault(entry =>
            StringComparer.Ordinal.Equals(entry.UniqueId, activeId));
        var demo = new GalleryDemoState(
            clickCount,
            setClickCount,
            name,
            setName,
            isChecked,
            setIsChecked,
            sliderValue,
            setSliderValue,
            selectedIndex,
            setSelectedIndex,
            selectedRadio,
            setSelectedRadio,
            selectedDate,
            setSelectedDate,
            darkTheme,
            setDarkTheme,
            colorSectionIndex,
            setColorSectionIndex);

        return Border(
            Grid(
                [new GridLength(272), new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
                TopBar(activeId, search, setSearch, previousId is not null, forwardId is not null,
                    NavigateBack, NavigateForward, () => Navigate("Settings"), darkTheme, setDarkTheme,
                    searchRef, pageTitleRef, () => setSearchFocusGeneration(searchFocusGeneration + 1))
                    .GridCell(0, 0, columnSpan: 2),
                Sidebar(activeId, search, Navigate).GridCell(1, 0),
                ScrollViewer(GalleryPages.Build(selectedEntry, demo, Navigate))
                    .GridCell(1, 1)
                    .Margin(new Thickness(0, 0, 0, 0))),
            background: darkTheme ? GalleryPalette.DarkCanvas : GalleryPalette.Canvas);
    }

    private static BorderElement TopBar(
        string activeId,
        string search,
        Action<string> setSearch,
        bool canGoBack,
        bool canGoForward,
        Action goBack,
        Action goForward,
        Action openSettings,
        bool darkTheme,
        Action<bool> setDarkTheme,
        Ref<FrameworkElement?> searchRef,
        Ref<FrameworkElement?> pageTitleRef,
        Action requestSearchFocus)
    {
        var title = GalleryCatalog.Pages.FirstOrDefault(entry => entry.UniqueId == activeId)?.Title ?? "Settings";
        var historyButtons = HStack(6,
            Native.WpfButton(content: "‹", onClick: (_, _) => goBack(), isEnabled: canGoBack,
                padding: new Thickness(8, 5, 8, 5), toolTip: "Back"),
            Native.WpfButton(content: "›", onClick: (_, _) => goForward(), isEnabled: canGoForward,
                padding: new Thickness(8, 5, 8, 5), toolTip: "Forward"));
        var searchBox = Native.WpfTextBox(
                text: search,
                onTextChanged: (textBox, _) => setSearch(textBox.Text),
                padding: new Thickness(10, 6, 10, 6),
                toolTip: "Search pages and controls",
                elementRef: searchRef)
            .Width(280)
            .Height(36);
        var searchFocusButton = Native.WpfButton(
            content: "Find",
            onClick: (_, _) => requestSearchFocus(),
            padding: new Thickness(10, 6, 10, 6),
            toolTip: "Focus the search box");

        var themeButton = Native.WpfButton(
            content: darkTheme ? "☀" : "◐",
            onClick: (_, _) => setDarkTheme(!darkTheme),
            padding: new Thickness(10, 6, 10, 6),
            toolTip: "Toggle theme");
        var settingsButton = Native.WpfButton(
            content: "Settings",
            onClick: (_, _) => openSettings(),
            padding: new Thickness(12, 6, 12, 6));

        return Border(
            Grid(
                [GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto],
                [GridLength.Auto],
                historyButtons.GridCell(0, 0).VerticalAlignment(VerticalAlignment.Center),
                Native.WpfTextBlock(text: title, fontSize: 16, fontWeight: FontWeights.SemiBold, elementRef: pageTitleRef)
                    .GridCell(0, 1)
                    .VerticalAlignment(VerticalAlignment.Center)
                    .Margin(new Thickness(18, 0, 0, 0)),
                searchBox.GridCell(0, 2).VerticalAlignment(VerticalAlignment.Center).Margin(new Thickness(8, 0, 0, 0)),
                searchFocusButton.GridCell(0, 3).VerticalAlignment(VerticalAlignment.Center).Margin(new Thickness(8, 0, 0, 0)),
                themeButton.GridCell(0, 4).VerticalAlignment(VerticalAlignment.Center).Margin(new Thickness(8, 0, 0, 0)),
                settingsButton.GridCell(0, 5).VerticalAlignment(VerticalAlignment.Center).Margin(new Thickness(8, 0, 0, 0))),
            background: darkTheme ? GalleryPalette.DarkSurface : Brushes.White,
            borderBrush: darkTheme ? GalleryPalette.DarkBorder : GalleryPalette.Border,
            borderThickness: new Thickness(0, 0, 0, 1),
            padding: new Thickness(20, 10, 24, 10));
    }

    private static BorderElement Sidebar(string activeId, string search, Action<string> navigate)
    {
        var navigation = GalleryCatalog.Filter(search)
            .Select(entry => NavigationItem(entry, activeId, navigate))
            .ToArray();

        var tree = Native.WpfTreeView(
                children: navigation,
                onSelectedItemChanged: (_, args) =>
                {
                    if (args.NewValue is TreeViewItem item && item.Tag is string id)
                    {
                        navigate(id);
                    }
                },
                background: Brushes.Transparent,
                borderBrush: Brushes.Transparent,
                borderThickness: new Thickness(0),
                padding: new Thickness(0))
            .VerticalAlignment(VerticalAlignment.Stretch);

        var brand = Border(
            HStack(12,
                Border(
                    Native.WpfTextBlock(text: "W", fontSize: 18, fontWeight: FontWeights.Bold,
                        foreground: Brushes.White, textAlignment: TextAlignment.Center),
                    background: GalleryPalette.Accent,
                    cornerRadius: new CornerRadius(10),
                    padding: new Thickness(9)),
                VStack(2,
                    Native.WpfTextBlock(text: "WPF GALLERY", fontSize: 12,
                        fontWeight: FontWeights.Bold, foreground: Brushes.White),
                    Native.WpfTextBlock(text: "AVARON UI REACTOR", fontSize: 10,
                        foreground: GalleryPalette.SidebarMuted))),
            padding: new Thickness(20, 20, 16, 16));

        var footer = Border(
            VStack(8,
                Separator(),
                Native.WpfButton(
                    content: "Home",
                    onClick: (_, _) => navigate("Home"),
                    horizontalContentAlignment: HorizontalAlignment.Left,
                    foreground: GalleryPalette.SidebarText,
                    background: Brushes.Transparent,
                    padding: new Thickness(10, 8, 10, 8))),
            padding: new Thickness(12, 8, 12, 14));

        return Border(
            Grid(
                [new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto],
                brand.GridCell(0, 0),
                tree.GridCell(1, 0).Margin(new Thickness(8, 0, 6, 0)),
                footer.GridCell(2, 0)),
            background: GalleryPalette.Sidebar,
            borderBrush: GalleryPalette.Sidebar,
            borderThickness: new Thickness(0),
            padding: new Thickness(0, 0, 0, 4));
    }

    private static Element NavigationItem(GalleryEntry entry, string activeId, Action<string> navigate)
    {
        var children = entry.Items.Select(child => NavigationItem(child, activeId, navigate)).ToArray();
        return Native.WpfTreeViewItem(
            children: children,
            header: entry.Title,
            tag: entry.UniqueId,
            isExpanded: children.Length > 0,
            isSelected: StringComparer.Ordinal.Equals(entry.UniqueId, activeId),
            isEnabled: true,
            foreground: GalleryPalette.SidebarText,
            fontSize: 13,
            padding: new Thickness(4, 5, 4, 5));
    }
}

internal sealed record GalleryDemoState(
    int ClickCount,
    Action<int> SetClickCount,
    string Name,
    Action<string> SetName,
    bool IsChecked,
    Action<bool> SetIsChecked,
    double SliderValue,
    Action<double> SetSliderValue,
    int SelectedIndex,
    Action<int> SetSelectedIndex,
    string SelectedRadio,
    Action<string> SetSelectedRadio,
    DateTime? SelectedDate,
    Action<DateTime?> SetSelectedDate,
    bool DarkTheme,
    Action<bool> SetDarkTheme,
    int ColorSectionIndex,
    Action<int> SetColorSectionIndex);
