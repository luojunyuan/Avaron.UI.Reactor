using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Avaron.UI.Reactor.Factories;
using static Avaron.UI.Reactor.MaskedTextBoxDsl;

namespace Compatibility;

/// <summary>Checks the upstream mask/formatter algorithms and their WPF edit lifecycle.</summary>
internal static class FormattingChecks
{
    private sealed class SingleElement(Element value) : Component
    {
        public override Element Render() => value;
    }

    private sealed class ReRenderingUncontrolledBox : Component
    {
        public Action? Rerender { get; private set; }

        public override Element Render()
        {
            var (_, setRevision) = UseState(0);
            Rerender = () => setRevision(1);
            return TextBox().Formatter(InputFormatter.TrimWhitespace);
        }
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var phoneMask = new MaskEngine(MaskPreset.PhoneUS);
        Require(phoneMask.Apply("5551234567") == "(555) 123-4567",
            "MaskEngine did not insert the PhoneUS literals.");
        var navigationMask = new MaskEngine("000-0000");
        Require(phoneMask.GetRawValue("(555) 123-4567") == "5551234567" &&
                phoneMask.IsComplete("(555) 123-4567") &&
                navigationMask.NextInputPosition(3) == 4 &&
                navigationMask.PreviousInputPosition(3) == 2,
            "MaskEngine raw value, completion, or cursor navigation is incorrect.");

        var pipeline = new FormatterPipeline(InputFormatter.TrimWhitespace, InputFormatter.UpperCase);
        var pipelineResult = pipeline.Format("  hello  ", 7);
        Require(pipelineResult.Output == "HELLO" && pipelineResult.CursorPos == 5 &&
                pipeline.Parse("HELLO") == "HELLO",
            "FormatterPipeline did not run formatters in order or parse in reverse.");
        Require(InputFormatter.PhoneUS.Format("5551234567", 10).Output == "(555) 123-4567" &&
                InputFormatter.PhoneUS.Parse("(555) 123-4567") == "5551234567",
            "InputFormatter.PhoneUS did not format and parse its upstream contract.");

        var controlledEdits = new List<string>();
        await Mount(host, TextBox("hello", controlledEdits.Add)
            .Formatter(InputFormatter.UpperCase));
        var controlled = (TextBox)host.Content;
        Require(controlled.Text == "HELLO", "Controlled formatter did not format the initial value.");
        controlled.Text = "mixed";
        Require(controlled.Text == "MIXED" && controlledEdits.LastOrDefault() == "MIXED",
            "Controlled formatter did not normalize an actual edit and notify the model.");

        var parsed = new List<string>();
        await Mount(host, TextBox("one", parsed.Add)
            .Formatter(InputFormatter.Custom(value => $"<{value}>", value => value.Trim('<', '>'))));
        var custom = (TextBox)host.Content;
        Require(custom.Text == "<one>", "Custom formatter did not format the controlled value.");
        custom.Text = "two";
        Require(custom.Text == "<two>" && parsed.LastOrDefault() == "two",
            "Custom formatter did not parse the value delivered by an actual edit.");

        await Mount(host, TextBox().Formatter(InputFormatter.TrimWhitespace));
        var uncontrolled = (TextBox)host.Content;
        uncontrolled.Text = "  local  ";
        Require(uncontrolled.Text == "local", "Uncontrolled formatter did not normalize a user edit.");
        uncontrolled.Text = "  blur  ";
        uncontrolled.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Require(uncontrolled.Text == "blur", "Uncontrolled formatter did not commit on lost focus.");
        var rerender = new ReRenderingUncontrolledBox();
        host.Mount(rerender);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var same = (TextBox)host.Content;
        same.Text = "  rerender  ";
        Require(same.Text == "rerender", "Uncontrolled formatter did not normalize before rerender.");
        rerender.Rerender?.Invoke();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(ReferenceEquals(same, host.Content) && same.Text == "rerender",
            "Uncontrolled formatter did not preserve text across reconciliation.");

        var maskedEdits = new List<string>();
        await Mount(host, MaskedTextBox("", maskedEdits.Add, MaskPreset.PhoneUS));
        var masked = (TextBox)host.Content;
        masked.Text = "5551234567";
        Require(masked.Text == "(555) 123-4567" &&
                maskedEdits.LastOrDefault() == "(555) 123-4567",
            "MaskedTextBox did not enforce its mask during an actual edit.");
        masked.Text = "55512";
        Require(masked.Text == "(555) 12_-____",
            "MaskedTextBox did not accept a partial masked edit.");

        var detachedCallbacks = 0;
        await Mount(host, TextBox("before", _ => detachedCallbacks++)
            .Formatter(InputFormatter.UpperCase));
        var detached = (TextBox)host.Content;
        host.Mount(new SingleElement(TextBlock("replacement")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        detached.Text = "after";
        Require(detachedCallbacks == 0, "Formatted TextBox callback survived unmount.");

        var threw = false;
        try { _ = InputFormatter.AllowOnly("[").Format("x", 1); }
        catch (ArgumentException) { threw = true; }
        Require(threw, "Invalid InputFormatter regex did not report an error.");

        threw = false;
        try { _ = TextBox().Formatter((InputFormatter)null!); }
        catch (ArgumentNullException) { threw = true; }
        Require(threw, "Null formatter did not report an error.");
    }

    private static async Task Mount(ReactorHost host, Element element)
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
