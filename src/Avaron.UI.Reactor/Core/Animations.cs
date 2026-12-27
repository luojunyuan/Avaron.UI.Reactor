using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor.Core;

public enum AnimationKind { None, Default, Spring, EaseIn, EaseOut, EaseInOut }

public static class Animations
{
    public static void Animate(AnimationKind kind, Action action) =>
        AnimationScope.WithAnimation(Resolve(kind), action);

    public static T Animate<T>(AnimationKind kind, Func<T> func)
    {
        ArgumentNullException.ThrowIfNull(func);
        T value = default!;
        Animate(kind, () => { value = func(); });
        return value;
    }

    private static Curve? Resolve(AnimationKind kind) => kind switch
    {
        AnimationKind.None => null,
        AnimationKind.Spring => Curve.Spring(),
        AnimationKind.EaseIn => Curve.Ease(250, Easing.EaseIn),
        AnimationKind.EaseOut => Curve.Ease(250, Easing.EaseOut),
        _ => Curve.Ease(250, Easing.EaseInOut)
    };
}
