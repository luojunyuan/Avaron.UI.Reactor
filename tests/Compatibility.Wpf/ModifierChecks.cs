using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
        };
        password.RaiseEvent(press);
        Require(password.PasswordChar == '\0',
            "PasswordRevealMode.Peek did not reveal the password while pressed.");
        var release = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent,
        };
        password.RaiseEvent(release);
        Require(password.PasswordChar == '\u25CF',
            "PasswordRevealMode.Peek did not restore the password mask after release.");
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
}
