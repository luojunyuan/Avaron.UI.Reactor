using System.Windows;
using System.Windows.Controls;

namespace Avaron.UI.Reactor.Controls;

/// <summary>A repeatable WPF panel configuration. No panel instance is shared between hosts.</summary>
public abstract record Layout
{
    internal static readonly Layout Default = new StackLayout();
    public abstract void Apply(ItemsRepeater repeater);
}

public sealed record StackLayout : Layout
{
    public Orientation Orientation { get; init; } = Orientation.Vertical;
    public double Spacing { get; init; }

    public override void Apply(ItemsRepeater repeater)
    {
        if (!double.IsFinite(Spacing) || Spacing < 0) throw new ArgumentOutOfRangeException(nameof(Spacing));
        LazyStackElementBase.UpdateItemsPanel(repeater, Orientation, Spacing);
        if (Spacing == 0)
        {
            repeater.ClearValue(ItemsControl.ItemContainerStyleProperty);
            return;
        }
        var margin = Orientation == Orientation.Vertical ? new Thickness(0, 0, 0, Spacing) : new Thickness(0, 0, Spacing, 0);
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, margin));
        repeater.ItemContainerStyle = style;
    }
}
