using System.Xml;
using System.IO;

namespace Avaron.UI.Reactor.Localization;

/// <summary>
/// Reads <c>Strings/{locale}/{namespace}.resw</c> files directly from disk. This
/// keeps localization usable in unpackaged WPF applications without WinRT PRI APIs.
/// </summary>
public sealed class ReswResourceProvider : IStringResourceProvider
{
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, string>?>> _cache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private readonly string _stringsBasePath;

    public ReswResourceProvider(string defaultLocale = "en-US", string? stringsBasePath = null)
    {
        _ = defaultLocale;
        _stringsBasePath = stringsBasePath ?? Path.Combine(AppContext.BaseDirectory, "Strings");
    }

    public string? GetString(string locale, string ns, string key)
    {
        ArgumentNullException.ThrowIfNull(locale);
        ArgumentNullException.ThrowIfNull(ns);
        ArgumentNullException.ThrowIfNull(key);
        var entries = GetOrLoadNamespace(locale, ns);
        return entries is not null && entries.TryGetValue(key, out var value) ? value : null;
    }

    private Dictionary<string, string>? GetOrLoadNamespace(string locale, string ns)
    {
        lock (_gate)
        {
            if (_cache.TryGetValue(locale, out var localeMap) && localeMap.TryGetValue(ns, out var cached))
                return cached;
            localeMap ??= _cache[locale] = new Dictionary<string, Dictionary<string, string>?>(StringComparer.OrdinalIgnoreCase);
            var file = Path.Combine(_stringsBasePath, locale, $"{ns}.resw");
            localeMap[ns] = File.Exists(file) ? ParseReswFile(file) : null;
            return localeMap[ns];
        }
    }

    private static Dictionary<string, string>? ParseReswFile(string path)
    {
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersFromEntities = 0,
                MaxCharactersInDocument = 16 * 1024 * 1024,
            };
            using var reader = XmlReader.Create(path, settings);
            var document = new XmlDocument { XmlResolver = null };
            document.Load(reader);
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XmlNode node in document.SelectNodes("/root/data")!)
            {
                var name = node.Attributes?["name"]?.Value;
                if (string.IsNullOrEmpty(name)) continue;
                entries[name] = node.SelectSingleNode("value")?.InnerText ?? string.Empty;
            }
            return entries;
        }
        catch (XmlException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
