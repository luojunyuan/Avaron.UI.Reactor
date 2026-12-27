using System.Collections.Concurrent;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Parses preview.19 color literals and creates a fresh WPF brush.</summary>
public static class BrushHelper
{
    // OrdinalIgnoreCase so equivalent colors that differ only in casing
    // ("Red"/"red", "#FF0000"/"#ff0000") share one cache entry instead of
    // creating duplicates. Safe because ParseColor lowercases named colors
    // before matching and ParseHex is case-insensitive, so case-folded keying
    // yields identical results to the prior case-sensitive keying.
    private static readonly ConcurrentDictionary<string, Color> _colorCache =
        new(global::System.StringComparer.OrdinalIgnoreCase);

    public static SolidColorBrush Parse(string color) => new(ParseColor(color));

    internal static Color ParseColor(string color) =>
        _colorCache.GetOrAdd(color, static c =>
            TryParseColor(c, out var parsed) ? parsed : FallbackGray);

    internal static readonly Color FallbackGray = Color.FromArgb(255, 128, 128, 128);

    internal static bool TryParseColor(string color, out Color parsed)
    {
        if (color.StartsWith('#'))
            return TryParseHex(color, out parsed);
        switch (color.ToLowerInvariant())
        {
            case "red": parsed = Color.FromArgb(255, 255, 0, 0); return true;
            case "green": parsed = Color.FromArgb(255, 0, 128, 0); return true;
            case "blue": parsed = Color.FromArgb(255, 0, 0, 255); return true;
            case "white": parsed = Color.FromArgb(255, 255, 255, 255); return true;
            case "black": parsed = Color.FromArgb(255, 0, 0, 0); return true;
            case "gray" or "grey": parsed = Color.FromArgb(255, 128, 128, 128); return true;
            case "lightgray" or "lightgrey": parsed = Color.FromArgb(255, 211, 211, 211); return true;
            case "transparent": parsed = Color.FromArgb(0, 0, 0, 0); return true;
        }
        parsed = FallbackGray;
        return false;
    }

    internal static Color ParseHex(string hex) =>
        // Fallback to gray for malformed hex, consistent with named color fallback
        TryParseHex(hex, out var parsed) ? parsed : FallbackGray;

    private static bool TryParseHex(ReadOnlySpan<char> hex, out Color parsed)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6
            && byte.TryParse(hex[0..2], global::System.Globalization.NumberStyles.HexNumber, null, out var r6)
            && byte.TryParse(hex[2..4], global::System.Globalization.NumberStyles.HexNumber, null, out var g6)
            && byte.TryParse(hex[4..6], global::System.Globalization.NumberStyles.HexNumber, null, out var b6))
        {
            parsed = Color.FromArgb(255, r6, g6, b6);
            return true;
        }
        if (hex.Length == 8
            && byte.TryParse(hex[0..2], global::System.Globalization.NumberStyles.HexNumber, null, out var a8)
            && byte.TryParse(hex[2..4], global::System.Globalization.NumberStyles.HexNumber, null, out var r8)
            && byte.TryParse(hex[4..6], global::System.Globalization.NumberStyles.HexNumber, null, out var g8)
            && byte.TryParse(hex[6..8], global::System.Globalization.NumberStyles.HexNumber, null, out var b8))
        {
            parsed = Color.FromArgb(a8, r8, g8, b8);
            return true;
        }
        parsed = FallbackGray;
        return false;
    }

}
