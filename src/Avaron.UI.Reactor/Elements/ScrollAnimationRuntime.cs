using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using Avaron.UI.Reactor.Animation;

namespace Avaron.UI.Reactor;

/// <summary>
/// WPF implementation of the scroll-linked animation surface.  WinUI uses
/// compositor expression animations; WPF has no equivalent property set, so
/// the same expressions are evaluated whenever the source ScrollViewer raises
/// ScrollChanged and projected onto the target's opacity and transform.
/// </summary>
internal static class ScrollAnimationRuntime
{
    private sealed class State
    {
        public required ScrollAnimationConfig Config;
        public required ScrollChangedEventHandler Handler;
        public Transform? BaseTransform;
        public Transform? AppliedTransform;
        public double BaseOpacity;
        public bool BaseOpacityCaptured;
        public bool BaseTransformCaptured;
    }

    private static readonly ConditionalWeakTable<FrameworkElement, State> States = new();

    internal static void Apply(FrameworkElement target, ScrollAnimationConfig? oldConfig,
        ScrollAnimationConfig? newConfig)
    {
        if (States.TryGetValue(target, out var old))
        {
            Detach(target, old);
            States.Remove(target);
        }

        if (newConfig is null || newConfig.ScrollViewer is null || newConfig.Expressions is null)
            return;

        var state = new State
        {
            Config = newConfig,
            Handler = (_, _) => Update(target),
        };
        state.BaseOpacity = target.Opacity;
        state.BaseOpacityCaptured = true;
        state.BaseTransform = target.RenderTransform;
        state.BaseTransformCaptured = true;
        States.Add(target, state);
        newConfig.ScrollViewer.ScrollChanged += state.Handler;
        Update(target);
    }

    internal static void Refresh(FrameworkElement target, Element element)
    {
        if (!States.TryGetValue(target, out var state)) return;

        // Local modifier values are applied after the attached property callback.
        // Capture the declared opacity before projecting the current scroll value
        // so a re-render does not turn the animated value into the new base value.
        if (element.LocalValues.TryGetValue(UIElement.OpacityProperty, out var localOpacity) &&
            localOpacity is double declaredOpacity)
        {
            state.BaseOpacity = declaredOpacity;
            state.BaseOpacityCaptured = true;
        }
        else if (!state.BaseOpacityCaptured)
        {
            state.BaseOpacity = target.Opacity;
            state.BaseOpacityCaptured = true;
        }

        // Motion and native setters run between BeforePatch and AfterLocalValues.
        // If they replaced our transform, retain that value as the next base.
        if (!ReferenceEquals(target.RenderTransform, state.AppliedTransform))
        {
            state.BaseTransform = target.RenderTransform;
            state.BaseTransformCaptured = true;
        }
        Update(target);
    }

    internal static void Clear(FrameworkElement target)
    {
        if (!States.TryGetValue(target, out var state)) return;
        Detach(target, state);
        States.Remove(target);
    }

    private static void Detach(FrameworkElement target, State state)
    {
        state.Config.ScrollViewer?.ScrollChanged -= state.Handler;
        target.Opacity = state.BaseOpacityCaptured ? state.BaseOpacity : 1;
        if (ReferenceEquals(target.RenderTransform, state.AppliedTransform))
            target.RenderTransform = state.BaseTransform;
    }

    private static void Update(FrameworkElement target)
    {
        if (!States.TryGetValue(target, out var state)) return;
        var viewer = state.Config.ScrollViewer;
        var offsetX = viewer.HorizontalOffset;
        var offsetY = viewer.VerticalOffset;
        double? translationX = null;
        double? translationY = null;
        double? scaleX = null;
        double? scaleY = null;
        double? opacity = null;

        foreach (var expression in state.Config.Expressions)
        {
            if (expression is null || string.IsNullOrWhiteSpace(expression.Property)) continue;
            if (expression.Property.Equals("Opacity", StringComparison.OrdinalIgnoreCase))
            {
                if (TryEvaluateScalar(expression.Expression, offsetX, offsetY, out var value))
                    opacity = Math.Clamp(value, 0, 1);
                continue;
            }

            if (expression.Property.Equals("Offset.Y", StringComparison.OrdinalIgnoreCase) ||
                expression.Property.Equals("Translation.Y", StringComparison.OrdinalIgnoreCase))
            {
                if (TryEvaluateScalar(expression.Expression, offsetX, offsetY, out var value))
                    translationY = value;
                continue;
            }

            if (expression.Property.Equals("Offset.X", StringComparison.OrdinalIgnoreCase) ||
                expression.Property.Equals("Translation.X", StringComparison.OrdinalIgnoreCase))
            {
                if (TryEvaluateScalar(expression.Expression, offsetX, offsetY, out var value))
                    translationX = value;
                continue;
            }

            if (expression.Property.Equals("Scale", StringComparison.OrdinalIgnoreCase))
            {
                if (TryEvaluateVector(expression.Expression, offsetX, offsetY, out var vectorX, out var vectorY))
                {
                    scaleX = vectorX;
                    scaleY = vectorY;
                }
                else if (TryEvaluateScalar(expression.Expression, offsetX, offsetY, out var value))
                {
                    scaleX = scaleY = value;
                }
            }
        }

        if (opacity is { } nextOpacity)
            target.Opacity = state.BaseOpacity * nextOpacity;
        else if (state.BaseOpacityCaptured && !ReferenceEquals(target.RenderTransform, state.AppliedTransform))
            target.Opacity = state.BaseOpacity;

        if (translationX is null && translationY is null && scaleX is null && scaleY is null)
        {
            if (ReferenceEquals(target.RenderTransform, state.AppliedTransform))
                target.RenderTransform = state.BaseTransform;
            state.AppliedTransform = null;
            return;
        }

        var x = translationX ?? 0;
        var y = translationY ?? 0;
        var sx = scaleX ?? 1;
        var sy = scaleY ?? sx;
        var transform = CreateTransform(state.BaseTransform, x, y, sx, sy,
            translationX.HasValue || translationY.HasValue, scaleX.HasValue || scaleY.HasValue);
        state.AppliedTransform = transform;
        target.RenderTransform = transform;
    }

    private static Transform CreateTransform(Transform? baseTransform, double x, double y,
        double sx, double sy, bool hasTranslation, bool hasScale)
    {
        if (baseTransform is null)
        {
            if (hasTranslation && !hasScale) return new TranslateTransform(x, y);
            if (!hasTranslation && hasScale) return new ScaleTransform(sx, sy);
        }

        var group = new TransformGroup();
        if (baseTransform is not null) group.Children.Add(baseTransform);
        if (hasScale) group.Children.Add(new ScaleTransform(sx, sy));
        if (hasTranslation) group.Children.Add(new TranslateTransform(x, y));
        return group;
    }

    private static bool TryEvaluateVector(string expression, double offsetX, double offsetY,
        out double x, out double y)
    {
        x = y = 0;
        var text = expression.Trim();
        if (!text.StartsWith("Vector3(", StringComparison.OrdinalIgnoreCase) || !text.EndsWith(')'))
            return false;
        var parts = SplitArguments(text[8..^1]);
        if (parts.Count < 2 || !TryEvaluateScalar(parts[0], offsetX, offsetY, out x) ||
            !TryEvaluateScalar(parts[1], offsetX, offsetY, out y)) return false;
        return true;
    }

    private static bool TryEvaluateScalar(string expression, double offsetX, double offsetY, out double value)
    {
        try
        {
            if (expression.Length > 16_384)
            {
                value = 0;
                return false;
            }
            value = new ScalarParser(expression, offsetX, offsetY).Parse();
            return double.IsFinite(value);
        }
        catch (Exception error) when (error is FormatException or OverflowException or ArgumentOutOfRangeException)
        {
            value = 0;
            return false;
        }
    }

    private static List<string> SplitArguments(string text)
    {
        var result = new List<string>();
        var start = 0;
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case ',' when depth == 0:
                    result.Add(text[start..i]);
                    start = i + 1;
                    break;
            }
        }
        result.Add(text[start..]);
        return result;
    }

    private sealed class ScalarParser(string expression, double offsetX, double offsetY)
    {
        private readonly string _text = expression;
        private readonly double _offsetX = offsetX;
        private readonly double _offsetY = offsetY;
        private int _index;
        private int _depth;

        public double Parse()
        {
            var value = ParseAdditive();
            SkipWhitespace();
            if (_index != _text.Length) throw new FormatException("Unexpected expression text.");
            return value;
        }

        private double ParseAdditive()
        {
            var value = ParseMultiplicative();
            while (true)
            {
                SkipWhitespace();
                if (Take('+')) value += ParseMultiplicative();
                else if (Take('-')) value -= ParseMultiplicative();
                else return value;
            }
        }

        private double ParseMultiplicative()
        {
            var value = ParseUnary();
            while (true)
            {
                SkipWhitespace();
                if (Take('*')) value *= ParseUnary();
                else if (Take('/')) value /= ParseUnary();
                else return value;
            }
        }

        private double ParseUnary()
        {
            if (++_depth > 64) throw new FormatException("Scroll expression is too deeply nested.");
            try
            {
                var sign = 1;
                while (true)
                {
                    SkipWhitespace();
                    if (Take('-')) sign *= -1;
                    else if (!Take('+')) break;
                }
                return sign * ParsePrimary();
            }
            finally { _depth--; }
        }

        private double ParsePrimary()
        {
            SkipWhitespace();
            if (Take('('))
            {
                var value = ParseAdditive();
                Require(')');
                return value;
            }
            if (_index >= _text.Length) throw new FormatException("Missing expression value.");
            if (char.IsDigit(_text[_index]) || _text[_index] == '.') return ParseNumber();

            var name = ParseName();
            SkipWhitespace();
            if (!Take('('))
            {
                return name switch
                {
                    "scroll.Translation.Y" => -_offsetY,
                    "scroll.Translation.X" => -_offsetX,
                    _ => throw new FormatException($"Unknown expression name '{name}'."),
                };
            }

            var args = new List<double>();
            SkipWhitespace();
            if (!Take(')'))
            {
                do
                {
                    args.Add(ParseAdditive());
                    SkipWhitespace();
                } while (Take(','));
                Require(')');
            }

            return name switch
            {
                "Clamp" when args.Count == 3 => Math.Clamp(args[0], args[1], args[2]),
                "Lerp" when args.Count == 3 => args[0] + (args[1] - args[0]) * args[2],
                _ => throw new FormatException($"Unknown expression function '{name}'."),
            };
        }

        private double ParseNumber()
        {
            var start = _index;
            while (_index < _text.Length && (char.IsDigit(_text[_index]) || _text[_index] is '.' or 'e' or 'E' or '+' or '-'))
            {
                if ((_text[_index] is '+' or '-') && _index > start && _text[_index - 1] is not 'e' and not 'E') break;
                _index++;
            }
            if (_index < _text.Length && (_text[_index] is 'f' or 'F')) _index++;
            return double.Parse(_text[start.._index].TrimEnd('f', 'F'), CultureInfo.InvariantCulture);
        }

        private string ParseName()
        {
            var start = _index;
            while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] is '_' or '.')) _index++;
            if (start == _index) throw new FormatException("Missing expression name.");
            return _text[start.._index];
        }

        private bool Take(char expected)
        {
            if (_index < _text.Length && _text[_index] == expected)
            {
                _index++;
                return true;
            }
            return false;
        }

        private void Require(char expected)
        {
            if (!Take(expected)) throw new FormatException($"Expected '{expected}'.");
        }

        private void SkipWhitespace()
        {
            while (_index < _text.Length && char.IsWhiteSpace(_text[_index])) _index++;
        }
    }
}
