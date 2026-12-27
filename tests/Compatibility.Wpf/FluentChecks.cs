using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Layout;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

/// <summary>Behavior checks for the final WPF fluent modifier mappings.</summary>
internal static class FluentChecks
{
    private sealed class SingleElement(Element value) : Component
    {
        public override Element Render() => value;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        CheckNamedModifiers();
        var commandBar = await Mount<ToolBar>(host,
            CommandBar().Set(control => control.Tag = "command-bar"));
        Require(Equals(commandBar.Tag, "command-bar"), "CommandBar.Set did not receive the WPF ToolBar.");

        var commandBarFlyout = await Mount<Border>(host,
            CommandBarFlyout(Button("target")).Set(control => control.Tag = "command-bar-flyout"));
        Require(Equals(commandBarFlyout.Tag, "command-bar-flyout"),
            "CommandBarFlyout.Set did not receive the WPF root Border.");

        var flex = await Mount<FlexPanel>(host,
            Flex(TextBlock("flex")).Set(control => control.Tag = "flex"));
        Require(Equals(flex.Tag, "flex"), "Flex.Set did not receive the WPF FlexPanel.");

        var flip = await Mount<TabControl>(host,
            FlipView(TextBlock("flip")).Set(control => control.Tag = "flip"));
        Require(Equals(flip.Tag, "flip"), "FlipView.Set did not receive the WPF TabControl.");

        var icon = await Mount<Viewbox>(host,
            Icon("Accept").Set(control => control.Tag = "icon"));
        Require(Equals(icon.Tag, "icon"), "Icon.Set did not receive the WPF Viewbox.");

        var person = await Mount<Border>(host,
            PersonPicture().Set(control => control.Tag = "person"));
        Require(Equals(person.Tag, "person"), "PersonPicture.Set did not receive the WPF Border.");

        var pivot = await Mount<TabControl>(host,
            Pivot().Set(control => control.Tag = "pivot"));
        Require(Equals(pivot.Tag, "pivot"), "Pivot.Set did not receive the WPF TabControl.");

        var accent = await Mount<Button>(host, Button("accent").AccentButton());
        Require(ReferenceEquals(accent.Background, SystemColors.HighlightBrush) &&
                ReferenceEquals(accent.Foreground, SystemColors.HighlightTextBrush),
            "AccentButton did not apply the WPF accent colors.");
        var subtle = await Mount<Button>(host, Button("subtle").SubtleButton());
        Require(ReferenceEquals(subtle.Background, Brushes.Transparent) &&
                subtle.BorderThickness == new Thickness(0),
            "SubtleButton did not clear the WPF button chrome.");
        var link = await Mount<Button>(host, Button("link").TextLink());
        Require(ReferenceEquals(link.Background, Brushes.Transparent) &&
                ReferenceEquals(link.Foreground, SystemColors.HotTrackBrush) &&
                link.BorderThickness == new Thickness(0),
            "TextLink did not apply the WPF link style.");

        var commandCalls = 0;
        var command = new Command { Label = "Run", Execute = () => commandCalls++ };
        var commandButton = await Mount<Button>(host, Button(command));
        commandButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Require(commandCalls == 1, "Button.Command did not invoke the command on click.");
        var blocked = Button("old", onClick: () => commandCalls += 10).Command(command).IsDisabledFocusable();
        Require(blocked.OnClick is null, "Command did not clear the original click handler.");
        var submit = await Mount<Button>(host, blocked);
        submit.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Require(commandCalls == 1 && submit.IsEnabled && KeyboardNavigation.GetIsTabStop(submit) && submit.Opacity < 1,
            "DisabledFocusable must suppress commands while keeping a dimmed tab stop.");

        await CheckNativeEvents(host);
    }

    private static void CheckNamedModifiers()
    {
        var color = ColorPicker()
            .ColorSliderVisible()
            .ColorChannelTextInputVisible(visible: false)
            .HexInputVisible(visible: true)
            .SaturationRange(minSaturation: 1, maxSaturation: 99)
            .ValueRange(minValue: 2, maxValue: 98);
        Require(color.IsColorSliderVisible && !color.IsColorChannelTextInputVisible &&
                color.IsHexInputVisible && color.MinSaturation == 1 && color.MaxSaturation == 99 &&
                color.MinValue == 2 && color.MaxValue == 98,
            "ColorPicker named fluent modifiers did not preserve their values.");

        var suggest = AutoSuggestDsl.AutoSuggest("selected").PlaceholderText(text: "Search");
        Require(suggest.PlaceholderText == "Search", "AutoSuggestElement.PlaceholderText did not set the descriptor.");

        var navigation = NavigationView().IsPaneOpen(isPaneOpen: false, onPaneOpenChanged: _ => { });
        Require(!navigation.IsPaneOpen && navigation.OnPaneOpenChanged is not null,
            "NavigationView.IsPaneOpen named arguments did not bind.");
        var split = SplitView().IsPaneOpen(isPaneOpen: false, onPaneOpenChanged: _ => { })
            .PaneBackground(theme: Theme.ControlFill);
        Require(!split.IsPaneOpen && split.PaneBackgroundTheme == Theme.ControlFill,
            "SplitView named pane modifiers did not bind.");

        _ = RichEditBox().SelectionHighlightColor(new SolidColorBrush(Colors.Gold));
        _ = TextBox().FocusMeta(fm: new Avaron.UI.Reactor.FocusManager(), fieldName: "named");
        _ = TextBox().ValidateAsync(fieldName: "named", asyncValidators: []);
        _ = Button("named").WithErrorStyling(ctx: new ValidationContext(), fieldName: "named");
        var rule = ValidationRuleDsl.ValidationRule(() => true, "ok", "named");
        rule.Evaluate(ctx: new ValidationContext());
        _ = rule.EvaluateAsync(ctx: new ValidationContext());
    }

    private static async Task CheckNativeEvents(ReactorHost host)
    {
        var seen = new List<string>();
        var element = Border(null)
            .OnSizeChanged((_, _) => seen.Add("size"))
            .OnGotFocus((_, _) => seen.Add("got-focus"))
            .OnLostFocus((_, _) => seen.Add("lost-focus"))
            .OnKeyDown((_, _) => seen.Add("key-down"))
            .OnKeyUp((_, _) => seen.Add("key-up"))
            .OnPreviewKeyDown((_, _) => seen.Add("preview-key-down"))
            .OnPreviewKeyUp((_, _) => seen.Add("preview-key-up"))
            .OnPointerPressed((_, _) => seen.Add("pressed"))
            .OnPointerReleased((_, _) => seen.Add("released"))
            .OnPointerEntered((_, _) => seen.Add("entered"))
            .OnPointerExited((_, _) => seen.Add("exited"))
            .OnPointerMoved((_, _) => seen.Add("moved"))
            .OnPointerWheelChanged((_, _) => seen.Add("wheel"))
            .OnPointerCaptureLost((_, _) => seen.Add("capture-lost"))
            .OnTapped((_, _) => seen.Add("tapped"))
            .OnRightTapped((_, _) => seen.Add("right-tapped"))
            .OnDoubleTapped((_, _) => seen.Add("double-tapped"));
        var button = await Mount<Border>(host, element);

        button.Width = 37;
        button.Measure(new Size(200, 80));
        button.Arrange(new Rect(0, 0, 37, 32));
        button.UpdateLayout();
        button.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));
        button.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        button.RaiseEvent(KeyArgs(button, UIElement.KeyDownEvent));
        button.RaiseEvent(KeyArgs(button, UIElement.KeyUpEvent));
        button.RaiseEvent(KeyArgs(button, UIElement.PreviewKeyDownEvent));
        button.RaiseEvent(KeyArgs(button, UIElement.PreviewKeyUpEvent));
        button.RaiseEvent(ButtonArgs(UIElement.MouseDownEvent));
        button.RaiseEvent(ButtonArgs(UIElement.MouseUpEvent));
        button.RaiseEvent(MouseArgs(UIElement.MouseEnterEvent));
        button.RaiseEvent(MouseArgs(UIElement.MouseLeaveEvent));
        button.RaiseEvent(MouseArgs(UIElement.MouseMoveEvent));
        button.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, 120)
        {
            RoutedEvent = UIElement.MouseWheelEvent,
        });
        button.RaiseEvent(MouseArgs(UIElement.LostMouseCaptureEvent));
        button.RaiseEvent(ButtonArgs(UIElement.MouseLeftButtonUpEvent));
        button.RaiseEvent(ButtonArgs(UIElement.MouseRightButtonUpEvent));
        button.RaiseEvent(ButtonArgs(Control.MouseDoubleClickEvent));

        var expected = new[]
        {
            "size", "got-focus", "lost-focus", "key-down", "key-up", "preview-key-down", "preview-key-up",
            "pressed", "released", "entered", "exited", "moved", "wheel", "capture-lost", "tapped",
            "right-tapped", "double-tapped",
        };
        Require(expected.All(seen.Contains),
            $"Native WPF On* modifiers did not receive their routed events ({string.Join(",", seen)}).");

        // A replacement removes the old handler set from the reused native control.
        var before = seen.Count;
        host.Mount(new SingleElement(Button("replacement")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        button.RaiseEvent(ButtonArgs(UIElement.MouseDownEvent));
        Require(seen.Count == before, "Removed On* handlers survived an element replacement.");
    }

    private static KeyEventArgs KeyArgs(FrameworkElement source, RoutedEvent routedEvent) =>
        new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(source) ??
            throw new InvalidOperationException("The test control is not connected to a WPF presentation source."),
            Environment.TickCount, Key.A) { RoutedEvent = routedEvent };

    private static MouseButtonEventArgs ButtonArgs(RoutedEvent routedEvent) =>
        new(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent };

    private static MouseEventArgs MouseArgs(RoutedEvent routedEvent) =>
        new(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = routedEvent };

    private static async Task<T> Mount<T>(ReactorHost host, Element element) where T : class
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return host.Content as T ?? throw new Exception(
            $"Expected {typeof(T).Name}, got {host.Content?.GetType().Name ?? "null"}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }
}
