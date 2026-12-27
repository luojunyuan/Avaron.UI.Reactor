using System.Numerics;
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

public sealed record KeyframeDef(
    float Progress,
    float? Opacity = null,
    Vector3? Scale = null,
    Vector3? Translation = null,
    float? Rotation = null,
    Easing? Easing = null);

public sealed record KeyframeAnimationDef
{
    public KeyframeDef[] Keyframes { get; init; } = [];
    public int DurationMs { get; init; } = 300;
    public bool IsLooping { get; init; }
}

public sealed record KeyframeEntry(string Name, object? Trigger, KeyframeAnimationDef Definition);

public sealed class KeyframeBuilder
{
    private readonly List<KeyframeDef> _keyframes = [];
    private int _durationMs = 300;
    private bool _loop;

    public KeyframeBuilder At(float progress, float? opacity = null, Vector3? scale = null,
        Vector3? translation = null, float? rotation = null, Easing? easing = null)
    {
        _keyframes.Add(new(progress, opacity, scale, translation, rotation, easing));
        return this;
    }

    public KeyframeBuilder Duration(int ms)
    {
        _durationMs = Math.Max(0, ms);
        return this;
    }

    public KeyframeBuilder Loop()
    {
        _loop = true;
        return this;
    }

    public KeyframeAnimationDef Build() => new() { Keyframes = [.. _keyframes], DurationMs = _durationMs, IsLooping = _loop };
}

public sealed class ScrollAnimationBuilder
{
    private readonly List<string> _expressions = [];

    public ScrollAnimationBuilder Parallax(float factor)
    {
        _expressions.Add($"parallax:{factor:R}");
        return this;
    }

    public ScrollAnimationBuilder FadeIn(float startOffset, float endOffset)
    {
        _expressions.Add($"fadeIn:{startOffset:R}:{endOffset:R}");
        return this;
    }

    public ScrollAnimationBuilder FadeOut(float startOffset, float endOffset)
    {
        _expressions.Add($"fadeOut:{startOffset:R}:{endOffset:R}");
        return this;
    }

    public ScrollAnimationBuilder ScaleRange(float scrollStart, float scrollEnd, float from, float to)
    {
        _expressions.Add($"scale:{scrollStart:R}:{scrollEnd:R}:{from:R}:{to:R}");
        return this;
    }

    public ScrollAnimationBuilder Expression(string property, string expression)
    {
        ArgumentException.ThrowIfNullOrEmpty(property);
        ArgumentNullException.ThrowIfNull(expression);
        _expressions.Add($"{property}={expression}");
        return this;
    }

    internal IReadOnlyList<string> Build() => [.. _expressions];
}

public sealed record ScrollAnimationConfig(
    ScrollViewer ScrollViewer,
    IReadOnlyList<string> Expressions);

public sealed record StaggerConfig(TimeSpan Delay, Curve? Curve = null);
