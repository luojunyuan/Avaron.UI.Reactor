using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;

namespace Avaron.UI.Reactor;

// WinUI has a number of navigation controls which do not have a WPF equivalent.
// These small WPF controls deliberately expose the same stateful surface while
// using ordinary WPF panels and selectors underneath.  Keeping the controls in
// this assembly (instead of rendering a decorative Border) means keyboard/mouse
// interaction, selection changes and navigation events continue to work.

public enum NavigationViewPaneDisplayMode
{
    Auto,
    Left,
    LeftCompact,
    LeftMinimal,
    Top,
}

public enum NavigationViewDisplayMode
{
    Minimal,
    Compact,
    Expanded,
}

public enum NavigationViewBackButtonVisible
{
    Auto,
    Visible,
    Collapsed,
}

public enum NavigationViewSelectionFollowsFocus
{
    Disabled,
    Enabled,
}

public enum NavigationViewOverflowLabelMode
{
    MoreLabel,
    NoLabel,
}

public enum NavigationViewShoulderNavigationEnabled
{
    Never,
    WhenRSNavigation,
    Always,
}

public enum SplitViewDisplayMode
{
    Overlay,
    Inline,
    CompactOverlay,
    CompactInline,
}

public enum LightDismissOverlayMode
{
    Auto,
    On,
    Off,
}

public enum PipsPagerWrapMode
{
    None,
    Wrap,
}

public enum PipsPagerButtonVisibility
{
    Collapsed,
    Visible,
    VisibleOnPointerOver,
}

public enum WindowTitleBarHeight
{
    Standard,
    Tall,
    Collapsed,
}

public enum WindowTitleBarTheme
{
    Legacy,
    UseDefaultAppMode,
    Light,
    Dark,
}

public sealed record NavigationViewItemData(string Content, string? Icon = null, string? Tag = null)
{
    public NavigationViewItemData[]? Children { get; init; }
    public bool IsHeader { get; init; }
    public IconData? IconElement { get; init; }
}

public sealed record BreadcrumbBarItemData(string Label, object? Tag = null);

public sealed record SelectorBarItemData(string Text, string? Icon = null);

/// <summary>A WPF navigation pane/content host used by <see cref="NavigationViewElement"/>.</summary>
public class NavigationView : Grid
{
    internal NavigationViewElement? CurrentElement { get; set; }
    public string? SelectedTag { get; internal set; }
    public bool IsPaneOpen { get; internal set; } = true;
    public bool IsPaneVisible { get; internal set; } = true;
    public NavigationViewPaneDisplayMode PaneDisplayMode { get; internal set; }
    public NavigationViewDisplayMode DisplayMode { get; internal set; } = NavigationViewDisplayMode.Expanded;
    public double OpenPaneLength { get; internal set; } = 320;
    public double CompactPaneLength { get; internal set; } = 48;

    internal void HandleItem(NavigationViewItemData item)
    {
        if (item.IsHeader)
            return;

        var old = SelectedTag;
        var isSettings = StringComparer.Ordinal.Equals(item.Tag, NavigationViewElement.SettingsTag);
        SelectedTag = isSettings ? null : item.Tag;
        if (isSettings)
            CurrentElement?.OnSettingsSelected?.Invoke();
        CurrentElement?.OnItemInvoked?.Invoke(item.Tag);
        if (!StringComparer.Ordinal.Equals(old, SelectedTag))
            CurrentElement?.OnSelectedTagChanged?.Invoke(SelectedTag);
    }

    public void TogglePane()
    {
        IsPaneOpen = !IsPaneOpen;
        CurrentElement?.OnPaneOpenChanged?.Invoke(IsPaneOpen);
        LayoutPane(CurrentElement?.PaneChildCount ?? 0);
    }

    public void RequestBack() => CurrentElement?.OnBackRequested?.Invoke();

    internal void LayoutPane(int paneCount)
    {
        var visible = IsPaneVisible;
        var compact = !IsPaneOpen || PaneDisplayMode is NavigationViewPaneDisplayMode.LeftCompact or NavigationViewPaneDisplayMode.LeftMinimal;
        var paneWidth = !visible ? 0 : compact ? CompactPaneLength : OpenPaneLength;

        ColumnDefinitions.Clear();
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(paneWidth, GridUnitType.Pixel) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var i = 0; i < Children.Count; i++)
            Grid.SetColumn(Children[i], i < paneCount ? 0 : 1);
    }
}

/// <summary>Native WPF item used for a NavigationView menu entry.</summary>
public class NavigationViewItem : Button
{
    public NavigationViewItemData? Data { get; internal set; }
}

/// <summary>Native WPF text item used for a NavigationView header entry.</summary>
public class NavigationViewItemHeader : TextBlock
{
    internal NavigationViewItemData? Data { get; set; }
}

internal sealed record NavigationViewItemElement(NavigationViewItemData Data, Action<NavigationViewItemData>? OnClick) : WpfElement
{
    internal override FrameworkElement Create()
    {
        if (Data.IsHeader)
            return new NavigationViewItemHeader();

        var item = new NavigationViewItem();
        item.Click += OnButtonClick;
        return item;

        void OnButtonClick(object sender, RoutedEventArgs _)
        {
            if (sender is NavigationViewItem button)
            {
                var nav = FindParent<NavigationView>(button);
                if (nav is not null)
                    nav.HandleItem(button.Data ?? Data);
                else
                    OnClick?.Invoke(button.Data ?? Data);
            }
        }
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is NavigationViewItemHeader header)
        {
            header.Text = Data.Content;
            header.Data = Data;
            header.Margin = new Thickness(8, 8, 8, 4);
            header.FontWeight = FontWeights.SemiBold;
            return;
        }

        var item = (NavigationViewItem)control;
        item.Data = Data;
        item.Content = BuildContent(Data);
        item.ToolTip = Data.Content;
        item.HorizontalContentAlignment = HorizontalAlignment.Left;
        item.Padding = new Thickness(10, 6, 10, 6);
        item.Margin = new Thickness(2, 1, 2, 1);
    }

    private static object BuildContent(NavigationViewItemData data)
    {
        if (data.Icon is null && data.IconElement is null)
            return data.Content;

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (data.IconElement is SymbolIconData symbol)
            row.Children.Add(new TextBlock { Text = symbol.Symbol, Margin = new Thickness(0, 0, 8, 0) });
        else if (data.Icon is not null)
            row.Children.Add(new TextBlock { Text = data.Icon, Margin = new Thickness(0, 0, 8, 0) });
        row.Children.Add(new TextBlock { Text = data.Content });
        return row;
    }

    private static T? FindParent<T>(DependencyObject value) where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(value); current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is T match)
                return match;
        return null;
    }
}

internal enum NavigationActionKind
{
    Back,
    TogglePane,
}

internal sealed record NavigationActionButtonElement(NavigationActionKind Kind, string Text) : WpfElement
{
    internal override FrameworkElement Create()
    {
        var button = new Button { Content = Text, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(2) };
        button.Click += (_, _) =>
        {
            var nav = FindParent<NavigationView>(button);
            if (nav is null)
                return;
            if (Kind == NavigationActionKind.Back)
                nav.RequestBack();
            else
                nav.TogglePane();
        };
        return button;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is Button button)
            button.IsEnabled = Kind != NavigationActionKind.Back ||
                (FindParent<NavigationView>(button)?.CurrentElement?.IsBackEnabled ?? true);
    }

    private static T? FindParent<T>(DependencyObject value) where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(value); current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is T match)
                return match;
        return null;
    }
}

/// <summary>WPF NavigationView approximation with a real selectable menu pane.</summary>
public sealed record NavigationViewElement(NavigationViewItemData[] MenuItems, Element? Content = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public const string SettingsTag = "__reactor.navigationview.settings__";
    public NavigationViewItemData[] FooterMenuItems { get; init; } = [];
    public string? SelectedTag { get; init; }
    public Action<string?>? OnSelectedTagChanged { get; init; }
    public Action<string?>? OnItemInvoked { get; init; }
    public Action? OnSettingsSelected { get; init; }
    public Action? OnBackRequested { get; init; }
    public bool IsPaneOpen { get; init; } = true;
    public Action<bool>? OnPaneOpenChanged { get; init; }
    public bool IsPaneVisible { get; init; } = true;
    public NavigationViewPaneDisplayMode PaneDisplayMode { get; init; } = NavigationViewPaneDisplayMode.Auto;
    public Action<NavigationViewDisplayMode>? OnDisplayModeChanged { get; init; }
    public NavigationViewDisplayMode DisplayMode { get; init; } = NavigationViewDisplayMode.Expanded;
    public NavigationViewBackButtonVisible IsBackButtonVisible { get; init; } = NavigationViewBackButtonVisible.Auto;
    public bool IsBackEnabled { get; init; }
    public bool IsPaneToggleButtonVisible { get; init; } = true;
    public Element? Header { get; init; }
    public Element? PaneHeader { get; init; }
    public Element? PaneFooter { get; init; }
    public Element? PaneCustomContent { get; init; }
    public Element? ContentOverlay { get; init; }
    public bool AlwaysShowHeader { get; init; } = true;
    public bool IsTitleBarAutoPaddingEnabled { get; init; } = true;
    public NavigationViewSelectionFollowsFocus SelectionFollowsFocus { get; init; }
    public NavigationViewOverflowLabelMode OverflowLabelMode { get; init; } = NavigationViewOverflowLabelMode.MoreLabel;
    public NavigationViewShoulderNavigationEnabled ShoulderNavigationEnabled { get; init; }
    public bool IsSettingsVisible { get; init; } = true;
    public string? PaneTitle { get; init; }
    public double OpenPaneLength { get; init; } = 320;
    public double CompactPaneLength { get; init; } = 48;
    public double CompactModeThresholdWidth { get; init; } = double.NaN;
    public double ExpandedModeThresholdWidth { get; init; } = double.NaN;
    public AutoSuggestBoxElement? AutoSuggestBox { get; init; }
    public Action<string?>? OnItemExpanding { get; init; }
    public Action<string?>? OnItemCollapsed { get; init; }

    internal int PaneChildCount { get; private set; }

    public override IReadOnlyList<Element> Children
    {
        get
        {
            var result = new List<Element>();
            if (IsBackButtonVisible != NavigationViewBackButtonVisible.Collapsed)
                result.Add(new NavigationActionButtonElement(NavigationActionKind.Back, "Back").WithKey("nav-back"));
            if (IsPaneToggleButtonVisible)
                result.Add(new NavigationActionButtonElement(NavigationActionKind.TogglePane, "Menu").WithKey("nav-toggle"));
            if (Header is not null) result.Add(Header.WithKey("nav-header"));
            if (AutoSuggestBox is not null) result.Add(AutoSuggestBox.WithKey("nav-search"));
            if (PaneHeader is not null) result.Add(PaneHeader.WithKey("nav-pane-header"));
            if (PaneCustomContent is not null) result.Add(PaneCustomContent.WithKey("nav-pane-custom"));
            AppendItems(result, MenuItems, "nav-item");
            AppendItems(result, FooterMenuItems, "nav-footer-item");
            if (IsSettingsVisible)
                result.Add(new NavigationViewItemElement(new NavigationViewItemData("Settings", Tag: SettingsTag), null)
                    .WithKey("nav-settings"));
            if (PaneFooter is not null) result.Add(PaneFooter.WithKey("nav-pane-footer"));
            if (Content is not null) result.Add(Content.WithKey("nav-content"));
            if (ContentOverlay is not null) result.Add(ContentOverlay.WithKey("nav-overlay"));
            return result;
        }
    }

    internal override FrameworkElement Create() => new NavigationView();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var nav = (NavigationView)control;
        nav.CurrentElement = this;
        nav.SelectedTag = StringComparer.Ordinal.Equals(SelectedTag, SettingsTag) ? null : SelectedTag;
        nav.IsPaneOpen = IsPaneOpen;
        nav.IsPaneVisible = IsPaneVisible;
        nav.PaneDisplayMode = PaneDisplayMode;
        nav.DisplayMode = DisplayMode;
        nav.OpenPaneLength = double.IsNaN(OpenPaneLength) ? 320 : OpenPaneLength;
        nav.CompactPaneLength = double.IsNaN(CompactPaneLength) ? 48 : CompactPaneLength;
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is not NavigationView nav)
            return;
        PaneChildCount = Math.Max(0, nav.Children.Count - (Content is null ? 0 : 1) - (ContentOverlay is null ? 0 : 1));
        nav.LayoutPane(PaneChildCount);
        if (nav.Children.Cast<UIElement>().FirstOrDefault() is Button backButton &&
            IsBackButtonVisible != NavigationViewBackButtonVisible.Collapsed &&
            StringComparer.Ordinal.Equals(backButton.Content, "Back"))
            backButton.IsEnabled = IsBackEnabled;
        ApplySelectedVisual(nav);
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is NavigationView nav && ReferenceEquals(nav.CurrentElement, this))
            nav.CurrentElement = null;
    }

    private void ApplySelectedVisual(NavigationView nav)
    {
        foreach (var child in nav.Children.OfType<NavigationViewItem>())
        {
            var selected = StringComparer.Ordinal.Equals(child.Data?.Tag, SelectedTag);
            child.FontWeight = selected ? FontWeights.Bold : FontWeights.Normal;
            child.Background = selected ? SystemColors.HighlightBrush : SystemColors.ControlBrush;
            child.Foreground = selected ? SystemColors.HighlightTextBrush : SystemColors.ControlTextBrush;
        }
    }

    private static void AppendItems(List<Element> result, IEnumerable<NavigationViewItemData> items, string prefix)
    {
        var index = 0;
        foreach (var item in items)
        {
            result.Add(new NavigationViewItemElement(item, null).WithKey($"{prefix}-{index++}-{item.Tag ?? item.Content}"));
            if (item.Children is { Length: > 0 })
                AppendItems(result, item.Children, $"{prefix}-{index}");
        }
    }
}

/// <summary>WPF breadcrumb strip backed by real buttons.</summary>
public class BreadcrumbBar : StackPanel
{
    public BreadcrumbBar() => Orientation = Orientation.Horizontal;
}

internal sealed record BreadcrumbBarItemElement(BreadcrumbBarItemData Data, bool IsFirst, Action<BreadcrumbBarItemData>? OnClick) : WpfElement
{
    internal override FrameworkElement Create()
    {
        var button = new Button();
        button.Click += (_, _) =>
        {
            for (var current = VisualTreeHelper.GetParent(button); current is not null; current = VisualTreeHelper.GetParent(current))
                if (current is BreadcrumbBar)
                {
                    OnClick?.Invoke(Data);
                    break;
                }
        };
        return button;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var button = (Button)control;
        button.Content = IsFirst ? Data.Label : $"->  {Data.Label}";
        button.Tag = Data.Tag;
        button.Padding = new Thickness(6, 3, 6, 3);
        button.Margin = new Thickness(1);
    }
}

public sealed record BreadcrumbBarElement(BreadcrumbBarItemData[] Items, Action<BreadcrumbBarItemData>? OnItemClicked = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public override IReadOnlyList<Element> Children => Items.Select((item, index) =>
        (Element)new BreadcrumbBarItemElement(item, index == 0, OnItemClicked).WithKey($"breadcrumb-{index}-{item.Label}")).ToArray();

    internal override FrameworkElement Create() => new BreadcrumbBar();
    internal override void Patch(FrameworkElement control, Element? previous) { }
}

/// <summary>Horizontal selector implemented with a native WPF ListBox.</summary>
public class SelectorBar : ListBox
{
    public SelectorBar()
    {
        ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(StackPanel)));
        ItemsPanel.VisualTree.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
    }
}

internal sealed record SelectorBarItemElement(SelectorBarItemData Data) : WpfElement
{
    internal override FrameworkElement Create() => new ListBoxItem();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var item = (ListBoxItem)control;
        item.Content = Data.Icon is null ? Data.Text : $"{Data.Icon}  {Data.Text}";
        item.Padding = new Thickness(10, 6, 10, 6);
        item.Margin = new Thickness(2, 0, 2, 0);
    }
}

public sealed record SelectorBarElement(SelectorBarItemData[] Items) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public override IReadOnlyList<Element> Children => Items.Select((item, index) =>
        (Element)new SelectorBarItemElement(item).WithKey($"selector-{index}-{item.Text}")).ToArray();

    internal override FrameworkElement Create()
    {
        var bar = new SelectorBar();
        CollectionControlEvents.Attach(bar);
        return bar;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var bar = (SelectorBar)control;
        CollectionSelectorPatching.Update(bar, SelectedIndex, OnSelectedIndexChanged, null, null, previous is null);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is SelectorBar bar)
        {
            CollectionSelectorPatching.ApplySelection(bar, SelectedIndex);
            CollectionControlEvents.State(bar).Initializing = false;
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is SelectorBar bar)
        {
            var state = CollectionControlEvents.State(bar);
            state.SelectedIndexChanged = null;
            state.SelectionChanged = null;
            state.ItemClick = null;
        }
    }
}

public class PipsPager : StackPanel
{
    internal PipsPagerElement? CurrentElement { get; set; }
    public int NumberOfPages { get; internal set; }
    public int SelectedPageIndex { get; internal set; } = -1;
    public PipsPagerWrapMode WrapMode { get; internal set; }

    internal void HandlePage(int index)
    {
        var next = index;
        if (next < 0)
            next = SelectedPageIndex - 1;
        else if (next == NumberOfPages)
            next = SelectedPageIndex + 1;

        if (NumberOfPages == 0)
            return;
        if (WrapMode == PipsPagerWrapMode.Wrap)
            next = (next % NumberOfPages + NumberOfPages) % NumberOfPages;
        else
            next = Math.Clamp(next, 0, NumberOfPages - 1);

        SelectedPageIndex = next;
        CurrentElement?.OnSelectedPageIndexChanged?.Invoke(next);
        CurrentElement?.UpdateVisual(this);
    }
}

internal sealed record PipsPagerButtonElement(int Index, bool Previous, bool Next, string Text) : WpfElement
{
    internal override FrameworkElement Create()
    {
        var button = new Button();
        button.Click += (_, _) =>
        {
            var pager = FindParent<PipsPager>(button);
            if (pager is not null)
                pager.HandlePage(Previous ? -1 : Next ? pager.NumberOfPages : Index);
        };
        return button;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var button = (Button)control;
        button.Content = Text;
        button.Padding = new Thickness(8, 3, 8, 3);
        button.Margin = new Thickness(2);
        button.Tag = Index;
    }

    private static T? FindParent<T>(DependencyObject value) where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(value); current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is T match)
                return match;
        return null;
    }
}

public sealed record PipsPagerElement(int NumberOfPages) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedPageIndex { get; init; }
    public Action<int>? OnSelectedPageIndexChanged { get; init; }
    public PipsPagerWrapMode WrapMode { get; init; }
    public int MaxVisiblePips { get; init; } = 5;
    public PipsPagerButtonVisibility PreviousButtonVisibility { get; init; }
    public PipsPagerButtonVisibility NextButtonVisibility { get; init; }

    public override IReadOnlyList<Element> Children
    {
        get
        {
            var result = new List<Element>();
            if (PreviousButtonVisibility != PipsPagerButtonVisibility.Collapsed)
                result.Add(new PipsPagerButtonElement(-1, true, false, "Prev").WithKey("pips-prev"));
            var visible = Math.Clamp(MaxVisiblePips, 1, Math.Max(NumberOfPages, 1));
            for (var index = 0; index < NumberOfPages; index++)
            {
                // Keep all pages in the logical tree. WPF can still select a page
                // programmatically; the max value controls the number of prominent pips.
                result.Add(new PipsPagerButtonElement(index, false, false, (index + 1).ToString()).WithKey($"pip-{index}"));
                if (index + 1 >= visible && NumberOfPages > visible)
                    break;
            }
            if (NextButtonVisibility != PipsPagerButtonVisibility.Collapsed)
                result.Add(new PipsPagerButtonElement(NumberOfPages, false, true, "Next").WithKey("pips-next"));
            return result;
        }
    }

    internal override FrameworkElement Create() => new PipsPager();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var pager = (PipsPager)control;
        pager.CurrentElement = this;
        pager.NumberOfPages = Math.Max(0, NumberOfPages);
        pager.WrapMode = WrapMode;
        if (SelectedPageIndex.HasValue)
            pager.SelectedPageIndex = Math.Clamp(SelectedPageIndex.GetValueOrDefault(-1), -1, Math.Max(-1, NumberOfPages - 1));
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is PipsPager pager)
        {
            if (SelectedPageIndex.HasValue)
                pager.SelectedPageIndex = Math.Clamp(SelectedPageIndex.GetValueOrDefault(-1), -1, Math.Max(-1, NumberOfPages - 1));
            UpdateVisual(pager);
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is PipsPager pager && ReferenceEquals(pager.CurrentElement, this))
            pager.CurrentElement = null;
    }

    internal void UpdateVisual(PipsPager pager)
    {
        foreach (var button in pager.Children.OfType<Button>())
        {
            if (button.Tag is int index && index >= 0)
            {
                var selected = index == pager.SelectedPageIndex;
                button.FontWeight = selected ? FontWeights.Bold : FontWeights.Normal;
                button.Background = selected ? SystemColors.HighlightBrush : SystemColors.ControlBrush;
                button.Foreground = selected ? SystemColors.HighlightTextBrush : SystemColors.ControlTextBrush;
            }
        }
    }
}

/// <summary>WPF split pane/content host matching WinUI SplitView state semantics.</summary>
public class SplitView : Grid
{
    internal SplitViewElement? CurrentElement { get; set; }
    public bool IsPaneOpen { get; internal set; } = true;
    public double OpenPaneLength { get; internal set; } = 320;
    public double CompactPaneLength { get; internal set; } = 48;
    public SplitViewDisplayMode DisplayMode { get; internal set; } = SplitViewDisplayMode.Overlay;
    public LightDismissOverlayMode LightDismissOverlayMode { get; internal set; } = LightDismissOverlayMode.Auto;

    public void TogglePane()
    {
        IsPaneOpen = !IsPaneOpen;
        CurrentElement?.OnPaneOpenChanged?.Invoke(IsPaneOpen);
        LayoutChildren();
    }

    internal void LayoutChildren()
    {
        ColumnDefinitions.Clear();
        var compact = !IsPaneOpen && DisplayMode is SplitViewDisplayMode.CompactInline or SplitViewDisplayMode.CompactOverlay;
        var width = IsPaneOpen ? OpenPaneLength : compact ? CompactPaneLength : 0;
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Pixel) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (Children.Count > 0) Grid.SetColumn(Children[0], 0);
        if (Children.Count > 1) Grid.SetColumn(Children[1], 1);
    }
}

public sealed record SplitViewElement(Element? Pane = null, Element? Content = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool IsPaneOpen { get; init; } = true;
    public double OpenPaneLength { get; init; } = 320;
    public double CompactPaneLength { get; init; } = 48;
    public SplitViewDisplayMode DisplayMode { get; init; } = SplitViewDisplayMode.Overlay;
    public LightDismissOverlayMode LightDismissOverlayMode { get; init; } = LightDismissOverlayMode.Auto;
    public Action<bool>? OnPaneOpenChanged { get; init; }
    public Brush? PaneBackground { get; init; }
    public ThemeRef? PaneBackgroundTheme { get; init; }
    public override IReadOnlyList<Element> Children =>
        [.. (Pane is null ? Array.Empty<Element>() : [Pane.WithKey("split-pane")]),
           .. (Content is null ? Array.Empty<Element>() : [Content.WithKey("split-content")])];

    internal override FrameworkElement Create() => new SplitView();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var split = (SplitView)control;
        split.CurrentElement = this;
        split.IsPaneOpen = IsPaneOpen;
        split.OpenPaneLength = OpenPaneLength;
        split.CompactPaneLength = CompactPaneLength;
        split.DisplayMode = DisplayMode;
        split.LightDismissOverlayMode = LightDismissOverlayMode;
        if (previous is SplitViewElement old && (old.PaneBackground is not null || old.PaneBackgroundTheme is not null) &&
            PaneBackground is null && PaneBackgroundTheme is null && split.Children.Count > 0 && split.Children[0] is FrameworkElement oldPane)
            ApplyBackground(oldPane, null);
    }
    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is not SplitView split) return;
        split.LayoutChildren();
        if (split.Children.Count > 0 && split.Children[0] is FrameworkElement paneElement)
            ApplyBackground(paneElement, PaneBackground ?? PaneBackgroundTheme?.Resolve(split));
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is SplitView split && ReferenceEquals(split.CurrentElement, this))
            split.CurrentElement = null;
    }

    private static void ApplyBackground(FrameworkElement element, Brush? brush)
    {
        switch (element)
        {
            case Panel panel: panel.Background = brush; break;
            case Control control: control.Background = brush; break;
            case Border border: border.Background = brush; break;
        }
    }
}

/// <summary>A WPF Frame that performs a one-time page navigation on mount.</summary>
public sealed record FrameElement(Type? SourcePageType = null, object? NavigationParameter = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public FrameElement() : this(null, null) { }

    public Action<Type>? OnNavigated { get; init; }
    public Action<Type>? OnNavigating { get; init; }
    public Action<Type, Exception>? OnNavigationFailed { get; init; }

    internal override FrameworkElement Create()
    {
        var frame = new ReactorFrame();
        frame.NavigationUIVisibility = NavigationUIVisibility.Hidden;
        return frame;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var frame = (ReactorFrame)control;
        frame.Current = this;
        if (SourcePageType is null || previous is FrameElement old && old.SourcePageType == SourcePageType && Equals(old.NavigationParameter, NavigationParameter))
            return;
        try
        {
            if (Activator.CreateInstance(SourcePageType) is not Page page)
                throw new InvalidOperationException($"{SourcePageType} must derive from System.Windows.Controls.Page.");
            frame.NavigatePage(page, NavigationParameter);
        }
        catch (Exception ex)
        {
            OnNavigationFailed?.Invoke(SourcePageType, ex);
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is ReactorFrame frame)
        {
            frame.Current = null;
            frame.StopLoading();
        }
    }

    private sealed class ReactorFrame : System.Windows.Controls.Frame
    {
        internal FrameElement? Current { get; set; }
        internal ReactorFrame()
        {
            Navigating += (_, args) =>
            {
                var type = args.Content?.GetType() ?? Current?.SourcePageType;
                if (type is not null) Current?.OnNavigating?.Invoke(type);
            };
            Navigated += (_, args) =>
            {
                var type = args.Content?.GetType() ?? Current?.SourcePageType;
                if (type is not null) Current?.OnNavigated?.Invoke(type);
            };
            NavigationFailed += (_, args) =>
            {
                var type = Current?.SourcePageType;
                if (type is not null)
                    Current?.OnNavigationFailed?.Invoke(type, args.Exception);
                args.Handled = true;
            };
        }
        internal void NavigatePage(Page page, object? parameter) => Navigate(page, parameter);
    }
}

/// <summary>Declarative title bar composed from WPF controls and header slots.</summary>
public class TitleBar : Grid
{
    internal TitleBarElement? CurrentElement { get; set; }
    public string Title { get; internal set; } = string.Empty;
    public string? Subtitle { get; internal set; }
    public bool IsBackButtonVisible { get; internal set; }
    public bool IsBackButtonEnabled { get; internal set; }
    public bool IsPaneToggleButtonVisible { get; internal set; }
    public WindowTitleBarHeight? HeightOption { get; internal set; }
    public WindowTitleBarTheme? PreferredTheme { get; internal set; }

    internal void LayoutSlots(int count)
    {
        ColumnDefinitions.Clear();
        for (var i = 0; i < Math.Max(1, count); i++)
            ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 || i == count - 1 ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < Children.Count; i++) Grid.SetColumn(Children[i], i);
    }
}

internal sealed record TitleBarActionButtonElement(bool IsBack, string Text) : WpfElement
{
    internal override FrameworkElement Create()
    {
        var button = new Button { Content = Text, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(2) };
        button.Click += (_, _) =>
        {
            for (var current = VisualTreeHelper.GetParent(button); current is not null; current = VisualTreeHelper.GetParent(current))
                if (current is TitleBar bar)
                {
                    if (IsBack) bar.CurrentElement?.OnBackRequested?.Invoke();
                    else bar.CurrentElement?.OnPaneToggleRequested?.Invoke();
                    break;
                }
        };
        return button;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is not Button button)
            return;
        button.Content = Text;
        if (IsBack && FindParent<TitleBar>(button)?.CurrentElement is { } element)
            button.IsEnabled = element.IsBackButtonEnabled;
    }

    private static T? FindParent<T>(DependencyObject value) where T : DependencyObject
    {
        for (var current = VisualTreeHelper.GetParent(value); current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is T match)
                return match;
        return null;
    }
}

public sealed record TitleBarElement(string Title) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? Subtitle { get; init; }
    public bool IsBackButtonVisible { get; init; }
    public bool IsBackButtonEnabled { get; init; }
    public Action? OnBackRequested { get; init; }
    public bool IsPaneToggleButtonVisible { get; init; }
    public Action? OnPaneToggleRequested { get; init; }
    public bool AutoRefreshDragRegions { get; init; }
    public WindowTitleBarHeight? HeightOption { get; init; }
    public WindowTitleBarTheme? PreferredTheme { get; init; }
    public Element? Content { get; init; }
    public Element? LeftHeader { get; init; }
    public Element? RightHeader { get; init; }
    public IconData? Icon { get; init; }
    public bool SuppressIcon { get; init; }

    public override IReadOnlyList<Element> Children
    {
        get
        {
            var result = new List<Element>();
            if (LeftHeader is not null) result.Add(LeftHeader.WithKey("title-left"));
            if (IsBackButtonVisible) result.Add(new TitleBarActionButtonElement(true, "Back").WithKey("title-back"));
            if (IsPaneToggleButtonVisible) result.Add(new TitleBarActionButtonElement(false, "Menu").WithKey("title-toggle"));
            if (!SuppressIcon && Icon is not null) result.Add(Factories.Icon(Icon).WithKey("title-icon"));
            result.Add(Factories.TextBlock(Title).WithKey("title-text"));
            if (Subtitle is not null) result.Add(Factories.TextBlock(Subtitle).WithKey("title-subtitle"));
            if (Content is not null) result.Add(Content.WithKey("title-content"));
            if (RightHeader is not null) result.Add(RightHeader.WithKey("title-right"));
            return result;
        }
    }

    internal override FrameworkElement Create() => new TitleBar();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var bar = (TitleBar)control;
        bar.CurrentElement = this;
        bar.Title = Title;
        bar.Subtitle = Subtitle;
        bar.IsBackButtonVisible = IsBackButtonVisible;
        bar.IsBackButtonEnabled = IsBackButtonEnabled;
        bar.IsPaneToggleButtonVisible = IsPaneToggleButtonVisible;
        bar.HeightOption = HeightOption;
        bar.PreferredTheme = PreferredTheme;
        if (Modifiers.Height is null)
        {
            bar.Height = HeightOption switch
            {
                WindowTitleBarHeight.Tall => 48,
                WindowTitleBarHeight.Collapsed => 0,
                _ => double.NaN,
            };
        }
    }
    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is TitleBar bar)
        {
            bar.LayoutSlots(bar.Children.Count);
            var back = bar.Children.Cast<UIElement>().OfType<Button>().FirstOrDefault(button => Equals(button.Content, "Back"));
            if (back is not null)
                back.IsEnabled = IsBackButtonEnabled;
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is TitleBar bar && ReferenceEquals(bar.CurrentElement, this))
            bar.CurrentElement = null;
    }
}

public static partial class Factories
{
    public static NavigationViewItemData NavItem(string content, string? icon = null, string? tag = null) => new(content, icon, tag);
    public static NavigationViewItemData NavItemHeader(string content) => new(content) { IsHeader = true };
    public static NavigationViewElement NavigationView(NavigationViewItemData[] menuItems, Element? content = null) => new(menuItems, content);
    public static NavigationViewElement NavigationView(params NavigationViewItemData[] menuItems) => new(menuItems);

    public static BreadcrumbBarItemData Breadcrumb(string label, object? tag = null) => new(label, tag);
    public static BreadcrumbBarElement BreadcrumbBar(BreadcrumbBarItemData[] items, Action<BreadcrumbBarItemData>? onItemClicked = null) => new(items, onItemClicked);
    public static BreadcrumbBarElement BreadcrumbBar(params BreadcrumbBarItemData[] items) => new(items);
    public static BreadcrumbBarElement BreadcrumbBar(Action<BreadcrumbBarItemData>? onItemClicked, params BreadcrumbBarItemData[] items) => new(items, onItemClicked);

    public static SelectorBarItemData SelectorBarItem(string text, string? icon = null) => new(text, icon);
    public static SelectorBarElement SelectorBar(SelectorBarItemData[] items, Optional<int> selectedIndex = default, Action<int>? onSelectedIndexChanged = null) =>
        new(items) { SelectedIndex = selectedIndex, OnSelectedIndexChanged = onSelectedIndexChanged };
    public static SelectorBarElement SelectorBar(params SelectorBarItemData[] items) => new(items);

    public static PipsPagerElement PipsPager(int numberOfPages, Optional<int> selectedPageIndex = default, Action<int>? onSelectedPageIndexChanged = null) =>
        new(numberOfPages) { SelectedPageIndex = selectedPageIndex, OnSelectedPageIndexChanged = onSelectedPageIndexChanged };

    public static SplitViewElement SplitView(Element? pane = null, Element? content = null) => new(pane, content);
    public static FrameElement Frame(Type? sourcePageType = null, object? navigationParameter = null) => new(sourcePageType, navigationParameter);
    public static TitleBarElement TitleBar(string title) => new(title);
}

public static partial class ElementExtensions
{
    public static NavigationViewElement PaneDisplayMode(this NavigationViewElement element, NavigationViewPaneDisplayMode mode) => element with { PaneDisplayMode = mode };
    public static NavigationViewElement PaneTitle(this NavigationViewElement element, string title) => element with { PaneTitle = title };
    public static NavigationViewElement BackButtonVisible(this NavigationViewElement element, NavigationViewBackButtonVisible visible) => element with { IsBackButtonVisible = visible };
    public static NavigationViewElement BackButtonVisible(this NavigationViewElement element, bool visible) => element with { IsBackButtonVisible = visible ? NavigationViewBackButtonVisible.Visible : NavigationViewBackButtonVisible.Collapsed };
    public static NavigationViewElement PaneToggleButtonVisible(this NavigationViewElement element, bool visible) => element with { IsPaneToggleButtonVisible = visible };
    public static NavigationViewElement PaneVisible(this NavigationViewElement element, bool visible = true) => element with { IsPaneVisible = visible };
    public static NavigationViewElement AlwaysShowHeader(this NavigationViewElement element, bool alwaysShow = true) => element with { AlwaysShowHeader = alwaysShow };
    public static NavigationViewElement TitleBarAutoPadding(this NavigationViewElement element, bool enabled = true) => element with { IsTitleBarAutoPaddingEnabled = enabled };
    public static NavigationViewElement SelectionFollowsFocus(this NavigationViewElement element, bool follows = true) => element with { SelectionFollowsFocus = follows ? NavigationViewSelectionFollowsFocus.Enabled : NavigationViewSelectionFollowsFocus.Disabled };
    public static NavigationViewElement OverflowLabelMode(this NavigationViewElement element, NavigationViewOverflowLabelMode mode) => element with { OverflowLabelMode = mode };
    public static NavigationViewElement ShoulderNavigation(this NavigationViewElement element, NavigationViewShoulderNavigationEnabled mode) => element with { ShoulderNavigationEnabled = mode };
    public static NavigationViewElement PaneHeader(this NavigationViewElement element, Element header) => element with { PaneHeader = header };
    public static NavigationViewElement PaneFooter(this NavigationViewElement element, Element footer) => element with { PaneFooter = footer };
    public static NavigationViewElement PaneCustomContent(this NavigationViewElement element, Element content) => element with { PaneCustomContent = content };
    public static NavigationViewElement AutoSuggestBox(this NavigationViewElement element, AutoSuggestBoxElement box) => element with { AutoSuggestBox = box };
    public static NavigationViewElement ContentOverlay(this NavigationViewElement element, Element overlay) => element with { ContentOverlay = overlay };
    public static NavigationViewElement OpenPaneLength(this NavigationViewElement element, double length) => element with { OpenPaneLength = length };
    public static NavigationViewElement CompactPaneLength(this NavigationViewElement element, double length) => element with { CompactPaneLength = length };
    public static NavigationViewElement CompactModeThresholdWidth(this NavigationViewElement element, double width) => element with { CompactModeThresholdWidth = width };
    public static NavigationViewElement ExpandedModeThresholdWidth(this NavigationViewElement element, double width) => element with { ExpandedModeThresholdWidth = width };
    public static NavigationViewElement FooterMenuItems(this NavigationViewElement element, params NavigationViewItemData[] items) => element with { FooterMenuItems = items };
    public static NavigationViewElement SelectedTagChanged(this NavigationViewElement element, Action<string?>? handler) => element with { OnSelectedTagChanged = handler };
    public static NavigationViewElement ItemInvoked(this NavigationViewElement element, Action<string?>? handler) => element with { OnItemInvoked = handler };
    public static NavigationViewElement SettingsSelected(this NavigationViewElement element, Action? handler) => element with { OnSettingsSelected = handler };
    public static NavigationViewElement BackRequested(this NavigationViewElement element, Action? handler) => element with { OnBackRequested = handler };
    public static NavigationViewElement PaneOpenChanged(this NavigationViewElement element, Action<bool>? handler) => element with { OnPaneOpenChanged = handler };
    public static NavigationViewElement DisplayModeChanged(this NavigationViewElement element, Action<NavigationViewDisplayMode>? handler) => element with { OnDisplayModeChanged = handler };
    public static NavigationViewElement ItemExpanding(this NavigationViewElement element, Action<string?>? handler) => element with { OnItemExpanding = handler };
    public static NavigationViewElement ItemCollapsed(this NavigationViewElement element, Action<string?>? handler) => element with { OnItemCollapsed = handler };

    public static NavigationViewElement IsPaneOpen(this NavigationViewElement element, bool isPaneOpen) =>
        element with { IsPaneOpen = isPaneOpen };
    public static NavigationViewElement IsPaneOpen(this NavigationViewElement element, bool isPaneOpen, Action<bool> onPaneOpenChanged) =>
        element with { IsPaneOpen = isPaneOpen, OnPaneOpenChanged = onPaneOpenChanged };

    public static BreadcrumbBarElement ItemClicked(this BreadcrumbBarElement element, Action<BreadcrumbBarItemData>? handler) => element with { OnItemClicked = handler };
    public static SelectorBarElement SelectedIndex(this SelectorBarElement element, Optional<int> index) => element with { SelectedIndex = index };
    public static SelectorBarElement SelectedIndexChanged(this SelectorBarElement element, Action<int>? handler) => element with { OnSelectedIndexChanged = handler };
    public static PipsPagerElement SelectedPageIndex(this PipsPagerElement element, Optional<int> index) => element with { SelectedPageIndex = index };
    public static PipsPagerElement SelectedPageIndexChanged(this PipsPagerElement element, Action<int>? handler) => element with { OnSelectedPageIndexChanged = handler };
    public static PipsPagerElement WrapMode(this PipsPagerElement element, PipsPagerWrapMode mode) => element with { WrapMode = mode };
    public static PipsPagerElement MaxVisiblePips(this PipsPagerElement element, int max) => element with { MaxVisiblePips = max };
    public static PipsPagerElement PreviousButtonVisibility(this PipsPagerElement element, PipsPagerButtonVisibility visibility) => element with { PreviousButtonVisibility = visibility };
    public static PipsPagerElement NextButtonVisibility(this PipsPagerElement element, PipsPagerButtonVisibility visibility) => element with { NextButtonVisibility = visibility };

    public static SplitViewElement IsPaneOpen(this SplitViewElement element, bool isPaneOpen) => element with { IsPaneOpen = isPaneOpen };
    public static SplitViewElement IsPaneOpen(this SplitViewElement element, bool isPaneOpen, Action<bool> onPaneOpenChanged) =>
        element with { IsPaneOpen = isPaneOpen, OnPaneOpenChanged = onPaneOpenChanged };
    public static SplitViewElement PaneOpenChanged(this SplitViewElement element, Action<bool>? handler) => element with { OnPaneOpenChanged = handler };
    public static SplitViewElement DisplayMode(this SplitViewElement element, SplitViewDisplayMode mode) => element with { DisplayMode = mode };
    public static SplitViewElement LightDismissOverlayMode(this SplitViewElement element, LightDismissOverlayMode mode) => element with { LightDismissOverlayMode = mode };
    public static SplitViewElement PaneBackground(this SplitViewElement element, Brush brush) => element with { PaneBackground = brush };
    public static SplitViewElement PaneBackground(this SplitViewElement element, ThemeRef theme) =>
        element with { PaneBackground = null, PaneBackgroundTheme = theme };

    public static TitleBarElement Subtitle(this TitleBarElement element, string subtitle) => element with { Subtitle = subtitle };
    public static TitleBarElement BackButtonVisible(this TitleBarElement element, bool visible) => element with { IsBackButtonVisible = visible };
    public static TitleBarElement BackButtonEnabled(this TitleBarElement element, bool enabled) => element with { IsBackButtonEnabled = enabled };
    public static TitleBarElement PaneToggleButtonVisible(this TitleBarElement element, bool visible) => element with { IsPaneToggleButtonVisible = visible };
    public static TitleBarElement Content(this TitleBarElement element, Element content) => element with { Content = content };
    public static TitleBarElement Icon(this TitleBarElement element, IconData icon) => element with { Icon = icon, SuppressIcon = false };
    public static TitleBarElement Icon(this TitleBarElement element, string imageUri) => element with { Icon = new ImageIconData(new Uri(imageUri, UriKind.RelativeOrAbsolute)), SuppressIcon = false };
    public static TitleBarElement NoIcon(this TitleBarElement element) => element with { Icon = null, SuppressIcon = true };
    public static TitleBarElement AutoRefreshDragRegions(this TitleBarElement element, bool value = true) => element with { AutoRefreshDragRegions = value };
    public static TitleBarElement BackRequested(this TitleBarElement element, Action? handler) => element with { OnBackRequested = handler };
    public static TitleBarElement PaneToggleRequested(this TitleBarElement element, Action? handler) => element with { OnPaneToggleRequested = handler };
    public static TitleBarElement HeightOption(this TitleBarElement element, WindowTitleBarHeight height) => element with { HeightOption = height };
    public static TitleBarElement Tall(this TitleBarElement element, bool tall = true) => element with { HeightOption = tall ? WindowTitleBarHeight.Tall : WindowTitleBarHeight.Standard };
    public static TitleBarElement PreferredTheme(this TitleBarElement element, WindowTitleBarTheme theme) => element with { PreferredTheme = theme };
    public static FrameElement Navigated(this FrameElement element, Action<Type>? handler) => element with { OnNavigated = handler };
    public static FrameElement Navigating(this FrameElement element, Action<Type>? handler) => element with { OnNavigating = handler };
    public static FrameElement NavigationFailed(this FrameElement element, Action<Type, Exception>? handler) => element with { OnNavigationFailed = handler };

    public static NavigationViewElement Set(this NavigationViewElement element, Action<NavigationView> configure) => element.ConfigureNative(c => configure((NavigationView)c));
    public static BreadcrumbBarElement Set(this BreadcrumbBarElement element, Action<BreadcrumbBar> configure) => element.ConfigureNative(c => configure((BreadcrumbBar)c));
    public static SelectorBarElement Set(this SelectorBarElement element, Action<SelectorBar> configure) => element.ConfigureNative(c => configure((SelectorBar)c));
    public static PipsPagerElement Set(this PipsPagerElement element, Action<PipsPager> configure) => element.ConfigureNative(c => configure((PipsPager)c));
    public static SplitViewElement Set(this SplitViewElement element, Action<SplitView> configure) => element.ConfigureNative(c => configure((SplitView)c));
    public static FrameElement Set(this FrameElement element, Action<System.Windows.Controls.Frame> configure) => element.ConfigureNative(c => configure((System.Windows.Controls.Frame)c));
    public static TitleBarElement Set(this TitleBarElement element, Action<TitleBar> configure) => element.ConfigureNative(c => configure((TitleBar)c));
}
