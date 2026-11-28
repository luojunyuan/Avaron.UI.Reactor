using System.Text.Json;

namespace Avaron.UI.Reactor.Gallery;

internal sealed class GalleryEntry
{
    public string UniqueId { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string IconGlyph { get; init; } = string.Empty;
    public string ImagePath { get; init; } = string.Empty;
    public string PageName { get; init; } = string.Empty;
    public bool IsGroup { get; init; }
    public bool IsNew { get; init; }
    public bool IsUpdated { get; init; }
    public List<GalleryEntry> Items { get; init; } = [];

    public Uri? ImageUri => string.IsNullOrWhiteSpace(ImagePath)
        ? null
        : new Uri($"pack://application:,,,/{GalleryCatalog.ResolveImagePath(ImagePath)}", UriKind.Absolute);
}

internal static class GalleryCatalog
{
    private const string ResourceName = "Avaron.UI.Reactor.Gallery.Models.ControlsInfoData.json";

    public static IReadOnlyList<GalleryEntry> Entries { get; } = Load();

    public static string ResolveImagePath(string path) => path switch
    {
        "Assets/ControlImages/CheckBox.png" => "Assets/ControlImages/Checkbox.png",
        "Assets/ControlImages/Listbox.png" => "Assets/ControlImages/ListBox.png",
        _ => path
    };

    public static IReadOnlyList<GalleryEntry> Pages { get; } = Flatten(Entries).ToArray();

    public static GalleryEntry FindByPageName(string pageName) =>
        Pages.FirstOrDefault(entry => StringComparer.Ordinal.Equals(entry.PageName, pageName)) ??
        Pages.First(entry => StringComparer.Ordinal.Equals(entry.PageName, "DashboardPage"));

    public static GalleryEntry FindByUniqueId(string uniqueId) =>
        Pages.FirstOrDefault(entry => StringComparer.Ordinal.Equals(entry.UniqueId, uniqueId)) ??
        Pages.First(entry => StringComparer.Ordinal.Equals(entry.PageName, "DashboardPage"));

    public static IReadOnlyList<GalleryEntry> FindItems(string uniqueId) =>
        Entries.FirstOrDefault(entry => StringComparer.Ordinal.Equals(entry.UniqueId, uniqueId))?.Items ?? [];

    public static IReadOnlyList<GalleryEntry> Filter(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Entries;
        }

        var terms = query.Trim();
        return Entries
            .Select(entry => FilterEntry(entry, terms))
            .Where(static entry => entry is not null)
            .Cast<GalleryEntry>()
            .ToArray();
    }

    private static GalleryEntry? FilterEntry(GalleryEntry entry, string query)
    {
        var matchingItems = entry.Items
            .Select(child => FilterEntry(child, query))
            .Where(static child => child is not null)
            .Cast<GalleryEntry>()
            .ToList();

        var matchesSelf = entry.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            entry.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            entry.UniqueId.Contains(query, StringComparison.OrdinalIgnoreCase);
        if (!matchesSelf && matchingItems.Count == 0)
        {
            return null;
        }

        return new GalleryEntry
        {
            UniqueId = entry.UniqueId,
            Title = entry.Title,
            Description = entry.Description,
            IconGlyph = entry.IconGlyph,
            ImagePath = entry.ImagePath,
            PageName = entry.PageName,
            IsGroup = entry.IsGroup,
            IsNew = entry.IsNew,
            IsUpdated = entry.IsUpdated,
            Items = matchingItems
        };
    }

    private static IReadOnlyList<GalleryEntry> Load()
    {
        using var stream = typeof(GalleryCatalog).Assembly.GetManifestResourceStream(ResourceName) ??
            throw new InvalidOperationException($"Embedded gallery catalog '{ResourceName}' is missing.");
        var entries = JsonSerializer.Deserialize<List<GalleryEntry>>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("The gallery catalog JSON was empty.");

        var mediaCategory = new GalleryEntry
        {
            UniqueId = "Media",
            Title = "Media",
            Description = "Image and drawing samples.",
            IconGlyph = "\uE768",
            ImagePath = "Assets/ControlImages/Image.png",
            PageName = "MediaPage",
            IsGroup = true,
            Items =
            [
                new GalleryEntry
                {
                    UniqueId = "Canvas",
                    Title = "Canvas",
                    Description = "Draw and position content on a Canvas.",
                    ImagePath = "Assets/ControlImages/Canvas.png",
                    PageName = "CanvasPage"
                },
                new GalleryEntry
                {
                    UniqueId = "Image",
                    Title = "Image",
                    Description = "Display a bitmap image from a packaged resource.",
                    ImagePath = "Assets/ControlImages/Image.png",
                    PageName = "ImagePage"
                }
            ]
        };

        var navigationIndex = entries.FindIndex(static entry => StringComparer.Ordinal.Equals(entry.UniqueId, "Navigation"));
        entries.Insert(navigationIndex < 0 ? entries.Count : navigationIndex, mediaCategory);
        return entries;
    }

    private static IEnumerable<GalleryEntry> Flatten(IEnumerable<GalleryEntry> entries)
    {
        foreach (var entry in entries)
        {
            yield return entry;
            foreach (var descendant in Flatten(entry.Items))
            {
                yield return descendant;
            }
        }
    }
}
