using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor.Animation;

/// <summary>Creates and runs animation clocks on a single WPF dispatcher.</summary>
public sealed class Compositor : DispatcherObject
{
    public CompositionEasingFunction CreateLinearEasingFunction() => new(new PowerEase { Power = 1 });
    public CompositionEasingFunction CreateCubicBezierEasingFunction(Point controlPoint1, Point controlPoint2) =>
        new(new Spline(new KeySpline(controlPoint1, controlPoint2)));

    private sealed class Spline(KeySpline curve) : IEasingFunction
    {
        public double Ease(double normalizedTime) => curve.GetSplineProgress(normalizedTime);
    }

    public void Animate(UIElement element, DependencyProperty property, AnimationTimeline? animation)
    {
        VerifyAccess();
        element.VerifyAccess();
        element.BeginAnimation(property, animation);
    }
}

public static class CompositorProvider
{
    [ThreadStatic] private static Compositor? _current;
    public static Compositor? Current
    {
        get => _current;
        set
        {
            value?.VerifyAccess();
            _current = value;
        }
    }

    public static Compositor EnsureCompositor(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.VerifyAccess();
        return _current ??= new Compositor();
    }
}
