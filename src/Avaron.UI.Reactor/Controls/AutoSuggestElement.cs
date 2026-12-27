using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor;

/// <summary>
/// Typed auto-suggest descriptor. WPF uses an editable ComboBox while retaining
/// the preview.19 selected-value and async search contract.
/// </summary>
public sealed record AutoSuggestElement<T>(
    T Selected,
    Action<T>? OnSelected = null,
    Func<string, CancellationToken, Task<IReadOnlyList<T>>>? Search = null,
    Func<T, string>? DisplayText = null,
    string? PlaceholderText = null) : WpfControlElement<ComboBox>
{
    public int DebounceMs { get; init; } = 300;
    public Func<T, Element>? Template { get; init; }
    public IReadOnlyList<T> Suggestions { get; init; } = [];

    public override IReadOnlyList<Element> Children => Suggestions.Select(item =>
        Template?.Invoke(item) ?? new TextBlockElement(DisplayText?.Invoke(item) ?? (item is null ? string.Empty : item.ToString() ?? string.Empty))).ToArray();

    private protected override void AttachEvents(ComboBox control, WpfControlState state)
    {
        SelectionChangedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not AutoSuggestElement<T> element || control.SelectedItem is null)
                return;
            if (control.SelectedItem is T selected)
                element.OnSelected?.Invoke(selected);
        };
        control.SelectionChanged += changed;
        state.AddDetach(() => control.SelectionChanged -= changed);
    }

    private protected override void PatchControl(ComboBox control, Element? previous, WpfControlState state)
    {
        Set(control.IsEditable, true, value => control.IsEditable = value);
        if (PlaceholderText is { } placeholder)
        {
            control.ToolTip = placeholder;
            System.Windows.Automation.AutomationProperties.SetHelpText(control, placeholder);
        }
        if (control.SelectedItem is not T || !EqualityComparer<T>.Default.Equals(control.SelectedItem is T current ? current : default!, Selected))
            control.SelectedItem = Selected;
    }
}

public static class AutoSuggestDsl
{
    public static AutoSuggestElement<T> AutoSuggest<T>(
        T selected,
        Action<T>? onSelected = null,
        Func<string, CancellationToken, Task<IReadOnlyList<T>>>? search = null,
        Func<T, string>? displayText = null,
        string? placeholderText = null,
        int debounceMs = 300,
        Func<T, Element>? template = null) =>
        new(selected, onSelected, search, displayText, placeholderText)
        {
            DebounceMs = debounceMs,
            Template = template,
        };
}

public static partial class ElementExtensions
{
    public static AutoSuggestElement<T> PlaceholderText<T>(this AutoSuggestElement<T> element, string text) =>
        element with { PlaceholderText = text };
}
