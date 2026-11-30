using System.Globalization;
using System.Text.Json;

namespace Avaron.UI.Reactor.Gallery;

internal sealed record GalleryIconInfo(string Code, string Name, IReadOnlyList<string> Tags)
{
    public string Character => char.ConvertFromUtf32(int.Parse(Code, NumberStyles.HexNumber, CultureInfo.InvariantCulture));

    public string CodeGlyph => "\\x" + Code;

    public string TextGlyph => "&#x" + Code + ";";
}

internal static class GalleryIconCatalog
{
    private const string ResourceName = "Avaron.UI.Reactor.Gallery.Models.IconsData.json";

    public static IReadOnlyList<GalleryIconInfo> All { get; } = Load();

    private static IReadOnlyList<GalleryIconInfo> Load()
    {
        using var stream = typeof(GalleryIconCatalog).Assembly.GetManifestResourceStream(ResourceName) ??
            throw new InvalidOperationException($"Gallery icon data '{ResourceName}' is missing.");
        return JsonSerializer.Deserialize<List<GalleryIconInfo>>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("The Gallery icon data was empty.");
    }
}
