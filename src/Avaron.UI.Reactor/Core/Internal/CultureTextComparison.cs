using System.Globalization;
using System.Text;

namespace Avaron.UI.Reactor.Core.Internal;

/// <summary>Culture-aware text comparison used by client-side data sources.</summary>
internal static class CultureTextComparison
{
    private const CompareOptions SearchOptions = CompareOptions.IgnoreCase;

    private enum Anchor { Anywhere, Start, End }

    internal static bool Contains(string source, string value, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        return culture.CompareInfo.IndexOf(source, value, SearchOptions) >= 0 ||
            PartialMatch(culture, source, value, Anchor.Anywhere);
    }

    internal static bool StartsWith(string source, string value, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        return culture.CompareInfo.IsPrefix(source, value, SearchOptions) ||
            PartialMatch(culture, source, value, Anchor.Start);
    }

    internal static bool EndsWith(string source, string value, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        return culture.CompareInfo.IsSuffix(source, value, SearchOptions) ||
            PartialMatch(culture, source, value, Anchor.End);
    }

    private static bool HasJoiningCodePoint(string text)
    {
        if (text.All(static c => c <= 0x7F)) return false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c < '\u0300')
            {
                if (c == '\u00AD') return true;
                continue;
            }

            int codePoint = c;
            UnicodeCategory category;
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                codePoint = char.ConvertToUtf32(c, text[++i]);
                if (codePoint is >= 0x1F3FB and <= 0x1F3FF) return true;
                category = CharUnicodeInfo.GetUnicodeCategory(codePoint);
            }
            else
            {
                category = CharUnicodeInfo.GetUnicodeCategory(c);
            }

            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or
                UnicodeCategory.EnclosingMark or UnicodeCategory.Format)
                return true;
        }
        return false;
    }

    private static bool PartialMatch(CultureInfo culture, string source, string value, Anchor anchor)
    {
        if (!HasJoiningCodePoint(source)) return false;
        string composedSource = Compose(source);
        string composedValue = Compose(value);
        if (composedValue.Length == 0) return true;
        if (composedValue.Length > composedSource.Length) return false;

        string upperSource = culture.TextInfo.ToUpper(composedSource);
        string upperValue = culture.TextInfo.ToUpper(composedValue);
        if (upperSource.Length != composedSource.Length || upperValue.Length != composedValue.Length)
            return false;

        bool Verified(int at) => at >= 0 &&
            string.CompareOrdinal(upperSource, at, upperValue, 0, upperValue.Length) == 0 &&
            culture.CompareInfo.Compare(composedSource, at, composedValue.Length,
                composedValue, 0, composedValue.Length, SearchOptions) == 0;

        if (anchor == Anchor.Start) return Verified(0);
        if (anchor == Anchor.End) return Verified(composedSource.Length - composedValue.Length);
        for (int at = upperSource.IndexOf(upperValue, StringComparison.Ordinal); at >= 0;
            at = upperSource.IndexOf(upperValue, at + 1, StringComparison.Ordinal))
            if (Verified(at)) return true;
        return false;
    }

    private static string Compose(string text)
    {
        if (text.All(static c => c <= 0x7F)) return text;
        try { return text.Normalize(NormalizationForm.FormC); }
        catch (Exception ex) when (ex is ArgumentException or PlatformNotSupportedException) { return text; }
    }

    internal static IComparer<object?> SortComparer(CultureInfo? culture = null) =>
        new ValueComparer(culture ?? CultureInfo.CurrentCulture);

    private sealed class ValueComparer(CultureInfo culture) : IComparer<object?>
    {
        private readonly StringComparer _strings = StringComparer.Create(culture, ignoreCase: false);

        public int Compare(object? x, object? y) => x is string a && y is string b
            ? _strings.Compare(a, b)
            : Comparer<object?>.Default.Compare(x, y);
    }
}
