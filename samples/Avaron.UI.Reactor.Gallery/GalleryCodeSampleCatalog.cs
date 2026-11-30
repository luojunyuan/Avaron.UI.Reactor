using System.Text.Json;

namespace Avaron.UI.Reactor.Gallery;

internal sealed record GalleryCodeSample(string PageName, string Header, string Code);

internal static class GalleryCodeSampleCatalog
{
    private const string ResourceName = "Avaron.UI.Reactor.Gallery.Models.GalleryCodeSamples.json";
    private static readonly IReadOnlyList<GalleryCodeSample> Samples = Load();

    public static IReadOnlyList<GalleryCodeSample> ForPage(string pageName)
    {
        var samples = Samples.Where(sample => StringComparer.Ordinal.Equals(sample.PageName, pageName)).ToArray();
        if (!StringComparer.Ordinal.Equals(pageName, "MessageBoxPage"))
        {
            return samples;
        }

        string[] upstreamOrder =
        [
            "Simple MessageBox",
            "MessageBox with Custom Title and Description",
            "MessageBox with Different Buttons",
            "MessageBox with Different Images",
            "Information, Error, and Warning MessageBox",
            "MessageBox with Custom Default Button"
        ];
        return samples
            .OrderBy(sample => Array.IndexOf(upstreamOrder, sample.Header))
            .ToArray();
    }

    public static IReadOnlyList<GalleryCodeSample> All => Samples;

    private static IReadOnlyList<GalleryCodeSample> Load()
    {
        using var stream = typeof(GalleryCodeSampleCatalog).Assembly.GetManifestResourceStream(ResourceName) ??
            throw new InvalidOperationException($"Embedded Reactor code samples '{ResourceName}' are missing.");
        return JsonSerializer.Deserialize<List<GalleryCodeSample>>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("The Reactor code sample catalog was empty.");
    }
}
