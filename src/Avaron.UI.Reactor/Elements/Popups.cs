using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor;

public enum FlyoutPlacementMode { Auto, Top, Bottom, Left, Right, Full, TopEdgeAlignedLeft, TopEdgeAlignedRight,
    BottomEdgeAlignedLeft, BottomEdgeAlignedRight, LeftEdgeAlignedTop, LeftEdgeAlignedBottom, RightEdgeAlignedTop, RightEdgeAlignedBottom }
public enum FlyoutShowMode { Auto, Standard, Transient, TransientWithDismissOnPointerMoveAway }

public sealed record PopupElement(Element Child) : WpfElement, IChildPresenter
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool IsOpen { get; init; }
    public bool IsLightDismissEnabled { get; init; }
    public double HorizontalOffset { get; init; }
    public double VerticalOffset { get; init; }
    public Action? OnOpened { get; init; }
    public Action? OnClosed { get; init; }
    public override IReadOnlyList<Element> Children => [Child];
    internal override FrameworkElement Create() => new Popup();
    private void Opened(object? sender, EventArgs args) => OnOpened?.Invoke();
    private void Closed(object? sender, EventArgs args) => OnClosed?.Invoke();
    private void Detach(Popup popup)
    {
        popup.Opened -= Opened;
        popup.Closed -= Closed;
    }
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var popup = (Popup)control;
        (previous as PopupElement)?.Detach(popup);
        popup.Opened += Opened;
        popup.Closed += Closed;
        popup.StaysOpen = !IsLightDismissEnabled;
        popup.HorizontalOffset = HorizontalOffset;
        popup.VerticalOffset = VerticalOffset;
    }
    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children)
    {
        var popup = (Popup)control;
        if (popup.Child != children[0]) popup.Child = children[0];
        popup.IsOpen = IsOpen;
    }
    internal override void Release(FrameworkElement control)
    {
        var popup = (Popup)control;
        Detach(popup);
        popup.IsOpen = false;
        popup.Child = null;
    }
}

public sealed record ContentFlyoutElement(Element Content) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public ContentFlyoutElement(Element content, FlyoutPlacementMode placement) : this(content) => Placement = placement;

    public FlyoutPlacementMode Placement { get; init; } = FlyoutPlacementMode.Auto;
    public void Deconstruct(out Element content, out FlyoutPlacementMode placement) =>
        (content, placement) = (Content, Placement);
    public override IReadOnlyList<Element> Children => [Content];
    internal override FrameworkElement Create() => new Border { Padding = new Thickness(12) };
    internal override void Patch(FrameworkElement control, Element? previous) => ((Border)control).Background = SystemColors.WindowBrush;
}

public sealed record FlyoutElement(Element Target, Element FlyoutContent) : WpfElement, IChildPresenter
{
    public new bool Equals(Element? other) => Equals((object?)other);

    internal Action<Popup>? ConfigureSurface { get; init; }
    public FlyoutPlacementMode Placement { get; init; } = FlyoutPlacementMode.Auto;
    public FlyoutShowMode ShowMode { get; init; }
    public bool AreOpenCloseAnimationsEnabled { get; init; } = true;
    public bool IsOpen { get; init; }
    public Action? OnOpened { get; init; }
    public Action? OnClosed { get; init; }
    public Element? OverlayInputPassThroughElement { get; init; }
    // Kept for source compatibility with the original WPF adapter. New code
    // should use OverlayInputPassThroughElement, matching the shared API.
    public Element? OverlayInputPassThrough { get; init; }
    internal bool RightClick { get; init; }
    public override IReadOnlyList<Element> Children => [Target, FlyoutContent];

    internal sealed class Anchor : Border
    {
        public FlyoutElement? Current;
        public readonly Popup Surface = new() { StaysOpen = false, AllowsTransparency = true };
        public ContextMenu? Menu;
        public Anchor()
        {
            Surface.Opened += (_, _) => Current?.OnOpened?.Invoke();
            Surface.Closed += (_, _) => Current?.OnClosed?.Invoke();
            AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, _) =>
            {
                if (Current is { RightClick: false }) Show();
            }), true);
            MouseLeftButtonUp += (_, _) =>
            {
                if (Child is not ButtonBase && Current is { RightClick: false }) Show();
            };
            MouseRightButtonUp += (_, e) =>
            {
                if (Current?.RightClick == true) { Show(); e.Handled = true; }
            };
            Unloaded += (_, _) => Close();
        }
        private void MenuOpened(object? sender, RoutedEventArgs args) => Current?.OnOpened?.Invoke();
        private void MenuClosed(object? sender, RoutedEventArgs args) => Current?.OnClosed?.Invoke();
        internal void AttachMenu(ContextMenu menu)
        {
            menu.Opened += MenuOpened;
            menu.Closed += MenuClosed;
        }
        internal void DetachMenu(ContextMenu menu)
        {
            menu.Opened -= MenuOpened;
            menu.Closed -= MenuClosed;
        }
        public void Show()
        {
            if (Menu is { } menu) menu.IsOpen = true;
            else Surface.IsOpen = true;
            if (Current?.ShowMode == FlyoutShowMode.Standard) Surface.Child?.Focus();
        }
        public void Close()
        {
            Surface.IsOpen = false;
            if (Menu is { } menu) menu.IsOpen = false;
        }
    }
    internal override FrameworkElement Create() => new Anchor();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var anchor = (Anchor)control;
        if (previous is FlyoutElement { IsOpen: true } && !IsOpen) anchor.Close();
        anchor.Current = this;
    }
    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children)
    {
        var anchor = (Anchor)control;
        anchor.Child = children[0];
        var placement = FlyoutContent switch
        {
            ContentFlyoutElement content => content.Placement,
            MenuFlyoutContentElement menuContent => menuContent.Placement,
            _ => Placement,
        };
        var mode = placement switch
        {
            FlyoutPlacementMode.Top or FlyoutPlacementMode.TopEdgeAlignedLeft or FlyoutPlacementMode.TopEdgeAlignedRight => PlacementMode.Top,
            FlyoutPlacementMode.Left or FlyoutPlacementMode.LeftEdgeAlignedBottom or FlyoutPlacementMode.LeftEdgeAlignedTop => PlacementMode.Left,
            FlyoutPlacementMode.Right or FlyoutPlacementMode.RightEdgeAlignedBottom or FlyoutPlacementMode.RightEdgeAlignedTop => PlacementMode.Right,
            _ => PlacementMode.Bottom
        };
        var priorMenu = anchor.Menu;
        if (priorMenu is not null && !ReferenceEquals(priorMenu, children[1]))
        {
            anchor.DetachMenu(priorMenu);
            anchor.Close();
        }
        anchor.Menu = children[1] as ContextMenu;
        if (anchor.Menu is { } menu)
        {
            if (!ReferenceEquals(menu, priorMenu))
                anchor.AttachMenu(menu);
            anchor.Surface.Child = null;
            menu.PlacementTarget = children[0];
            menu.Placement = mode;
        }
        else
        {
            anchor.Surface.PlacementTarget = children[0];
            anchor.Surface.Placement = mode;
            anchor.Surface.PopupAnimation = AreOpenCloseAnimationsEnabled ? PopupAnimation.Fade : PopupAnimation.None;
            anchor.Surface.IsHitTestVisible = OverlayInputPassThroughElement is null && OverlayInputPassThrough is null;
            anchor.Surface.Child = children[1];
            ConfigureSurface?.Invoke(anchor.Surface);
        }
        if (IsOpen) anchor.Show();
    }
    internal override void Release(FrameworkElement control)
    {
        var anchor = (Anchor)control;
        anchor.Current = null;
        anchor.Close();
        anchor.Surface.Child = null;
        if (anchor.Menu is { } menu)
        {
            anchor.DetachMenu(menu);
            menu.PlacementTarget = null;
        }
        anchor.Menu = null;
    }
}

public record DropDownButtonElement(string Label, Element? Flyout = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Element? ContentElement { get; init; }
    public override IReadOnlyList<Element> Children
    {
        get
        {
            var button = Button(HStack(6, ContentElement ?? TextBlock(Label), TextBlock("▾")));
            return [Flyout is null ? button : Factories.Flyout(button, Flyout)];
        }
    }
    internal override FrameworkElement Create() => new Border();
    internal override void Patch(FrameworkElement control, Element? previous) => control.SnapsToDevicePixels = true;
}

public sealed record SplitButtonElement(string Label, Action? OnClick = null, Element? Flyout = null)
    : DropDownButtonElement(Label, Flyout)
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new string Label { get => base.Label; init => base.Label = value; }
    public new Element? Flyout { get => base.Flyout; init => base.Flyout = value; }
    public new Element? ContentElement { get => base.ContentElement; init => base.ContentElement = value; }
    public Command? Command { get; init; }
    public override IReadOnlyList<Element> Children =>
        [HStack(0, Command is not null ? Button(Command) : Button(ContentElement ?? TextBlock(Label), OnClick),
            Flyout is null ? null : Factories.Flyout(Button("▾"), Flyout))];
}

public sealed record ToggleSplitButtonElement(string Label, Optional<bool> IsChecked = default,
    Action<bool>? OnIsCheckedChanged = null, Element? Flyout = null) : DropDownButtonElement(Label, Flyout)
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new string Label { get => base.Label; init => base.Label = value; }
    public new Element? Flyout { get => base.Flyout; init => base.Flyout = value; }
    public new Element? ContentElement { get => base.ContentElement; init => base.ContentElement = value; }
    public Command? Command { get; init; }
    public override IReadOnlyList<Element> Children =>
        [HStack(0, Command is { } command
                ? ToggleButton(command, IsChecked.GetValueOrDefault())
                : ToggleButton(ContentElement ?? TextBlock(Label), IsChecked.GetValueOrDefault(), OnIsCheckedChanged),
            Flyout is null ? null : Factories.Flyout(Button("▾"), Flyout))];
}

public sealed record CommandBarFlyoutElement(Element Target, AppBarItemBase[]? PrimaryCommands = null,
    AppBarItemBase[]? SecondaryCommands = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public FlyoutPlacementMode Placement { get; init; } = FlyoutPlacementMode.Auto;
    public bool IsOpen { get; init; }
    public override IReadOnlyList<Element> Children =>
        [Flyout(Target, CommandBar(PrimaryCommands, SecondaryCommands)) with
        {
            Placement = Placement,
            IsOpen = IsOpen,
        }];
    internal override FrameworkElement Create() => new Border();
    internal override void Patch(FrameworkElement control, Element? previous) => control.SnapsToDevicePixels = true;
}

public static partial class Factories
{
    public static PopupElement Popup(Element child, bool isOpen = false, Action? onClosed = null) =>
        new(child) { IsOpen = isOpen, OnClosed = onClosed };
    public static FlyoutElement Flyout(Element target, Element flyoutContent) => new(target, flyoutContent);
    public static ContentFlyoutElement ContentFlyout(Element content, FlyoutPlacementMode placement = FlyoutPlacementMode.Auto) =>
        new(content) { Placement = placement };
    public static MenuFlyoutContentElement MenuItems(FlyoutPlacementMode placement, params MenuFlyoutItemBase[] items) =>
        new MenuFlyoutContentElement(items) { Placement = placement };
    public static CommandBarFlyoutElement CommandBarFlyout(Element target, AppBarItemBase[]? primaryCommands = null,
        AppBarItemBase[]? secondaryCommands = null) => new(target, primaryCommands, secondaryCommands);
    public static DropDownButtonElement DropDownButton(string label, Element? flyout = null) => new(label, flyout);
    public static DropDownButtonElement DropDownButton(Element content, Element? flyout = null) =>
        new("", flyout) { ContentElement = content };
    public static SplitButtonElement SplitButton(string label, Action? onClick = null, Element? flyout = null) =>
        new(label, onClick, flyout);
    public static SplitButtonElement SplitButton(Element content, Action? onClick = null, Element? flyout = null) =>
        new("", onClick, flyout) { ContentElement = content };
    public static SplitButtonElement SplitButton(Command command, Element? flyout = null) =>
        new(command.Label, null, flyout) { Command = command };
    public static ToggleSplitButtonElement ToggleSplitButton(string label, Optional<bool> isChecked = default,
        Action<bool>? onIsCheckedChanged = null, Element? flyout = null) => new(label, isChecked, onIsCheckedChanged, flyout);
    public static ToggleSplitButtonElement ToggleSplitButton(Element content, Optional<bool> isChecked = default,
        Action<bool>? onIsCheckedChanged = null, Element? flyout = null) =>
        new("", isChecked, onIsCheckedChanged, flyout) { ContentElement = content };
    public static ToggleSplitButtonElement ToggleSplitButton(Command command, Optional<bool> isChecked = default, Element? flyout = null) =>
        new ToggleSplitButtonElement(command.Label, isChecked, null, flyout)
        {
            Command = command,
        }.IsEnabled(command.IsEnabled);
}

public static partial class ElementExtensions
{
    public static FlyoutElement Set(this FlyoutElement el, Action<Popup> configure) =>
        el with { ConfigureSurface = el.ConfigureSurface + (configure ?? throw new ArgumentNullException(nameof(configure))) };
    public static PopupElement Set(this PopupElement el, Action<Popup> configure) => el.ConfigureNative(c => configure((Popup)c));
    public static PopupElement Opened(this PopupElement el, Action handler) => el with { OnOpened = handler };
    public static PopupElement Closed(this PopupElement el, Action handler) => el with { OnClosed = handler };
    public static PopupElement IsLightDismissEnabled(this PopupElement el, bool enabled = true) => el with { IsLightDismissEnabled = enabled };
    public static FlyoutElement Opened(this FlyoutElement el, Action handler) => el with { OnOpened = handler };
    public static FlyoutElement Closed(this FlyoutElement el, Action handler) => el with { OnClosed = handler };
    public static FlyoutElement ShowMode(this FlyoutElement el, FlyoutShowMode mode) => el with { ShowMode = mode };
    public static FlyoutElement AreOpenCloseAnimationsEnabled(this FlyoutElement el, bool enabled = true) =>
        el with { AreOpenCloseAnimationsEnabled = enabled };
    public static SplitButtonElement Click(this SplitButtonElement el, Action handler) => el with { OnClick = handler };
    public static ToggleSplitButtonElement IsCheckedChanged(this ToggleSplitButtonElement el, Action<bool> handler) =>
        el with { OnIsCheckedChanged = handler };
}
