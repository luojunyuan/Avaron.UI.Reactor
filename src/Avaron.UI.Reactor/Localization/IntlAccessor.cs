using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Localization;

/// <summary>Locale-aware messages, number/date/list formatting, and text direction.</summary>
public sealed class IntlAccessor
{
    private readonly IStringResourceProvider _resourceProvider;
    private readonly MessageCache _messageCache;
    private readonly string _defaultLocale;
    private readonly CultureInfo _culture;
    private readonly bool _pseudoLocalize;
    private readonly Dictionary<string, string> _assetCache = new(StringComparer.OrdinalIgnoreCase);

    public IntlAccessor(
        string locale,
        IStringResourceProvider resourceProvider,
        MessageCache messageCache,
        string defaultLocale = "en-US",
        bool pseudoLocalize = false)
    {
        ArgumentNullException.ThrowIfNull(resourceProvider);
        ArgumentNullException.ThrowIfNull(messageCache);
        Locale = NormalizeLocale(locale);
        _defaultLocale = NormalizeLocale(defaultLocale);
        _resourceProvider = resourceProvider;
        _messageCache = messageCache;
        _pseudoLocalize = pseudoLocalize;
        try { _culture = CultureInfo.GetCultureInfo(Locale); }
        catch (CultureNotFoundException) { _culture = CultureInfo.InvariantCulture; }
        Direction = RtlHelper.IsRtlLocale(Locale) ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;
    }

    public string Locale { get; }
    public System.Windows.FlowDirection Direction { get; }
    public bool IsRtl => Direction == System.Windows.FlowDirection.RightToLeft;

    public string Message(MessageKey key, IDictionary<string, object>? args = null)
    {
        var pattern = ResolvePattern(key);
        if (pattern is null)
            return _pseudoLocalize ? PseudoLocalizer.MissingKeyMarker(key) : $"[?? {key} ??]";

        string result;
        try { result = _messageCache.Format(Locale, pattern, args); }
        catch { result = pattern; }
        result = SanitizeBidi(result);
        return _pseudoLocalize ? PseudoLocalizer.Transform(result) : result;
    }

    public string Message(MessageKey key, (string Name, object? Value) arg1,
        params (string Name, object? Value)[] more) => Message(key, BuildArgs(arg1, more));

    public Element RichMessage(MessageKey key, IDictionary<string, object>? args = null,
        Dictionary<string, Func<string, Element>>? tags = null)
    {
        var pattern = ResolvePattern(key);
        if (pattern is null)
        {
            var marker = _pseudoLocalize ? PseudoLocalizer.MissingKeyMarker(key) : $"[?? {key} ??]";
            return TextBlock(marker);
        }

        var masked = args is not null;
        string formatted;
        try { formatted = _messageCache.Format(Locale, pattern, masked ? EscapeForRichTags(args!) : null); }
        catch { formatted = pattern; }
        formatted = SanitizeBidi(formatted);
        if (_pseudoLocalize) formatted = PseudoLocalizer.Transform(formatted);
        if (tags is null || tags.Count == 0)
            return TextBlock(masked ? UnescapeRichText(formatted) : formatted);
        return ParseRichText(formatted, tags, masked);
    }

    public Element RichMessage(MessageKey key, (string Name, object? Value) arg1,
        params (string Name, object? Value)[] more) => RichMessage(key, BuildArgs(arg1, more));

    public string Asset(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (_assetCache.TryGetValue(path, out var cached)) return cached;
        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var fileName = Path.GetFileName(path);
        var localized = string.IsNullOrEmpty(directory)
            ? Path.Combine(Locale, fileName)
            : Path.Combine(directory, Locale, fileName);
        if (File.Exists(localized)) return _assetCache[path] = localized;
        var baseLanguage = Locale.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? Locale;
        if (!string.Equals(baseLanguage, Locale, StringComparison.OrdinalIgnoreCase))
        {
            var basePath = string.IsNullOrEmpty(directory)
                ? Path.Combine(baseLanguage, fileName)
                : Path.Combine(directory, baseLanguage, fileName);
            if (File.Exists(basePath)) return _assetCache[path] = basePath;
        }
        return _assetCache[path] = path;
    }

    public string FormatNumber(double value, NumberFormatOptions? options = null)
    {
        var style = options?.Style ?? NumberStyle.Default;
        var info = (NumberFormatInfo)_culture.NumberFormat.Clone();
        if (options?.MinimumFractionDigits is int minimum && options.MaximumFractionDigits is int maximum)
        {
            var min = Math.Clamp(Math.Min(minimum, maximum), 0, 99);
            var max = Math.Clamp(Math.Max(minimum, maximum), 0, 99);
            ApplyFractionDigits(info, style, digits => Math.Clamp(digits, min, max));
        }
        else if (options?.MinimumFractionDigits is int minimumOnly)
            ApplyFractionDigits(info, style, digits => Math.Clamp(Math.Max(digits, minimumOnly), 0, 99));
        else if (options?.MaximumFractionDigits is int maximumOnly)
            ApplyFractionDigits(info, style, digits => Math.Clamp(Math.Min(digits, maximumOnly), 0, 99));

        return style switch
        {
            NumberStyle.Currency => value.ToString("C", info),
            NumberStyle.Percent => value.ToString("P", info),
            _ => value.ToString("N", info),
        };
    }

    public string FormatDate(DateTimeOffset value, DateFormatOptions? options = null)
    {
        var format = options?.Style switch
        {
            DateStyle.Short => "d",
            DateStyle.Long => "D",
            DateStyle.Full => "F",
            _ => "G",
        };
        return value.ToString(format, _culture);
    }

    public string FormatList(IEnumerable<string> values, ListFormatType type = ListFormatType.Conjunction)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = values.ToList();
        if (list.Count <= 1) return list.Count == 0 ? string.Empty : list[0];
        var conjunction = type == ListFormatType.Conjunction ? GetAndWord() : GetOrWord();
        if (list.Count == 2) return $"{list[0]} {conjunction} {list[1]}";
        return $"{string.Join(", ", list.Take(list.Count - 1))}, {conjunction} {list[^1]}";
    }

    internal string? TryGetBuiltInString(string ns, string key)
    {
        try
        {
            var value = _resourceProvider.GetString(Locale, ns, key);
            if (string.IsNullOrEmpty(value) && !string.Equals(Locale, _defaultLocale, StringComparison.OrdinalIgnoreCase))
                value = _resourceProvider.GetString(_defaultLocale, ns, key);
            return value;
        }
        catch { return null; }
    }

    internal string ApplyPseudoLocalization(string text) => _pseudoLocalize ? PseudoLocalizer.Transform(text) : text;

    internal static string SanitizeBidi(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
            if (!((c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069'))) builder.Append(c);
        return builder.Length == text.Length ? text : builder.ToString();
    }

    private string? ResolvePattern(MessageKey key)
    {
        var pattern = _resourceProvider.GetString(Locale, key.Namespace, key.Key);
        if (pattern is not null) return pattern;
        if (!string.Equals(Locale, _defaultLocale, StringComparison.OrdinalIgnoreCase))
            return _resourceProvider.GetString(_defaultLocale, key.Namespace, key.Key);
        return null;
    }

    private static Dictionary<string, object> BuildArgs((string Name, object? Value) first,
        (string Name, object? Value)[] more)
    {
        var result = new Dictionary<string, object>(more.Length + 1, StringComparer.Ordinal);
        if (first.Value is not null) result[first.Name] = first.Value;
        foreach (var (name, value) in more)
            if (value is not null) result[name] = value;
        return result;
    }

    private static readonly Regex TagPattern = new(@"<(\w+)>(.*?)</\1>", RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly char RichTagOpenMarker = '\uFDD0';
    private static readonly char RichTagCloseMarker = '\uFDD1';

    private static Element ParseRichText(string formatted, Dictionary<string, Func<string, Element>> tags, bool restoreArgs)
    {
        var elements = new List<Element>();
        var last = 0;
        string Text(string value) => restoreArgs ? UnescapeRichText(value) : value;
        foreach (Match match in TagPattern.Matches(formatted))
        {
            if (match.Index > last) elements.Add(TextBlock(Text(formatted[last..match.Index])));
            var tagName = match.Groups[1].Value;
            var content = Text(match.Groups[2].Value);
            elements.Add(tags.TryGetValue(tagName, out var factory) ? factory(content) : TextBlock(content));
            last = match.Index + match.Length;
        }
        if (last < formatted.Length) elements.Add(TextBlock(Text(formatted[last..])));
        return elements.Count == 1 ? elements[0] : new GroupElement(elements.ToArray());
    }

    private static IDictionary<string, object> EscapeForRichTags(IDictionary<string, object> args) =>
        args.ToDictionary(pair => pair.Key,
            pair => pair.Value is string value
                ? value.Replace('<', RichTagOpenMarker).Replace('>', RichTagCloseMarker)
                : pair.Value,
            StringComparer.Ordinal);

    private static string UnescapeRichText(string text) =>
        text.Replace(RichTagOpenMarker, '<').Replace(RichTagCloseMarker, '>');

    private static void ApplyFractionDigits(NumberFormatInfo info, NumberStyle style, Func<int, int> transform)
    {
        switch (style)
        {
            case NumberStyle.Percent: info.PercentDecimalDigits = transform(info.PercentDecimalDigits); break;
            case NumberStyle.Currency: info.CurrencyDecimalDigits = transform(info.CurrencyDecimalDigits); break;
            default: info.NumberDecimalDigits = transform(info.NumberDecimalDigits); break;
        }
    }

    private string GetAndWord() => GetConjunction(false);
    private string GetOrWord() => GetConjunction(true);
    private string GetConjunction(bool disjunction)
    {
        var language = Locale.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant();
        return (disjunction, language) switch
        {
            (false, "es") => "y", (true, "es") => "o",
            (false, "fr") => "et", (true, "fr") => "ou",
            (false, "de") => "und", (true, "de") => "oder",
            (false, "it") => "e", (true, "it") => "o",
            (false, "pt") => "e", (true, "pt") => "ou",
            (false, "ja") => "、", (true, "ja") => "または",
            (false, "ko") => "및", (true, "ko") => "또는",
            (false, "zh") => "和", (true, "zh") => "或",
            (false, "ar") => "و", (true, "ar") => "أو",
            (false, "he") => "ו", (true, "he") => "או",
            (false, "ru") => "и", (true, "ru") => "или",
            (false, "nl") => "en", (true, "nl") => "of",
            (false, "pl") => "i", (true, "pl") => "lub",
            (false, "tr") => "ve", (true, "tr") => "veya",
            _ => disjunction ? "or" : "and",
        };
    }

    private static string NormalizeLocale(string locale) =>
        string.IsNullOrWhiteSpace(locale) ? "en-US" : locale.Replace('_', '-');
}
