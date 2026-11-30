using System.Text.Json;

namespace Avaron.UI.Reactor.Gallery;

internal sealed record GalleryColorTile(
    string Name,
    string Resource,
    string Explanation,
    string Value,
    string Radius,
    string Color,
    string Foreground,
    bool Warning);

internal sealed record GalleryColorGroup(
    string Title,
    string Description,
    string Preview,
    IReadOnlyList<GalleryColorTile> Tiles);

internal sealed record GalleryColorSection(string Name, IReadOnlyList<GalleryColorGroup> Groups);

internal static class GalleryDesignColorCatalog
{
    private const string ResourceName = "Avaron.UI.Reactor.Gallery.Models.ColorsInfoData.json";

    public static IReadOnlyList<GalleryColorSection> Sections { get; } = Load();

    private static IReadOnlyList<GalleryColorSection> Load()
    {
        using var stream = typeof(GalleryDesignColorCatalog).Assembly.GetManifestResourceStream(ResourceName) ??
            throw new InvalidOperationException($"Gallery color data '{ResourceName}' is missing.");
        return JsonSerializer.Deserialize<List<GalleryColorSection>>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("The Gallery color data was empty.");
    }
}
