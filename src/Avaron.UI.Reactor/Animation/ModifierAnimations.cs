using System.Numerics;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Controls;

namespace Avaron.UI.Reactor.Animation;

/// <summary>A visual state payload used by InteractionStates.</summary>
public sealed record InteractionStateValues(
    float? Opacity = null,
    float? Scale = null,
    Vector3? ScaleV = null,
    Vector3? Translation = null,
    float? Rotation = null,
    Brush? Background = null,
    Brush? Foreground = null,
    Brush? BorderBrush = null);

public sealed record InteractionStatesConfig(
    InteractionStateValues? PointerOver = null,
    InteractionStateValues? Pressed = null,
    InteractionStateValues? Focused = null,
    Curve? Curve = null);

public sealed class InteractionStatesBuilder
{
    private InteractionStateValues? _pointerOver;
    private InteractionStateValues? _pressed;
    private InteractionStateValues? _focused;

    public InteractionStatesBuilder PointerOver(float? opacity = null, float? scale = null,
        Vector3? scaleV = null, Vector3? translation = null, float? rotation = null,
        Brush? background = null, Brush? foreground = null, Brush? borderBrush = null)
    {
        _pointerOver = new(opacity, scale, scaleV, translation, rotation, background, foreground, borderBrush);
        return this;
    }

    public InteractionStatesBuilder Pressed(float? opacity = null, float? scale = null,
        Vector3? scaleV = null, Vector3? translation = null, float? rotation = null,
        Brush? background = null, Brush? foreground = null, Brush? borderBrush = null)
    {
        _pressed = new(opacity, scale, scaleV, translation, rotation, background, foreground, borderBrush);
        return this;
    }

    public InteractionStatesBuilder Focused(float? opacity = null, float? scale = null,
        Vector3? scaleV = null, Vector3? translation = null, float? rotation = null,
        Brush? background = null, Brush? foreground = null, Brush? borderBrush = null)
    {
        _focused = new(opacity, scale, scaleV, translation, rotation, background, foreground, borderBrush);
        return this;
    }

    internal InteractionStatesConfig Build() => new(_pointerOver, _pressed, _focused);
}

public sealed record KeyframeDef(float Progress)
{
    public float? Opacity { get; init; }
    public Vector3? Scale { get; init; }
    public Vector3? Translation { get; init; }
    public float? Rotation { get; init; }
    public Easing? Easing { get; init; }
}

public record KeyframeAnimationDef
{
    public TimeSpan Duration { get; init; } = TimeSpan.FromMilliseconds(300);
    public bool Loop { get; init; }
    public KeyframeDef[] Keyframes { get; init; } = [];

    public virtual bool Equals(KeyframeAnimationDef? other) =>
        ReferenceEquals(this, other) ||
        (other is not null && EqualityContract == other.EqualityContract &&
         Duration == other.Duration && Loop == other.Loop &&
         Keyframes.SequenceEqual(other.Keyframes));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(EqualityContract);
        hash.Add(Duration);
        hash.Add(Loop);
        foreach (var keyframe in Keyframes)
            hash.Add(keyframe);
        return hash.ToHashCode();
    }
}

public sealed record KeyframeEntry(string Name, object? Trigger, KeyframeAnimationDef Definition);

public sealed class KeyframeBuilder
{
    private readonly List<KeyframeDef> _keyframes = [];
    private TimeSpan _duration = TimeSpan.FromMilliseconds(300);
    private bool _loop;

    public KeyframeBuilder At(float progress, float? opacity = null, Vector3? scale = null,
        Vector3? translation = null, float? rotation = null, Easing? easing = null)
    {
        if (progress < 0f || progress > 1f)
            throw new ArgumentOutOfRangeException(nameof(progress), progress,
                "Progress must be between 0.0 and 1.0.");

        _keyframes.Add(new KeyframeDef(progress)
        {
            Opacity = opacity,
            Scale = scale,
            Translation = translation,
            Rotation = rotation,
            Easing = easing
        });
        return this;
    }

    public KeyframeBuilder Duration(int ms)
    {
        _duration = TimeSpan.FromMilliseconds(ms);
        return this;
    }

    public KeyframeBuilder Loop()
    {
        _loop = true;
        return this;
    }

    public KeyframeAnimationDef Build() => new() { Keyframes = [.. _keyframes], Duration = _duration, Loop = _loop };
}

public sealed class ScrollAnimationBuilder
{
    private readonly List<ScrollExpression> _expressions = [];

    public ScrollAnimationBuilder Parallax(float factor)
    {
        _expressions.Add(new ScrollExpression(
            "Offset.Y",
            FormattableString.Invariant($"scroll.Translation.Y * {factor}f")));
        return this;
    }

    public ScrollAnimationBuilder FadeIn(float startOffset, float endOffset)
    {
        var expression = FormattableString.Invariant(
            $"Clamp((scroll.Translation.Y * -1 - {startOffset}f) / ({endOffset}f - {startOffset}f), 0, 1)");
        _expressions.Add(new ScrollExpression("Opacity", expression));
        return this;
    }

    public ScrollAnimationBuilder FadeOut(float startOffset, float endOffset)
    {
        var expression = FormattableString.Invariant(
            $"Clamp(1.0 - (scroll.Translation.Y * -1 - {startOffset}f) / ({endOffset}f - {startOffset}f), 0, 1)");
        _expressions.Add(new ScrollExpression("Opacity", expression));
        return this;
    }

    public ScrollAnimationBuilder ScaleRange(float scrollStart, float scrollEnd, float from, float to)
    {
        var progress = FormattableString.Invariant(
            $"Clamp((scroll.Translation.Y * -1 - {scrollStart}f) / ({scrollEnd}f - {scrollStart}f), 0, 1)");
        var x = FormattableString.Invariant($"Lerp({from}f, {to}f, {progress})");
        var expression = $"Vector3({x}, {x}, 1)";
        _expressions.Add(new ScrollExpression("Scale", expression));
        return this;
    }

    public ScrollAnimationBuilder Expression(string property, string expression)
    {
        ArgumentException.ThrowIfNullOrEmpty(property);
        ArgumentNullException.ThrowIfNull(expression);
        _expressions.Add(new ScrollExpression(property, expression));
        return this;
    }

    public ScrollExpression[] Build() => _expressions.ToArray();
}

/// <summary>A single scroll-linked expression animation binding.</summary>
public record ScrollExpression(string Property, string Expression);

/// <summary>Configuration for scroll-linked expression animations.</summary>
public record ScrollAnimationConfig(ScrollViewer ScrollViewer, ScrollExpression[] Expressions)
{
    public virtual bool Equals(ScrollAnimationConfig? other) =>
        ReferenceEquals(this, other) ||
        (other is not null && EqualityContract == other.EqualityContract &&
         ReferenceEquals(ScrollViewer, other.ScrollViewer) &&
         Expressions.SequenceEqual(other.Expressions));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(EqualityContract);
        hash.Add(ScrollViewer is null ? 0 : RuntimeHelpers.GetHashCode(ScrollViewer));
        foreach (var expression in Expressions) hash.Add(expression);
        return hash.ToHashCode();
    }
}

public sealed record StaggerConfig(TimeSpan Delay, Curve? Curve = null);
