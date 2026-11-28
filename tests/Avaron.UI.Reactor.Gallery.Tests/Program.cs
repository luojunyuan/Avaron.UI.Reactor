using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var catalogPath = Path.Combine(AppContext.BaseDirectory, "ControlsInfoData.json");
var routesPath = Path.Combine(AppContext.BaseDirectory, "GalleryPages.cs");
var catalog = JsonDocument.Parse(File.ReadAllText(catalogPath));
var pageNames = new HashSet<string>(StringComparer.Ordinal);
var categoryPageNames = new HashSet<string>(StringComparer.Ordinal);
var leafPageNames = new HashSet<string>(StringComparer.Ordinal);
var imagePaths = new HashSet<string>(StringComparer.Ordinal);
Collect(catalog.RootElement);

Require(pageNames.Count == 52, $"expected 52 page names from the pinned WPF Gallery catalog, found {pageNames.Count}");

var gallerySource = File.ReadAllText(routesPath);
var galleryRootSource = File.ReadAllText(Path.Combine(
    FindRepositoryRoot(AppContext.BaseDirectory),
    "samples", "Avaron.UI.Reactor.Gallery", "GalleryRoot.cs"));
var routePattern = new Regex("\\\"(?<page>[A-Za-z0-9]+Page)\\\"\\s*(?:=>|\\bor\\b)", RegexOptions.CultureInvariant);
var buildMethod = SliceBetween(gallerySource, "public static Element Build(", "private static Element BuildDashboard");
var sampleMethod = SliceBetween(gallerySource, "private static Element BuildSample(", "private static Element RadioOption");
var directRoutes = routePattern.Matches(buildMethod)
    .Select(static match => match.Groups["page"].Value)
    .ToHashSet(StringComparer.Ordinal);
var missingCategoryRoutes = categoryPageNames.Except(directRoutes, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
Require(missingCategoryRoutes.Length == 0, "missing explicit category routes: " + string.Join(", ", missingCategoryRoutes));
foreach (var pageName in new[] { "DashboardPage", "WhatsNewPage", "AllSamplesPage" })
{
    Require(directRoutes.Contains(pageName), "missing direct route for " + pageName);
}

var sampleRoutes = routePattern.Matches(sampleMethod)
    .Select(static match => match.Groups["page"].Value)
    .ToHashSet(StringComparer.Ordinal);
var samplePageNames = leafPageNames.Except(["DashboardPage", "WhatsNewPage", "AllSamplesPage"], StringComparer.Ordinal);
var missingSampleRoutes = samplePageNames.Except(sampleRoutes, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
Require(missingSampleRoutes.Length == 0, "missing dedicated sample implementations: " + string.Join(", ", missingSampleRoutes));
Require(directRoutes.Contains("MediaPage"), "missing the supplemental Media category route from the source app registration");
foreach (var pageName in new[] { "CanvasPage", "ImagePage" })
{
    Require(sampleRoutes.Contains(pageName), "missing supplemental media sample " + pageName);
}

var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
var galleryRoot = Path.Combine(repoRoot, "samples", "Avaron.UI.Reactor.Gallery");
var xamlFiles = Directory.EnumerateFiles(galleryRoot, "*", SearchOption.AllDirectories)
    .Where(static path => StringComparer.OrdinalIgnoreCase.Equals(Path.GetExtension(path), ".xaml"))
    .ToArray();
Require(xamlFiles.Length == 0, "the Avaron gallery must contain no XAML files: " + string.Join(", ", xamlFiles));

var galleryAssetPaths = Directory.EnumerateFiles(Path.Combine(galleryRoot, "Assets"), "*", SearchOption.AllDirectories)
    .Select(path => Path.GetRelativePath(galleryRoot, path).Replace(Path.DirectorySeparatorChar, '/'))
    .ToHashSet(StringComparer.OrdinalIgnoreCase);
var missingImages = imagePaths
    .Where(path => !galleryAssetPaths.Contains(path))
    .ToArray();
Require(missingImages.Length == 0, "catalog images missing from the code-only gallery: " + string.Join(", ", missingImages));

var upstreamGalleryRoot = Path.Combine(repoRoot, "upstream", "WPF-Samples", "Sample Applications", "WPFGallery");
var galleryCatalogSource = File.ReadAllText(Path.Combine(galleryRoot, "GalleryCatalog.cs"));
foreach (var catalogMarker in new[] { "UniqueId = \"Media\"", "PageName = \"MediaPage\"", "PageName = \"CanvasPage\"", "PageName = \"ImagePage\"" })
{
    Require(galleryCatalogSource.Contains(catalogMarker, StringComparison.Ordinal), "supplemental media catalog entry missing: " + catalogMarker);
}
foreach (var (catalogImageName, resourcePath) in new[]
{
    ("CheckBox.png", "Checkbox.png"),
    ("Listbox.png", "ListBox.png")
})
{
    Require(galleryCatalogSource.Contains($"{catalogImageName}\" => \"Assets/ControlImages/{resourcePath}", StringComparison.Ordinal),
        $"catalog image casing is not mapped for {catalogImageName}");
    Require(galleryAssetPaths.Contains("Assets/ControlImages/" + resourcePath),
        $"canonical image asset missing for {catalogImageName}");
}

var sourceViewsRoot = Path.Combine(upstreamGalleryRoot, "Views");
var upstreamViewClasses = Directory.EnumerateFiles(sourceViewsRoot, "*.xaml", SearchOption.AllDirectories)
    .Select(static path => (Path: path, Document: XDocument.Load(path)))
    .Where(static item => StringComparer.Ordinal.Equals(item.Document.Root?.Name.LocalName, "Page"))
    .Select(static item => item.Document.Root!.Attributes()
        .FirstOrDefault(static attribute => StringComparer.Ordinal.Equals(attribute.Name.LocalName, "Class"))?.Value)
    .Where(static name => !string.IsNullOrWhiteSpace(name))
    .Select(static name => name!.Split('.').Last())
    .ToHashSet(StringComparer.Ordinal);
var upstreamWindowClasses = Directory.EnumerateFiles(sourceViewsRoot, "*.xaml", SearchOption.AllDirectories)
    .Select(static path => XDocument.Load(path).Root)
    .Where(static root => StringComparer.Ordinal.Equals(root?.Name.LocalName, "Window"))
    .Select(static root => root!.Attributes()
        .FirstOrDefault(static attribute => StringComparer.Ordinal.Equals(attribute.Name.LocalName, "Class"))?.Value)
    .Where(static name => !string.IsNullOrWhiteSpace(name))
    .Select(static name => name!.Split('.').Last())
    .ToHashSet(StringComparer.Ordinal);
var supplementalPages = new HashSet<string>(StringComparer.Ordinal)
{
    "MediaPage", "CanvasPage", "ImagePage", "SettingsPage", "Page1", "Page2",
    "TextSection", "FillSection", "StrokeSection", "BackgroundSection", "SignalSection", "HighContrastSection"
};
var unrepresentedViews = upstreamViewClasses.Except(pageNames, StringComparer.Ordinal)
    .Except(supplementalPages, StringComparer.Ordinal)
    .Order(StringComparer.Ordinal)
    .ToArray();
Require(unrepresentedViews.Length == 0, "source Gallery pages not represented by a catalog route or embedded sample: " + string.Join(", ", unrepresentedViews));
Require(gallerySource.Contains("BuildSettings(state)", StringComparison.Ordinal), "the source SettingsPage has no C# implementation");
Require(gallerySource.Contains("CreateNavigationSamplePage1()", StringComparison.Ordinal) &&
        gallerySource.Contains("CreateNavigationSamplePage2()", StringComparison.Ordinal), "the source Page1/Page2 navigation sample is missing");
Require(gallerySource.Contains("new ReactorHost(new NavigationSampleComponent", StringComparison.Ordinal) &&
        !gallerySource.Contains("new TextBlock", StringComparison.Ordinal),
    "the source navigation pages render their sample content through Avaron UI Reactor");
Require(galleryRootSource.Contains("UseFocus(searchRef", StringComparison.Ordinal) &&
        galleryRootSource.Contains("UseAnnounce(pageTitleRef", StringComparison.Ordinal) &&
        galleryRootSource.Contains("elementRef: searchRef", StringComparison.Ordinal),
    "the gallery exercises WPF focus, live announcements, and generated element refs");
Require(upstreamWindowClasses.Contains("FrameWindow") && gallerySource.Contains("OpenFrameWindow", StringComparison.Ordinal),
    "the source FrameWindow sample is missing");
foreach (var section in new[] { "TextSection", "FillSection", "StrokeSection", "BackgroundSection", "SignalSection", "HighContrastSection" })
{
    Require(gallerySource.Contains($"\"{section}\" =>", StringComparison.Ordinal), "design guidance section is missing: " + section);
}

var upstreamCatalog = Path.Combine(upstreamGalleryRoot, "Models", "ControlsInfoData.json");
var galleryProject = File.ReadAllText(Path.Combine(galleryRoot, "Avaron.UI.Reactor.Gallery.csproj"));
Require(galleryProject.Contains("../../upstream/WPF-Samples/Sample Applications/WPFGallery/Models/ControlsInfoData.json", StringComparison.Ordinal) &&
        galleryProject.Contains("Avaron.UI.Reactor.Gallery.Models.ControlsInfoData.json", StringComparison.Ordinal) &&
        File.Exists(upstreamCatalog), "the gallery must embed its catalog from the pinned WPF-Samples submodule");

var upstreamAssetFiles = Directory.EnumerateFiles(Path.Combine(upstreamGalleryRoot, "Assets"), "*", SearchOption.AllDirectories)
    .Select(path => Path.GetRelativePath(upstreamGalleryRoot, path))
    .ToArray();
var missingAssets = upstreamAssetFiles
    .Select(relativePath => Path.Combine(galleryRoot, relativePath))
    .Where(path => !File.Exists(path))
    .ToArray();
Require(missingAssets.Length == 0, "assets omitted from the pinned WPF Gallery source: " + string.Join(", ", missingAssets));
var changedAssets = upstreamAssetFiles
    .Where(relativePath => !File.ReadAllBytes(Path.Combine(upstreamGalleryRoot, relativePath))
        .SequenceEqual(File.ReadAllBytes(Path.Combine(galleryRoot, relativePath))))
    .ToArray();
Require(changedAssets.Length == 0, "source assets differ from the pinned WPF Gallery commit: " + string.Join(", ", changedAssets));

Console.WriteLine($"PASS: {pageNames.Count} catalog pages, {supplementalPages.Count} supplemental source views, and {samplePageNames.Count() + 2} dedicated samples are represented in C#; {imagePaths.Count} catalog images resolve; all {upstreamAssetFiles.Length} source assets match the pinned commit; the gallery contains no XAML.");

void Collect(JsonElement node)
{
    if (node.ValueKind == JsonValueKind.Array)
    {
        foreach (var child in node.EnumerateArray())
        {
            Collect(child);
        }

        return;
    }

    if (node.ValueKind != JsonValueKind.Object)
    {
        return;
    }

    if (node.TryGetProperty("PageName", out var pageName) && pageName.ValueKind == JsonValueKind.String)
    {
        var name = pageName.GetString()!;
        if (!pageNames.Add(name))
        {
            throw new InvalidOperationException("Duplicate page name in the pinned catalog: " + name);
        }

        var hasItems = node.TryGetProperty("Items", out var children) && children.ValueKind == JsonValueKind.Array && children.GetArrayLength() > 0;
        if (hasItems)
        {
            categoryPageNames.Add(name);
        }
        else
        {
            leafPageNames.Add(name);
        }
    }

    if (node.TryGetProperty("ImagePath", out var imagePath) && imagePath.ValueKind == JsonValueKind.String)
    {
        imagePaths.Add(imagePath.GetString()!);
    }

    if (node.TryGetProperty("Items", out var items))
    {
        Collect(items);
    }
}

static string SliceBetween(string source, string startMarker, string endMarker)
{
    var start = source.IndexOf(startMarker, StringComparison.Ordinal);
    if (start < 0)
    {
        throw new InvalidOperationException("Could not find source marker: " + startMarker);
    }

    start += startMarker.Length;
    var end = source.IndexOf(endMarker, start, StringComparison.Ordinal);
    if (end < 0)
    {
        throw new InvalidOperationException("Could not find source marker: " + endMarker);
    }

    return source[start..end];
}

static string FindRepositoryRoot(string startPath)
{
    var directory = new DirectoryInfo(startPath);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, ".gitmodules")))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    throw new DirectoryNotFoundException("Could not find the repository root from " + startPath);
}

static void Require(bool condition, string failure)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + failure);
    }
}
