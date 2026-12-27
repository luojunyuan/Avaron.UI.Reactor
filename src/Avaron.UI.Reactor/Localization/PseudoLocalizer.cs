using System.Text;
using System.Text.RegularExpressions;

namespace Avaron.UI.Reactor.Localization;

/// <summary>Small deterministic pseudo-localizer useful for layout testing.</summary>
public static class PseudoLocalizer
{
    private static readonly Dictionary<char, char> AccentMap = new()
    {
        ['a'] = 'ā', ['b'] = 'ƀ', ['c'] = 'ç', ['d'] = 'đ', ['e'] = 'ē', ['f'] = 'ƒ',
        ['g'] = 'ğ', ['h'] = 'ħ', ['i'] = 'ī', ['j'] = 'ĵ', ['k'] = 'ķ', ['l'] = 'ł',
        ['m'] = 'm', ['n'] = 'ñ', ['o'] = 'ō', ['p'] = 'ƥ', ['q'] = 'q', ['r'] = 'ř',
        ['s'] = 'š', ['t'] = 'ŧ', ['u'] = 'ū', ['v'] = 'v', ['w'] = 'ŵ', ['x'] = 'x',
        ['y'] = 'ÿ', ['z'] = 'ž',
        ['A'] = 'Ā', ['B'] = 'Ɓ', ['C'] = 'Ç', ['D'] = 'Đ', ['E'] = 'Ē', ['F'] = 'Ƒ',
        ['G'] = 'Ğ', ['H'] = 'Ħ', ['I'] = 'Ī', ['J'] = 'Ĵ', ['K'] = 'Ķ', ['L'] = 'Ł',
        ['M'] = 'M', ['N'] = 'Ñ', ['O'] = 'Ō', ['P'] = 'Ƥ', ['Q'] = 'Q', ['R'] = 'Ř',
        ['S'] = 'Š', ['T'] = 'Ŧ', ['U'] = 'Ū', ['V'] = 'V', ['W'] = 'Ŵ', ['X'] = 'X',
        ['Y'] = 'Ÿ', ['Z'] = 'Ž',
    };

    // Preserve simple and nested ICU expressions while transforming surrounding text.
    private static readonly Regex IcuPattern = new(@"\{(?:[^{}]|\{[^{}]*\})*\}", RegexOptions.Compiled);

    public static string Transform(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var builder = new StringBuilder(input.Length + 16);
        builder.Append("[!! ");
        var last = 0;
        foreach (Match match in IcuPattern.Matches(input))
        {
            if (match.Index > last) AppendAccented(builder, input, last, match.Index - last);
            builder.Append(match.Value);
            last = match.Index + match.Length;
        }
        if (last < input.Length) AppendAccented(builder, input, last, input.Length - last);
        builder.Append(" !!");
        builder.Append(new string('~', Math.Max(1, (int)Math.Ceiling(input.Length * .3))));
        builder.Append(']');
        return builder.ToString();
    }

    public static string MissingKeyMarker(MessageKey key) => $"[?? {key} ??]";

    private static void AppendAccented(StringBuilder builder, string source, int start, int length)
    {
        for (var i = start; i < start + length; i++)
            builder.Append(AccentMap.TryGetValue(source[i], out var accented) ? accented : source[i]);
    }
}
