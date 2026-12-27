using System.Globalization;

namespace Avaron.UI.Reactor;

/// <summary>Text element boundaries used by input formatters for caret safety.</summary>
internal static class FormattingTextElements
{
    internal static string Truncate(string text, int maxLength)
    {
        if (maxLength <= 0) return string.Empty;
        if (text.Length <= maxLength) return text;
        return text[..FloorBoundary(text, maxLength)];
    }

    internal static int SnapCaret(string text, int index)
    {
        if (index <= 0) return 0;
        if (index >= text.Length) return text.Length;
        return FloorBoundary(text, index);
    }

    private static int FloorBoundary(string text, int limit)
    {
        int end = 0;
        while (end < text.Length)
        {
            int next = end + StringInfo.GetNextTextElementLength(text.AsSpan(end));
            if (next > limit) break;
            end = next;
        }
        return end;
    }
}
