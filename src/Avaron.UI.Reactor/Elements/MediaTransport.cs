using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Keep the native MediaElement as the target of references and Set callbacks.</summary>
internal sealed class MediaTransport : Adorner
{
    private static readonly DependencyProperty ActiveProperty =
        DependencyProperty.RegisterAttached("Active", typeof(MediaTransport), typeof(MediaTransport));
    private readonly StackPanel _controls = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom
    };

    private readonly AdornerLayer _layer;

    private MediaTransport(MediaElement player, AdornerLayer layer) : base(player)
    {
        _layer = layer;
        AddVisualChild(_controls);
        AddButton("▶", "Play", player.Play);
        AddButton("Ⅱ", "Pause", player.Pause);
        AddButton("■", "Stop", player.Stop);
    }

    private void AddButton(string glyph, string label, Action execute)
    {
        var button = new Button { Content = glyph, ToolTip = label, MinWidth = 32, MinHeight = 26 };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => execute();
        _controls.Children.Add(button);
    }

    internal static void SetEnabled(MediaElement player, bool enabled)
    {
        player.Loaded -= OnLoaded;
        player.Unloaded -= OnUnloaded;
        if (enabled)
        {
            player.Loaded += OnLoaded;
            player.Unloaded += OnUnloaded;
            if (player.IsLoaded) Attach(player);
        }
        else Detach(player);
    }

    private static void OnLoaded(object sender, RoutedEventArgs args) => Attach((MediaElement)sender);
    private static void OnUnloaded(object sender, RoutedEventArgs args) => Detach((MediaElement)sender);

    private static void Attach(MediaElement player)
    {
        if (player.GetValue(ActiveProperty) is not null ||
            AdornerLayer.GetAdornerLayer(player) is not { } layer) return;
        var controls = new MediaTransport(player, layer);
        player.SetValue(ActiveProperty, controls);
        layer.Add(controls);
    }

    private static void Detach(MediaElement player)
    {
        if (player.GetValue(ActiveProperty) is not MediaTransport controls) return;
        controls._layer.Remove(controls);
        player.ClearValue(ActiveProperty);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => index == 0
        ? _controls : throw new ArgumentOutOfRangeException(nameof(index));
    protected override Size MeasureOverride(Size constraint)
    {
        _controls.Measure(constraint);
        return AdornedElement.RenderSize;
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        _controls.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
