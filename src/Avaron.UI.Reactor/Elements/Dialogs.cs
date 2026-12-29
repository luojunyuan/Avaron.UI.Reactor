using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Avaron.UI.Reactor.Localization;

namespace Avaron.UI.Reactor;

public enum ContentDialogResult { None, Primary, Secondary }
public enum ContentDialogButton { None, Primary, Secondary, Close }
public enum TeachingTipPlacementMode { Auto, Top, Bottom, Left, Right, TopRight, TopLeft, BottomRight, BottomLeft,
    LeftTop, LeftBottom, RightTop, RightBottom, Center }

/// <summary>Owns a native modal WPF window only while the dialog is open.</summary>
public sealed class ContentDialog : FrameworkElement
{
    private readonly ContentPresenter _content = new();
    private readonly Button _primary = new(), _secondary = new(), _close = new();
    private ContentDialogElement? _current;
    private Window? _window;
    private ContentDialogResult _result;
    private bool _pending;
    public Window? DialogWindow => _window;

    internal ContentDialog()
    {
        Loaded += (_, _) => TryShow();
        Unloaded += (_, _) => _window?.Close();
        _primary.Click += (_, _) => Dismiss(ContentDialogResult.Primary);
        _secondary.Click += (_, _) => Dismiss(ContentDialogResult.Secondary);
        _close.Click += (_, _) => Dismiss(ContentDialogResult.None);
    }

    private void Dismiss(ContentDialogResult result)
    {
        _result = result;
        _window?.Close();
    }

    internal void SetContent(FrameworkElement content) => _content.Content = content;

    internal void Update(ContentDialogElement model)
    {
        var wasOpen = _current?.IsOpen == true;
        _current = model;
        SetButton(_primary, model.PrimaryButtonText, model.IsPrimaryButtonEnabled, ContentDialogButton.Primary);
        SetButton(_secondary, model.SecondaryButtonText, model.IsSecondaryButtonEnabled, ContentDialogButton.Secondary);
        SetButton(_close, model.CloseButtonText, true, ContentDialogButton.Close);
        if (_window != null) _window.Title = model.Title;
        if (model.IsOpen == wasOpen) return;
        _pending = model.IsOpen;
        if (!model.IsOpen) Dismiss(ContentDialogResult.None);
        else TryShow();

        void SetButton(Button button, string? caption, bool enabled, ContentDialogButton role)
        {
            button.Content = caption;
            button.Margin = new Thickness(4);
            button.MinWidth = 80;
            button.IsEnabled = enabled;
            button.Visibility = string.IsNullOrEmpty(caption) ? Visibility.Collapsed : Visibility.Visible;
            button.IsDefault = model.DefaultButton == role;
        }
    }

    private void TryShow()
    {
        if (!IsLoaded || !_pending) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (!IsLoaded || !_pending || _current is not { IsOpen: true } model || _window != null) return;
            _pending = false;
            _result = ContentDialogResult.None;
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0), Children = { _primary, _secondary, _close } };
            var layout = new StackPanel { Margin = new Thickness(20), Children = { _content, actions } };
            var dialog = _window = new Window
            {
                Title = model.Title, Owner = Window.GetWindow(this), Content = layout, ShowInTaskbar = false,
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                MinWidth = 300, ResizeMode = ResizeMode.NoResize
            };
            dialog.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Dismiss(ContentDialogResult.None); }
            };
            dialog.Loaded += (_, _) => _current?.OnOpened?.Invoke();
            dialog.Closed += (_, _) =>
            {
                actions.Children.Clear();
                layout.Children.Clear();
                _window = null;
                _current?.OnClosed?.Invoke(_result);
            };
            dialog.ShowDialog();
        }, DispatcherPriority.Loaded);
    }

    internal void DisposeDialog()
    {
        _current = null;
        _pending = false;
        _window?.Close();
        _content.Content = null;
    }
}

public sealed record ContentDialogElement(string Title, Element Content, string PrimaryButtonText = "OK") : WpfElement, IChildPresenter
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool IsOpen { get; init; }
    public string? SecondaryButtonText { get; init; }
    public string? CloseButtonText { get; init; }
    public ContentDialogButton DefaultButton { get; init; } = ContentDialogButton.Primary;
    public bool IsPrimaryButtonEnabled { get; init; } = true;
    public bool IsSecondaryButtonEnabled { get; init; } = true;
    public Action? OnOpened { get; init; }
    public Action<ContentDialogResult>? OnClosed { get; init; }
    public override IReadOnlyList<Element> Children => [Content];
    internal override FrameworkElement Create() => new ContentDialog();
    internal override void Patch(FrameworkElement control, Element? previous) => ((ContentDialog)control).Update(this);
    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children) =>
        ((ContentDialog)control).SetContent(children[0]);
    internal override void Release(FrameworkElement control) => ((ContentDialog)control).DisposeDialog();
}

public sealed class TeachingTip : Popup
{
    private readonly StackPanel _layout = new();
    private readonly TextBlock _title = new() { FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _subtitle = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _action = new(), _close = new();
    private TeachingTipElement? _current;
    private bool _pending;

    internal TeachingTip()
    {
        Child = new Border { Child = _layout, Background = SystemColors.WindowBrush, BorderBrush = SystemColors.ActiveBorderBrush,
            BorderThickness = new Thickness(1), Padding = new Thickness(12), MaxWidth = 420 };
        _action.Click += (_, _) => _current?.OnActionButtonClick?.Invoke();
        _close.Click += (_, _) => IsOpen = false;
        Closed += (_, _) => _current?.OnClosed?.Invoke();
        Loaded += (_, _) => TryShow();
        Unloaded += (_, _) => IsOpen = false;
        _layout.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) IsOpen = false; };
    }

    private void TryShow()
    {
        if (!_pending || !IsLoaded) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (!_pending || !IsLoaded || _current == null) return;
            PlacementTarget = _current.Target?.Current ?? Window.GetWindow(this);
            _pending = false;
            IsOpen = true;
        }, DispatcherPriority.Loaded);
    }

    internal void Update(TeachingTipElement model)
    {
        var wasOpen = _current?.IsOpen == true;
        _current = model;
        _title.Text = model.Title;
        _subtitle.Text = model.Subtitle;
        _subtitle.Visibility = string.IsNullOrEmpty(model.Subtitle) ? Visibility.Collapsed : Visibility.Visible;
        _action.Content = model.ActionButtonContent;
        _action.Visibility = string.IsNullOrEmpty(model.ActionButtonContent) ? Visibility.Collapsed : Visibility.Visible;
        _close.Content = model.CloseButtonContent ?? ReactorStrings.Get(ReactorStringKeys.CommandClose);
        PlacementTarget = model.Target?.Current ?? Window.GetWindow(this);
        Placement = model.PreferredPlacement switch
        {
            TeachingTipPlacementMode.Bottom or TeachingTipPlacementMode.BottomLeft or TeachingTipPlacementMode.BottomRight => PlacementMode.Bottom,
            TeachingTipPlacementMode.Left or TeachingTipPlacementMode.LeftTop or TeachingTipPlacementMode.LeftBottom => PlacementMode.Left,
            TeachingTipPlacementMode.Right or TeachingTipPlacementMode.RightTop or TeachingTipPlacementMode.RightBottom => PlacementMode.Right,
            TeachingTipPlacementMode.Center => PlacementMode.Center,
            _ => PlacementMode.Top
        };
        HorizontalOffset = model.PlacementMargin.Left - model.PlacementMargin.Right;
        VerticalOffset = model.PlacementMargin.Top - model.PlacementMargin.Bottom;
        if (wasOpen == model.IsOpen) return;
        _pending = model.IsOpen;
        if (!_pending) IsOpen = false;
        else TryShow();
    }

    internal void Present(IReadOnlyList<FrameworkElement> children)
    {
        _layout.Children.Clear();
        int index = 0;
        if (_current?.HeroContent != null) _layout.Children.Add(children[index++]);
        if (_current?.IconSource != null) _layout.Children.Add(children[index++]);
        _layout.Children.Add(_title);
        _layout.Children.Add(_subtitle);
        if (_current?.Content != null) _layout.Children.Add(children[index]);
        _layout.Children.Add(_action);
        _layout.Children.Add(_close);
    }

    internal void DisposeTip()
    {
        _current = null;
        _pending = false;
        IsOpen = false;
        PlacementTarget = null;
        _layout.Children.Clear();
    }
}

public sealed record TeachingTipElement(string Title, string? Subtitle = null) : WpfElement, IChildPresenter
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public ElementRef? Target { get; init; }
    public bool IsOpen { get; init; }
    public Element? Content { get; init; }
    public Element? HeroContent { get; init; }
    public IconData? IconSource { get; init; }
    public string? ActionButtonContent { get; init; }
    public string? CloseButtonContent { get; init; }
    public Action? OnActionButtonClick { get; init; }
    public Action? OnClosed { get; init; }
    public Thickness PlacementMargin { get; init; }
    public TeachingTipPlacementMode PreferredPlacement { get; init; }
    public override IReadOnlyList<Element> Children =>
        new[] { HeroContent, IconSource == null ? null : Factories.Icon(IconSource), Content }.OfType<Element>().ToArray();
    internal override FrameworkElement Create() => new TeachingTip();
    internal override void Patch(FrameworkElement control, Element? previous) => ((TeachingTip)control).Update(this);
    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children) =>
        ((TeachingTip)control).Present(children);
    internal override void Release(FrameworkElement control) => ((TeachingTip)control).DisposeTip();
}

public static partial class Factories
{
    public static ContentDialogElement ContentDialog(string title, Element content, string? primaryButtonText = null) =>
        new(title, content, primaryButtonText ?? ReactorStrings.Get(ReactorStringKeys.ContentDialogPrimaryButton));
    public static TeachingTipElement TeachingTip(string title, string? subtitle = null, ElementRef? target = null) =>
        new(title, subtitle) { Target = target };
}

public static partial class ElementExtensions
{
    public static ContentDialogElement Set(this ContentDialogElement el, Action<ContentDialog> configure) =>
        el.ConfigureNative(c => configure((ContentDialog)c));
    public static ContentDialogElement Closed(this ContentDialogElement el, Action<ContentDialogResult> handler) => el with { OnClosed = handler };
    public static ContentDialogElement Opened(this ContentDialogElement el, Action handler) => el with { OnOpened = handler };
    public static ContentDialogElement IsPrimaryButtonEnabled(this ContentDialogElement el, bool enabled = true) => el with { IsPrimaryButtonEnabled = enabled };
    public static ContentDialogElement IsSecondaryButtonEnabled(this ContentDialogElement el, bool enabled = true) => el with { IsSecondaryButtonEnabled = enabled };
    public static TeachingTipElement Set(this TeachingTipElement el, Action<TeachingTip> configure) => el.ConfigureNative(c => configure((TeachingTip)c));
    public static TeachingTipElement Target(this TeachingTipElement el, ElementRef target) => el with { Target = target };
    public static TeachingTipElement ActionButtonClick(this TeachingTipElement el, Action handler) => el with { OnActionButtonClick = handler };
    public static TeachingTipElement Closed(this TeachingTipElement el, Action handler) => el with { OnClosed = handler };
    public static TeachingTipElement HeroContent(this TeachingTipElement el, Element hero) => el with { HeroContent = hero };
    public static TeachingTipElement IconSource(this TeachingTipElement el, IconData icon) => el with { IconSource = icon };
    public static TeachingTipElement PlacementMargin(this TeachingTipElement el, Thickness margin) => el with { PlacementMargin = margin };
    public static TeachingTipElement PreferredPlacement(this TeachingTipElement el, TeachingTipPlacementMode placement) => el with { PreferredPlacement = placement };
}
