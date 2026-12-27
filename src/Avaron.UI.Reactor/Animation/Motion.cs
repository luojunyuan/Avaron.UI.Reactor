using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor;

public sealed record Vector3Transition
{
    public TimeSpan Duration { get; init; } = TimeSpan.FromMilliseconds(250);
}

internal sealed record Motion
{
    public Vector3 Scale { get; init; } = Vector3.One;
    public Vector3 Translation { get; init; }
    public Vector3 Center { get; init; }
    public float Rotation { get; init; }
    public AnimationConfig? Animation { get; init; }
    public ElementTransition? Transition { get; init; }
    public TimeSpan? OpacityTime { get; init; }
    public TimeSpan? RotationTime { get; init; }
    public TimeSpan? TranslationTime { get; init; }
    public TimeSpan? ScaleTime { get; init; }

    private sealed class CurveEasing(Curve curve) : IEasingFunction
    {
        public double Ease(double t) => curve switch
        {
            EaseCurve c => Spline(c.Easing == default ? Easing.EaseInOut : c.Easing, t),
            SpringCurve c => Spring(c, t),
            _ => t
        };
        private static double Spline(Easing easing, double t) =>
            new KeySpline(easing.X1, easing.Y1, easing.X2, easing.Y2).GetSplineProgress(t);
        private static double Spring(SpringCurve curve, double t)
        {
            if (t >= 1) return 1;
            var damping = Math.Clamp(curve.DampingRatio, .01, 1);
            var x = 8 * t / damping;
            var w = Math.Sqrt(1 - damping * damping);
            return w < .001 ? 1 - (1 + x) * Math.Exp(-x)
                : 1 - Math.Exp(-damping * x) * (Math.Cos(w * x) + damping / w * Math.Sin(w * x));
        }
    }

    internal void Apply(FrameworkElement control, Motion? previous, bool first, double opacity)
    {
        var scale = new ScaleTransform(Scale.X, Scale.Y, Center.X, Center.Y);
        var rotate = new RotateTransform(Rotation, Center.X, Center.Y);
        var offset = new TranslateTransform(Translation.X, Translation.Y);
        if (previous != null || Scale != Vector3.One || Rotation != 0 || Translation != Vector3.Zero || Transition != null)
            control.RenderTransform = new TransformGroup { Children = { scale, rotate, offset } };

        if (!SystemParameters.ClientAreaAnimation) return;
        if (first)
        {
            if (Transition?.GetEnterTransition() is { } enter) Enter(enter);
            return;
        }

        previous ??= new();
        Animate(AnimateProperty.Scale, ScaleTime, scale, ScaleTransform.ScaleXProperty, previous.Scale.X, Scale.X);
        Animate(AnimateProperty.Scale, ScaleTime, scale, ScaleTransform.ScaleYProperty, previous.Scale.Y, Scale.Y);
        Animate(AnimateProperty.Rotation, RotationTime, rotate, RotateTransform.AngleProperty, previous.Rotation, Rotation);
        Animate(AnimateProperty.Offset, TranslationTime, offset, TranslateTransform.XProperty, previous.Translation.X, Translation.X);
        Animate(AnimateProperty.Offset, TranslationTime, offset, TranslateTransform.YProperty, previous.Translation.Y, Translation.Y);
        Animate(AnimateProperty.CenterPoint, null, rotate, RotateTransform.CenterXProperty, previous.Center.X, Center.X);
        Animate(AnimateProperty.CenterPoint, null, rotate, RotateTransform.CenterYProperty, previous.Center.Y, Center.Y);
        Animate(AnimateProperty.CenterPoint, null, scale, ScaleTransform.CenterXProperty, previous.Center.X, Center.X);
        Animate(AnimateProperty.CenterPoint, null, scale, ScaleTransform.CenterYProperty, previous.Center.Y, Center.Y);
        if ((double)control.GetAnimationBaseValue(UIElement.OpacityProperty) != opacity)
            Animate(AnimateProperty.Opacity, OpacityTime, control, UIElement.OpacityProperty, control.Opacity, opacity);

        void Enter(Transition transition)
        {
            var time = TimeSpan.FromMilliseconds(220);
            switch (transition)
            {
                case CombinedTransition both: Enter(both.First); Enter(both.Second); break;
                case FadeTransition:
                    Animate(AnimateProperty.Opacity, time, control, UIElement.OpacityProperty, 0, opacity); break;
                case ScaleTransition zoom:
                    Animate(AnimateProperty.Scale, time, scale, ScaleTransform.ScaleXProperty, zoom.From, Scale.X);
                    Animate(AnimateProperty.Scale, time, scale, ScaleTransform.ScaleYProperty, zoom.From, Scale.Y); break;
                case SlideTransition slide:
                    var horizontal = slide.Edge is Edge.Left or Edge.Right;
                    var target = horizontal ? Translation.X : Translation.Y;
                    var start = target + (slide.Edge is Edge.Left or Edge.Top ? -32 : 32);
                    Animate(AnimateProperty.Offset, time, offset, horizontal ? TranslateTransform.XProperty : TranslateTransform.YProperty, start, target);
                    break;
            }
        }

        void Animate(AnimateProperty property, TimeSpan? duration, IAnimatable target, DependencyProperty dp, double from, double to)
        {
            if (from == to) return;
            var curve = first ? Transition?.Curve :
                Animation?.Properties.HasFlag(property) == true ? Animation.Curve : null;
            duration = curve switch
            {
                SpringCurve spring => TimeSpan.FromSeconds(Math.Max(.01, spring.Period) * 8 / (2 * Math.PI * Math.Max(.01, spring.DampingRatio))),
                LinearCurve linear => linear.Duration,
                EaseCurve ease => ease.Duration,
                _ => duration
            };
            if (duration == null || duration <= TimeSpan.Zero) return;
            var tween = new DoubleAnimation(from, to, duration.Value) { FillBehavior = FillBehavior.Stop };
            if (curve != null) tween.EasingFunction = new CurveEasing(curve);
            AnimationScope.Track(tween);
            target.BeginAnimation(dp, tween);
        }
    }
}

public abstract partial record Element
{
    internal Motion? Motion
    {
        get
        {
            var animation = AnimationScope.HasScope
                ? AnimationScope.Current is { } curve ? new AnimationConfig(curve) : null
                : AnimationConfig;
            var transition = ElementTransition;
            if (transition is null && ThemeTransitions?.Children?.FirstOrDefault() is { } first)
                transition = new(first);
            if (transition is null && animation is null && ImplicitTransitions is null &&
                Modifiers is { Scale: null, Rotation: null, CenterPoint: null, Translation: null }) return null;
            return new()
            {
                Scale = Modifiers.Scale ?? Vector3.One,
                Center = Modifiers.CenterPoint ?? default,
                Rotation = Modifiers.Rotation ?? 0,
                Translation = Modifiers.Translation ?? default,
                Animation = animation,
                Transition = transition,
                OpacityTime = ImplicitTransitions?.Opacity?.Duration,
                RotationTime = ImplicitTransitions?.Rotation?.Duration,
                TranslationTime = ImplicitTransitions?.Translation?.Duration,
                ScaleTime = ImplicitTransitions?.Scale?.Duration
            };
        }
    }
}

public static partial class ElementExtensions
{
    public static T Scale<T>(this T el, float uniform) where T : Element => el.Scale(new Vector3(uniform, uniform, 1));
    public static T Scale<T>(this T el, Vector3 scale) where T : Element =>
        el with { Modifiers = el.Modifiers with { Scale = scale } };
    public static T Rotation<T>(this T el, float degrees) where T : Element =>
        el with { Modifiers = el.Modifiers with { Rotation = degrees } };
    public static T CenterPoint<T>(this T el, Vector3 center) where T : Element =>
        el with { Modifiers = el.Modifiers with { CenterPoint = center } };
    public static T Translation<T>(this T el, float x, float y, float z) where T : Element =>
        el with { Modifiers = el.Modifiers with { Translation = new(x, y, z) } };
    public static T Animate<T>(this T el, Curve curve, AnimateProperty properties = AnimateProperty.All) where T : Element =>
        el with { AnimationConfig = new(curve, properties) };
    public static T Transition<T>(this T el, Transition transition, Curve? curve = null) where T : Element =>
        el with { ElementTransition = new(transition, curve) };
    public static T OpacityTransition<T>(this T el, TimeSpan? duration = null) where T : Element =>
        el with { ImplicitTransitions = (el.ImplicitTransitions ?? new()) with { Opacity = new() { Duration = duration ?? TimeSpan.FromMilliseconds(250) } } };
    public static T RotationTransition<T>(this T el, TimeSpan? duration = null) where T : Element =>
        el with { ImplicitTransitions = (el.ImplicitTransitions ?? new()) with { Rotation = new() { Duration = duration ?? TimeSpan.FromMilliseconds(250) } } };
    public static T TranslationTransition<T>(this T el, Vector3Transition? transition = null) where T : Element =>
        el with { ImplicitTransitions = (el.ImplicitTransitions ?? new()) with { Translation = transition ?? new() } };
    public static T ScaleTransition<T>(this T el, Vector3Transition? transition = null) where T : Element =>
        el with { ImplicitTransitions = (el.ImplicitTransitions ?? new()) with { Scale = transition ?? new() } };
}
