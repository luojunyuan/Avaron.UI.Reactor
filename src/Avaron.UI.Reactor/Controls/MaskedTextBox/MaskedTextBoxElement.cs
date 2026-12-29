using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Avaron.UI.Reactor;

/// <summary>A WPF text box that applies the preview.19 mask engine to user edits.</summary>
public sealed record MaskedTextBoxElement(
    string Value,
    Action<string>? OnChanged = null,
    string? Mask = null,
    string? Header = null,
    char Placeholder = '_') : WpfControlElement<TextBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    /// <summary>The value without mask literals and placeholder characters.</summary>
    public string RawValue
    {
        get
        {
            if (Mask is null) return Value;
            return new MaskEngine(Mask).GetRawValue(Value, Placeholder);
        }
    }

    /// <summary>Whether every required mask position is filled.</summary>
    public bool IsComplete => Mask is null || new MaskEngine(Mask).IsComplete(Value, Placeholder);

    public string? PlaceholderText { get; init; }
    public bool IsReadOnly { get; init; }
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(TextBox control, WpfControlState state)
    {
        var applying = false;
        TextChangedEventHandler changed = (_, _) =>
        {
            if (applying || state.IsPatching || state.Current is not MaskedTextBoxElement element)
                return;

            var formatted = element.ApplyMask(control.Text);
            if (!StringComparer.Ordinal.Equals(control.Text, formatted))
            {
                applying = true;
                try
                {
                    var caret = control.CaretIndex;
                    var oldLength = control.Text.Length;
                    control.Text = formatted;
                    control.CaretIndex = Math.Min(formatted.Length, caret + Math.Max(0, formatted.Length - oldLength));
                }
                finally
                {
                    applying = false;
                }
            }

            element.OnChanged?.Invoke(control.Text);
        };
        control.TextChanged += changed;
        state.AddDetach(() => control.TextChanged -= changed);
    }

    private protected override void PatchControl(TextBox control, Element? previous, WpfControlState state)
    {
        var old = previous as MaskedTextBoxElement;
        Set(control.IsReadOnly, IsReadOnly, value => control.IsReadOnly = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        var formatted = ApplyMask(Value);
        if (!StringComparer.Ordinal.Equals(control.Text, formatted))
        {
            var caret = control.CaretIndex;
            control.Text = formatted;
            control.CaretIndex = Math.Min(formatted.Length, caret);
        }

        ApplyHintAndHeader(control, PlaceholderText, old?.PlaceholderText, Header, old?.Header);
        if (PlaceholderText is null)
        {
            control.ClearValue(FrameworkElement.ToolTipProperty);
            control.ClearValue(AutomationProperties.HelpTextProperty);
        }
        else
        {
            control.ToolTip = PlaceholderText;
            AutomationProperties.SetHelpText(control, PlaceholderText);
        }
    }

    private string ApplyMask(string input) =>
        Mask is { } mask ? new MaskEngine(mask).Apply(input, Placeholder) : input;
}

/// <summary>Factory methods for the Reactor masked text box descriptor.</summary>
public static class MaskedTextBoxDsl
{
    public static MaskedTextBoxElement MaskedTextBox(
        string value,
        Action<string>? onChanged = null,
        string? mask = null,
        string? header = null,
        char placeholder = '_') =>
        new(value, onChanged, mask, header, placeholder);
}
