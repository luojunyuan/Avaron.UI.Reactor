using System.Diagnostics.CodeAnalysis;
using Avaron.UI.Reactor.Data;

namespace Avaron.UI.Reactor.Controls;

/// <summary>Convenience column builders with WPF friendly editors.</summary>
public static class TypedColumns
{
    private static ColumnBuilder<T> Base<T>(string name, Func<T, object?> accessor, string? displayName, double? width, PinPosition pin) =>
        Avaron.UI.Reactor.Factories.Column(name, accessor, editable: true, displayName, width: width, pin: pin);

    public static ColumnBuilder<T> NumberColumn<T>(string name, Func<T, object?> accessor, double? min = null, double? max = null, double smallChange = 1, string? displayName = null, string? format = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> CheckBoxColumn<T>(string name, Func<T, object?> accessor, string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> ToggleSwitchColumn<T>(string name, Func<T, object?> accessor, string? onContent = null, string? offContent = null, string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> DateColumn<T>(string name, Func<T, object?> accessor, string format = "d", string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> TimeColumn<T>(string name, Func<T, object?> accessor, string format = "t", string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> ComboBoxColumn<T, TValue>(string name, Func<T, object?> accessor, IReadOnlyList<TValue> choices, string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> HyperlinkColumn<T>(string name, Func<T, object?> accessor, string? displayTextFormat = null, string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);

    public static ColumnBuilder<T> ColorColumn<T>(string name, Func<T, object?> accessor, string? displayName = null, double? width = null, PinPosition pin = PinPosition.None)
        => Base(name, accessor, displayName, width, pin);
}
