using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Animation;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

/// <summary>Focused checks for preview.19 modifiers that have WPF mappings.</summary>
internal static class ModifierChecks
{
    private sealed class DecimalFormatter : INumberFormatter2
    {
        public string Format(double value) => $"{value:0.00}";
    }

    private sealed class SingleElement(Element value) : Component
    {
        public override Element Render() => value;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var text = await Mount<TextBlock>(host,
            TextBlock("modifier")
                .CharacterSpacing(120)
                .MaxLines(2)
                .AccessibilityHidden()
                .FullDescription("decorative text")
                .MarginInlineStart(7));
        Require((int)text.GetValue(WpfModifierProperties.CharacterSpacingProperty) == 120,
            "CharacterSpacing did not reach the mounted TextBlock.");
        Require((int)text.GetValue(WpfModifierProperties.MaxLinesProperty) == 2,
            "MaxLines did not reach the mounted TextBlock.");
        Require(text.MaxHeight < double.PositiveInfinity && text.MaxHeight > 20,
            "MaxLines did not constrain the rendered TextBlock height.");
        Require(WpfModifierProperties.GetAccessibilityView(text) == AccessibilityView.Raw,
            "AccessibilityHidden did not mark the mounted control.");
        Require(text.Text == "modifier",
            "CharacterSpacing changed the logical Text instead of the rendered effects.");
        Require(Math.Abs(text.Margin.Left - 7) < .001,
            "MarginInlineStart did not map to the WPF margin in LTR flow.");
        text.Measure(new Size(1000, 100));
        var plain = new TextBlock { Text = "modifier", FontSize = text.FontSize };
        plain.Measure(new Size(1000, 100));
        Require(text.DesiredSize.Width > plain.DesiredSize.Width,
            "CharacterSpacing did not change the rendered text width.");

        var expander = await Mount<Expander>(host,
            Expander("body", TextBlock("content"))
                .HeaderContent(TextBlock("header"))
                .ContentTransitions(new TransitionCollection(new[] { Transition.Fade })));
        Require(expander.Header is TextBlock { Text: "header" } &&
                expander.Content is TextBlock { Text: "content" },
            "Expander HeaderContent did not reconcile both children.");

        var enabledButton = await Mount<Button>(host,
            Button("enabled").IsDisabledFocusable(false));
        Require(KeyboardNavigation.GetIsTabStop(enabledButton),
            "IsDisabledFocusable(false) changed an enabled button's tab stop.");
        var disabledButton = await Mount<Button>(host,
            new ButtonElement("disabled", IsEnabled: false).IsDisabledFocusable(false));
        Require(!disabledButton.IsEnabled && !KeyboardNavigation.GetIsTabStop(disabledButton),
            "An actually disabled button without IsDisabledFocusable should leave the tab order.");

        var button = await Mount<Button>(host,
            Button("disabled focus")
                .IsDisabledFocusable()
                .LayoutAnimation(TimeSpan.FromMilliseconds(120))
                .InteractionStates(states => states.PointerOver(opacity: .75f))
                .WithTransitions(Transition.Fade));
        Require(KeyboardNavigation.GetIsTabStop(button),
            "IsDisabledFocusable did not retain the button tab stop.");
        Require(button.GetValue(WpfModifierProperties.LayoutAnimationProperty) is LayoutAnimationConfig layout &&
                layout.Duration == TimeSpan.FromMilliseconds(120),
            "LayoutAnimation metadata was not attached.");
        Require(button.GetValue(WpfModifierProperties.ContentTransitionsProperty) is TransitionCollection { Count: 1 },
            "WithTransitions metadata was not attached.");

        var number = await Mount<TextBox>(host,
            NumberBox(3.5).NumberFormatter(new DecimalFormatter()));
        Require(number.Text == "3.50", "NumberFormatter did not format the rendered NumberBox value.");

        var password = await Mount<PasswordBox>(host,
            PasswordBox("secret").PasswordRevealMode(PasswordRevealMode.Peek));
        Require(password.PasswordChar == '\u25CF',
            "PasswordRevealMode.Peek exposed the password before user interaction.");
        var layer = AdornerLayer.GetAdornerLayer(password) ?? throw new Exception("No password adorner layer.");
        var reveal = layer.GetAdorners(password)?.SingleOrDefault();
        var revealButton = reveal is null ? null : FindVisual<Button>(reveal);
        var revealText = reveal is null ? null : FindVisual<TextBlock>(reveal);
        Require(revealButton is not null && revealText is not null,
            "PasswordRevealMode.Peek did not create an explicit preview button and overlay.");
        var editorHit = reveal!.InputHitTest(new Point(4, 4));
        Require(editorHit is null && reveal.ActualWidth == password.ActualWidth,
            $"Preview overlay bounds or hit test failed ({editorHit?.GetType().Name}, {reveal.ActualWidth}/{password.ActualWidth}).");
        static MouseButtonEventArgs Press() => new(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
        };
        revealButton!.RaiseEvent(Press());
        Require(revealText!.Visibility == Visibility.Visible && revealText.Text == "secret",
            "PasswordRevealMode.Peek did not draw the password while the preview button was pressed.");
        Require(System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(revealText) is null,
            "The preview created an automation peer for transient plaintext.");
        var release = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent,
        };
        revealButton.RaiseEvent(release);
        Require(revealText.Visibility == Visibility.Collapsed && revealText.Text == "",
            "PasswordRevealMode.Peek did not clear the preview after release.");
        revealButton.RaiseEvent(Press());
        password.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Require(revealText.Visibility == Visibility.Collapsed && revealText.Text == "",
            "PasswordRevealMode.Peek did not clear the preview on focus loss.");
        revealButton.RaiseEvent(Press());
        Require(revealText.Visibility == Visibility.Visible,
            "PasswordRevealMode.Peek could not be pressed again before unmount.");
        host.Mount(new SingleElement(TextBlock("replacement")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(revealText.Visibility == Visibility.Collapsed && revealText.Text == "" &&
                (layer.GetAdorners(password) is null || !layer.GetAdorners(password)!.Contains(reveal)),
            "PasswordRevealMode.Peek did not clear and detach its preview on unload.");
        host.Mount(new SingleElement(PasswordBox("secret").PasswordRevealMode(PasswordRevealMode.Hidden)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(host.Content is PasswordBox { PasswordChar: '\u25CF' },
            "PasswordRevealMode.Hidden did not restore the WPF password mask.");

        var auto = await Mount<ComboBox>(host,
            AutoSuggestBox().Suggestions("first", "second"));
        auto.IsEditable = true;
        auto.SelectedIndex = 1;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(auto.SelectedIndex == 1, "AutoSuggestBox did not remain interactive after modifier setup.");
    }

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

    private static T? FindVisual<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match)
            return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindVisual<T>(VisualTreeHelper.GetChild(root, i)) is { } child)
                return child;
        }
        return null;
    }
}
