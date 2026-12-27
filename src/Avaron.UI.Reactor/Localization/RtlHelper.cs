namespace Avaron.UI.Reactor.Localization;

/// <summary>Determines whether a BCP 47 locale normally uses a right-to-left script.</summary>
public static class RtlHelper
{
    private static readonly HashSet<string> RtlLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "ar", "arc", "ckb", "dv", "fa", "he", "iw", "ji", "ks", "mzn", "nqo",
        "pnb", "prs", "ps", "sd", "syr", "ug", "ur", "yi",
    };

    private static readonly HashSet<string> RtlScripts = new(StringComparer.OrdinalIgnoreCase)
    {
        "Adlm", "Arab", "Aran", "Armi", "Avst", "Chrs", "Cprt", "Elym", "Gara", "Hatr",
        "Hebr", "Hung", "Khar", "Lydi", "Mand", "Mani", "Mend", "Merc", "Mero", "Narb",
        "Nbat", "Nkoo", "Orkh", "Ougr", "Palm", "Phli", "Phlp", "Phlv", "Phnx", "Prti",
        "Rohg", "Samr", "Sarb", "Sidt", "Sogd", "Sogo", "Syrc", "Syre", "Syrj", "Syrn",
        "Thaa", "Yezi",
    };

    private static readonly Dictionary<string, bool> RegionDirection = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pa-PK"] = true, ["uz-AF"] = true, ["az-IR"] = true, ["az-IQ"] = true,
        ["tg-PK"] = true, ["ms-CC"] = true, ["ha-CM"] = true, ["ha-SD"] = true,
        ["ku-LB"] = true, ["ky-CN"] = true, ["kk-AF"] = true, ["kk-CN"] = true,
        ["kk-IR"] = true, ["kk-MN"] = true, ["tk-AF"] = true, ["tk-IR"] = true,
        ["sd-IN"] = false, ["ug-KZ"] = false, ["ug-MN"] = false,
    };

    public static bool IsRtlLocale(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale)) return false;
        var subtags = locale.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (subtags.Length == 0) return false;

        // Skip extlang subtags (for example ms-zmi-Arab).
        var next = 1;
        while (next < subtags.Length && next <= 3 && subtags[next].Length == 3 && IsAsciiLetters(subtags[next]))
            next++;
        if (next < subtags.Length && subtags[next].Length == 4 && IsAsciiLetters(subtags[next]))
            return RtlScripts.Contains(subtags[next]);
        if (next < subtags.Length && RegionDirection.TryGetValue($"{subtags[0]}-{subtags[next]}", out var direction))
            return direction;
        return RtlLanguages.Contains(subtags[0]);
    }

    private static bool IsAsciiLetters(string value)
    {
        foreach (var c in value)
            if (!char.IsAsciiLetter(c)) return false;
        return true;
    }
}
