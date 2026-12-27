using System.Runtime.CompilerServices;
using System.Windows.Controls;

namespace Avaron.UI.Reactor;

/// <summary>Applies optional preview input formatting to a mounted WPF TextBox.</summary>
internal static class TextInputFormattingRuntime
{
    private sealed class State
    {
        public FormatterPipeline? Pipeline;
        public MaskEngine? Mask;
        public char Placeholder = '_';
        public bool Applying;
    }

    private static readonly ConditionalWeakTable<TextBox, State> States = new();

    internal static void Apply(TextBox control, TextBoxElement element, TextBoxElement? previous)
    {
        var state = States.GetValue(control, static _ => new State());
        state.Pipeline = element.FormatterPipeline;
        state.Mask = element.MaskEngine;
        state.Placeholder = element.MaskPlaceholder;

        // An omitted value is uncontrolled. Formatting still runs for edits,
        // while the user's current text remains untouched during reconciliation.
        if (!element.Value.HasValue)
            return;

        var value = element.Value.GetValueOrDefault() ?? string.Empty;
        var result = Format(state, value, control.CaretIndex);
        SetText(control, result.Output, result.CursorPos, state);
    }

    /// <summary>
    /// Handles a native TextChanged event. The return value is false only for a
    /// re-entrant event caused by this formatter writing the normalized text.
    /// </summary>
    internal static bool TryHandleUserTextChanged(TextBox control, out string value)
    {
        if (!States.TryGetValue(control, out var state))
        {
            value = control.Text;
            return true;
        }
        if (state.Applying)
        {
            value = string.Empty;
            return false;
        }

        var result = Format(state, control.Text, control.CaretIndex);
        SetText(control, result.Output, result.CursorPos, state);
        value = Parse(state, result.Output);
        return true;
    }

    internal static void Commit(TextBox control)
    {
        if (!States.TryGetValue(control, out var state) || state.Applying)
            return;
        var result = Format(state, control.Text, control.Text.Length);
        SetText(control, result.Output, result.CursorPos, state);
    }

    internal static void Clear(TextBox control) => States.Remove(control);

    private static FormatResult Format(State state, string input, int cursor)
    {
        var output = input;
        var cursorPos = Math.Clamp(cursor, 0, output.Length);
        if (state.Mask is { } mask)
        {
            output = mask.Apply(output, state.Placeholder);
            cursorPos = Math.Min(output.Length, cursorPos);
        }
        if (state.Pipeline is { } pipeline)
        {
            var result = pipeline.Format(output, cursorPos);
            output = result.Output;
            cursorPos = result.CursorPos;
        }
        return new FormatResult(output, Math.Clamp(cursorPos, 0, output.Length));
    }

    private static string Parse(State state, string formatted)
    {
        var output = state.Pipeline?.Parse(formatted) ?? formatted;
        return state.Mask?.GetRawValue(output, state.Placeholder) ?? output;
    }

    private static void SetText(TextBox control, string text, int cursor, State state)
    {
        if (StringComparer.Ordinal.Equals(control.Text, text))
        {
            // Writing the current caret again collapses a WPF selection and
            // raises SelectionChanged during Loaded and ordinary redraws.
            var desired = Math.Clamp(cursor, 0, text.Length);
            if (control.CaretIndex != desired && control.SelectionLength == 0)
                control.CaretIndex = desired;
            return;
        }

        state.Applying = true;
        try
        {
            control.Text = text;
            control.CaretIndex = Math.Clamp(cursor, 0, text.Length);
        }
        finally
        {
            state.Applying = false;
        }
    }
}
