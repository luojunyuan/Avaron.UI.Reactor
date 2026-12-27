using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor.Layout;

namespace Avaron.UI.Reactor;

/// <summary>
/// A Yoga-backed flex container.  WPF children are reconciled normally and
/// the native <see cref="FlexPanel"/> performs the actual layout.
/// </summary>
public sealed record FlexElement(Element[] Items) : WpfElement
{
    public FlexDirection Direction { get; init; } = FlexDirection.Row;
    public FlexJustify JustifyContent { get; init; } = FlexJustify.FlexStart;
    public FlexAlign AlignItems { get; init; } = FlexAlign.Stretch;
    public FlexAlign AlignContent { get; init; } = FlexAlign.FlexStart;
    public FlexWrap Wrap { get; init; } = FlexWrap.NoWrap;
    public double ColumnGap { get; init; }
    public double RowGap { get; init; }
    public Thickness FlexPadding { get; init; }

    public override IReadOnlyList<Element> Children => Items;

    internal override FrameworkElement Create() => new FlexPanel();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var panel = (FlexPanel)control;
        panel.Direction = Direction;
        panel.JustifyContent = JustifyContent;
        panel.AlignItems = AlignItems;
        panel.AlignContent = AlignContent;
        panel.Wrap = Wrap;
        panel.ColumnGap = Math.Max(0, ColumnGap);
        panel.RowGap = Math.Max(0, RowGap);
        panel.FlexPadding = FlexPadding;
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        if (control is not FlexPanel panel)
            return;

        // Flex attached values are stored on the immutable element descriptor,
        // then copied to the native child after reconciliation.  This mirrors
        // WPF's attached-property model and lets Yoga consume the values on its
        // next measure pass.
        foreach (UIElement child in panel.Children)
        {
            var mounted = panel.Children.IndexOf(child);
            if (mounted < 0 || mounted >= Items.Length)
                continue;

            var attached = CollectionAttached.GetFlex(Items[mounted]);
            FlexPanel.SetGrow(child, attached?.Grow ?? 0);
            FlexPanel.SetShrink(child, attached?.Shrink ?? 1);
            FlexPanel.SetBasis(child, attached?.Basis ?? double.NaN);
            FlexPanel.SetMinWidth(child, attached?.MinWidth ?? double.NaN);
            FlexPanel.SetMinHeight(child, attached?.MinHeight ?? double.NaN);
            FlexPanel.SetAlignSelf(child, attached?.AlignSelf ?? FlexAlign.Auto);
            FlexPanel.SetPosition(child, attached?.Position ?? FlexPositionType.Relative);
            FlexPanel.SetLeft(child, attached?.Left ?? double.NaN);
            FlexPanel.SetTop(child, attached?.Top ?? double.NaN);
            FlexPanel.SetRight(child, attached?.Right ?? double.NaN);
            FlexPanel.SetBottom(child, attached?.Bottom ?? double.NaN);
        }
    }
}

/// <summary>Values represented by the <see cref="ElementExtensions.Flex"/> modifier.</summary>
public sealed record FlexAttached(
    double Grow = 0,
    double Shrink = 1,
    double? Basis = null,
    double? MinWidth = null,
    double? MinHeight = null,
    FlexAlign? AlignSelf = null,
    FlexPositionType Position = FlexPositionType.Relative,
    double? Left = null,
    double? Top = null,
    double? Right = null,
    double? Bottom = null);

/// <summary>Values represented by the WrapGrid row/column span modifiers.</summary>
public sealed record WrapGridAttached(int RowSpan = 1, int ColumnSpan = 1);

internal static class CollectionAttached
{
    private sealed class FlexBox(FlexAttached value) { public FlexAttached Value { get; } = value; }
    private sealed class WrapGridBox(WrapGridAttached value) { public WrapGridAttached Value { get; } = value; }

    private static readonly ConditionalWeakTable<Element, FlexBox> s_flex = new();
    private static readonly ConditionalWeakTable<Element, WrapGridBox> s_wrapGrid = new();

    public static Element SetFlex(Element element, FlexAttached value)
    {
        var copy = element;
        s_flex.Remove(copy);
        s_flex.Add(copy, new FlexBox(value));
        return copy;
    }

    public static FlexAttached? GetFlex(Element element) =>
        s_flex.TryGetValue(element, out var box) ? box.Value : null;

    public static Element SetWrapGrid(Element element, WrapGridAttached value)
    {
        var copy = element;
        s_wrapGrid.Remove(copy);
        s_wrapGrid.Add(copy, new WrapGridBox(value));
        return copy;
    }

    public static WrapGridAttached? GetWrapGrid(Element element) =>
        s_wrapGrid.TryGetValue(element, out var box) ? box.Value : null;
}

/// <summary>Flex and WrapGrid child modifiers used by the WPF collection panels.</summary>
public static partial class ElementExtensions
{
    public static T Flex<T>(this T element,
        double grow = 0,
        double shrink = 1,
        double? basis = null,
        double? minWidth = null,
        double? minHeight = null,
        FlexAlign? alignSelf = null,
        FlexPositionType position = FlexPositionType.Relative,
        double? left = null,
        double? top = null,
        double? right = null,
        double? bottom = null)
        where T : Element
    {
        if (grow < 0 || double.IsNaN(grow) || double.IsInfinity(grow))
            throw new ArgumentOutOfRangeException(nameof(grow));
        if (shrink < 0 || double.IsNaN(shrink) || double.IsInfinity(shrink))
            throw new ArgumentOutOfRangeException(nameof(shrink));
        if (minWidth is { } width && (width < 0 || double.IsNaN(width) || double.IsInfinity(width)))
            throw new ArgumentOutOfRangeException(nameof(minWidth));
        if (minHeight is { } height && (height < 0 || double.IsNaN(height) || double.IsInfinity(height)))
            throw new ArgumentOutOfRangeException(nameof(minHeight));

        var value = new FlexAttached(grow, shrink, basis, minWidth, minHeight,
            alignSelf, position, left, top, right, bottom);
        return (T)CollectionAttached.SetFlex(element, value);
    }

    public static T WrapGridColumnSpan<T>(this T element, int columnSpan) where T : Element
    {
        if (columnSpan < 1) throw new ArgumentOutOfRangeException(nameof(columnSpan));
        var current = CollectionAttached.GetWrapGrid(element);
        return (T)CollectionAttached.SetWrapGrid(element,
            new WrapGridAttached(current?.RowSpan ?? 1, columnSpan));
    }

    public static T WrapGridRowSpan<T>(this T element, int rowSpan) where T : Element
    {
        if (rowSpan < 1) throw new ArgumentOutOfRangeException(nameof(rowSpan));
        var current = CollectionAttached.GetWrapGrid(element);
        return (T)CollectionAttached.SetWrapGrid(element,
            new WrapGridAttached(rowSpan, current?.ColumnSpan ?? 1));
    }
}
