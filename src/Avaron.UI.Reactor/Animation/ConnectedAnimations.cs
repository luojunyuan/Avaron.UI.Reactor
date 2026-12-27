using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Avaron.UI.Reactor;

public sealed partial class Reconciler
{
    private readonly Dictionary<string, Point> _origins = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FrameworkElement> _destinations = new(StringComparer.Ordinal);
    private readonly Dictionary<FrameworkElement, Action> _activeMoves = [];

    private void PrepareMove(FrameworkElement control, Element element)
    {
        if (_activeMoves.Remove(control, out var restore)) restore();
        if (element.ConnectedAnimationKey is not { Length: > 0 } key) return;
        if (_destinations.GetValueOrDefault(key) == control) _destinations.Remove(key);
        if (control.IsVisible && PresentationSource.FromVisual(control) is not null)
            _origins[key] = control.PointToScreen(default);
    }

    private void QueueMove(FrameworkElement control, Element element)
    {
        if (element.ConnectedAnimationKey is { Length: > 0 } key)
            _destinations[key] = control;
    }

    /// <summary>Pair unmounted and newly mounted elements with the same key for this pass.</summary>
    public void FlushConnectedAnimations()
    {
        if (SystemParameters.ClientAreaAnimation)
        {
            foreach (var (key, control) in _destinations)
            {
                if (!_origins.TryGetValue(key, out var origin)) continue;
                // Wait for the parent to arrange its new child before converting screen coordinates.
                var operation = control.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    _activeMoves.Remove(control);
                    if (!_disposed && control.IsVisible && PresentationSource.FromVisual(control) is not null)
                        StartMove(control, origin);
                }));
                _activeMoves[control] = () => operation.Abort();
            }
        }
        _destinations.Clear();
        _origins.Clear();
    }

    private void StartMove(FrameworkElement target, Point origin)
    {
        if (VisualTreeHelper.GetParent(target) is not FrameworkElement parent ||
            System.Windows.Data.BindingOperations.IsDataBound(target, UIElement.RenderTransformProperty)) return;
        var delta = parent.PointFromScreen(origin) - target.TranslatePoint(default, parent);
        if (!double.IsFinite(delta.X) || !double.IsFinite(delta.Y) || delta.LengthSquared < .01) return;

        var original = target.RenderTransform;
        var move = new TranslateTransform();
        var group = new TransformGroup();
        if (original is not null) group.Children.Add(original);
        group.Children.Add(move);
        target.SetCurrentValue(UIElement.RenderTransformProperty, group);
        void Restore()
        {
            if (ReferenceEquals(target.RenderTransform, group))
                target.SetCurrentValue(UIElement.RenderTransformProperty, original);
        }
        _activeMoves[target] = Restore;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(250);
        var x = new DoubleAnimation(delta.X, 0, duration) { EasingFunction = easing };
        var y = new DoubleAnimation(delta.Y, 0, duration) { EasingFunction = easing };
        y.Completed += (_, _) =>
        {
            if (_activeMoves.TryGetValue(target, out var current) && current == Restore)
            {
                _activeMoves.Remove(target);
                Restore();
            }
        };
        move.BeginAnimation(TranslateTransform.XProperty, x);
        move.BeginAnimation(TranslateTransform.YProperty, y);
    }

    private void ClearMoves()
    {
        foreach (var restore in _activeMoves.Values.ToArray()) restore();
        _activeMoves.Clear();
        _destinations.Clear();
        _origins.Clear();
    }
}
