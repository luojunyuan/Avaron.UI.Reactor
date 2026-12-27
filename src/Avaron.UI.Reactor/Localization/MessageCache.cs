using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Avaron.UI.Reactor.Localization;

/// <summary>
/// Caches the lightweight formatter used by <see cref="IntlAccessor.Message"/>.
/// The WPF port deliberately has no ICU package dependency; the formatter supports
/// ordinary replacement tokens and the common ICU <c>plural</c>/<c>select</c> forms.
/// </summary>
public sealed class MessageCache
{
    private static readonly IReadOnlyDictionary<string, object?> EmptyArgs =
        new Dictionary<string, object?>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, MessageFormatter> _formatters =
        new(StringComparer.OrdinalIgnoreCase);

    public MessageFormatter GetFormatter(string locale) =>
        _formatters.GetOrAdd(locale ?? string.Empty, static value =>
        {
            CultureInfo culture;
            try
            {
                culture = CultureInfo.GetCultureInfo(string.IsNullOrWhiteSpace(value) ? "en-US" : value);
            }
            catch (CultureNotFoundException)
            {
                culture = CultureInfo.InvariantCulture;
            }

            return new MessageFormatter(culture);
        });

    public string Format(string locale, string pattern, IDictionary<string, object>? args = null)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var values = args is null || args.Count == 0
            ? EmptyArgs
            : args.ToDictionary(pair => pair.Key, pair => (object?)pair.Value, StringComparer.Ordinal);
        return GetFormatter(locale).FormatMessage(pattern, values);
    }

    public void Flush() => _formatters.Clear();

    public void Flush(string locale)
    {
        if (locale is not null) _formatters.TryRemove(locale, out _);
    }
}

/// <summary>A small, dependency-free message formatter used by <see cref="MessageCache"/>.</summary>
public sealed class MessageFormatter
{
    private readonly CultureInfo _culture;

    internal MessageFormatter(CultureInfo culture) => _culture = culture;

    /// <summary>Formats a message using replacement, plural, and select expressions.</summary>
    public string FormatMessage(string pattern, IReadOnlyDictionary<string, object?>? arguments = null)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return FormatSection(pattern, arguments ?? Empty, null);
    }

    private static readonly IReadOnlyDictionary<string, object?> Empty =
        new Dictionary<string, object?>(StringComparer.Ordinal);

    private string FormatSection(string text, IReadOnlyDictionary<string, object?> args, double? pluralNumber)
    {
        var builder = new StringBuilder(text.Length + 16);
        var position = 0;
        while (position < text.Length)
        {
            var open = text.IndexOf('{', position);
            if (open < 0)
            {
                AppendPlain(builder, text[position..], pluralNumber);
                break;
            }

            AppendPlain(builder, text[position..open], pluralNumber);
            var close = FindMatchingBrace(text, open);
            if (close < 0)
            {
                // Keep malformed input visible instead of throwing during a render.
                AppendPlain(builder, text[open..], pluralNumber);
                break;
            }

            var expression = text[(open + 1)..close];
            builder.Append(FormatExpression(expression, args));
            position = close + 1;
        }
        return builder.ToString();
    }

    private string FormatExpression(string expression, IReadOnlyDictionary<string, object?> args)
    {
        var pieces = SplitTopLevel(expression);
        var name = pieces.Count == 0 ? string.Empty : pieces[0].Trim();
        if (pieces.Count == 1)
            return args.TryGetValue(name, out var value) ? FormatValue(value) : $"{{{expression}}}";

        var kind = pieces[1].Trim().ToLowerInvariant();
        var style = pieces.Count > 2 ? string.Join(',', pieces.Skip(2)).Trim() : string.Empty;
        args.TryGetValue(name, out var rawValue);
        return kind switch
        {
            "plural" or "selectordinal" => FormatPlural(rawValue, style, args),
            "select" => FormatSelect(rawValue, style, args),
            "number" => FormatNumber(rawValue, style),
            "date" => FormatDate(rawValue, style),
            "time" => FormatTime(rawValue, style),
            _ => args.TryGetValue(name, out var value) ? FormatValue(value) : $"{{{expression}}}",
        };
    }

    private string FormatPlural(object? rawValue, string style, IReadOnlyDictionary<string, object?> args)
    {
        if (!TryGetNumber(rawValue, out var number))
            return $"{{{style}}}";

        var offset = 0d;
        if (style.StartsWith("offset:", StringComparison.OrdinalIgnoreCase))
        {
            var end = style.IndexOfAny([' ', '\t', '\r', '\n']);
            var token = end < 0 ? style : style[..end];
            _ = double.TryParse(token[7..], NumberStyles.Float, CultureInfo.InvariantCulture, out offset);
            style = end < 0 ? string.Empty : style[end..];
        }

        var options = ParseOptions(style);
        var exact = "=" + number.ToString(CultureInfo.InvariantCulture);
        var category = number == 1 ? "one" : number == 0 ? "zero" : "other";
        if (!options.TryGetValue(exact, out var selected) && !options.TryGetValue(category, out selected))
            options.TryGetValue("other", out selected);
        if (selected is null) return string.Empty;

        var adjusted = number - offset;
        var rendered = FormatSection(selected, args, adjusted);
        return rendered.Replace("#", adjusted.ToString("N", _culture), StringComparison.Ordinal);
    }

    private string FormatSelect(object? rawValue, string style, IReadOnlyDictionary<string, object?> args)
    {
        var key = FormatValue(rawValue);
        var options = ParseOptions(style);
        if (!options.TryGetValue(key, out var selected)) options.TryGetValue("other", out selected);
        return selected is null ? string.Empty : FormatSection(selected, args, null);
    }

    private string FormatNumber(object? value, string style)
    {
        if (!TryGetNumber(value, out var number)) return FormatValue(value);
        return style.ToLowerInvariant() switch
        {
            "integer" => number.ToString("N0", _culture),
            "percent" => number.ToString("P", _culture),
            "currency" => number.ToString("C", _culture),
            _ => number.ToString("N", _culture),
        };
    }

    private string FormatDate(object? value, string style)
    {
        if (!TryGetDate(value, out var date)) return FormatValue(value);
        return date.ToString(style.ToLowerInvariant() switch
        {
            "short" => "d",
            "long" => "D",
            "full" => "F",
            _ => "d",
        }, _culture);
    }

    private string FormatTime(object? value, string style)
    {
        if (!TryGetDate(value, out var date)) return FormatValue(value);
        return date.ToString(style.Equals("full", StringComparison.OrdinalIgnoreCase) ? "T" : "t", _culture);
    }

    private static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        IFormattable formattable => formattable.ToString(null, CultureInfo.CurrentCulture) ?? string.Empty,
        _ => value.ToString() ?? string.Empty,
    };

    private static bool TryGetNumber(object? value, out double number)
    {
        switch (value)
        {
            case byte v: number = v; return true;
            case sbyte v: number = v; return true;
            case short v: number = v; return true;
            case ushort v: number = v; return true;
            case int v: number = v; return true;
            case uint v: number = v; return true;
            case long v: number = v; return true;
            case ulong v: number = v; return true;
            case float v: number = v; return true;
            case double v: number = v; return true;
            case decimal v: number = (double)v; return true;
            default:
                number = 0;
                return value is not null && double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
        }
    }

    private static bool TryGetDate(object? value, out DateTime date)
    {
        switch (value)
        {
            case DateTime valueDate: date = valueDate; return true;
            case DateTimeOffset offset: date = offset.LocalDateTime; return true;
            default: return DateTime.TryParse(value?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }
    }

    private static Dictionary<string, string> ParseOptions(string text)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var position = 0;
        while (position < text.Length)
        {
            while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
            var keyStart = position;
            while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] != '{') position++;
            if (position == keyStart) break;
            var key = text[keyStart..position];
            while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
            if (position >= text.Length || text[position] != '{') break;
            var end = FindMatchingBrace(text, position);
            if (end < 0) break;
            options[key] = text[(position + 1)..end];
            position = end + 1;
        }
        return options;
    }

    private static List<string> SplitTopLevel(string expression)
    {
        var pieces = new List<string>();
        var start = 0;
        var depth = 0;
        for (var i = 0; i < expression.Length; i++)
        {
            switch (expression[i])
            {
                case '{': depth++; break;
                case '}': depth--; break;
                case ',' when depth == 0:
                    pieces.Add(expression[start..i]);
                    start = i + 1;
                    break;
            }
        }
        pieces.Add(expression[start..]);
        return pieces;
    }

    private static int FindMatchingBrace(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return i;
        }
        return -1;
    }

    private static void AppendPlain(StringBuilder builder, string text, double? pluralNumber)
    {
        if (pluralNumber is null) builder.Append(text);
        else builder.Append(text.Replace("#", pluralNumber.Value.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }
}
