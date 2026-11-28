using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
var galleryRoot = Path.Combine(repoRoot, "samples", "Avaron.UI.Reactor.Gallery");
var upstreamGalleryRoot = Path.Combine(repoRoot, "upstream", "WPF-Samples", "Sample Applications", "WPFGallery");
var catalogPath = Path.Combine(upstreamGalleryRoot, "Models", "ControlsInfoData.json");
var catalog = JsonDocument.Parse(File.ReadAllText(catalogPath));
var pageNames = new HashSet<string>(StringComparer.Ordinal);
var categoryPageNames = new HashSet<string>(StringComparer.Ordinal);
var leafPageNames = new HashSet<string>(StringComparer.Ordinal);
var imagePaths = new HashSet<string>(StringComparer.Ordinal);
Collect(catalog.RootElement);

Require(pageNames.Count == 52, $"expected 52 page names from the pinned WPF Gallery catalog, found {pageNames.Count}");

var galleryProject = File.ReadAllText(Path.Combine(galleryRoot, "Avaron.UI.Reactor.Gallery.csproj"));
Require(galleryProject.Contains("<Page Include=\"../../upstream/WPF-Samples/Sample Applications/WPFGallery/Views/**/*.xaml\"", StringComparison.Ordinal),
    "the WPF SDK compiles every source view from the pinned Gallery submodule");
Require(galleryProject.Contains("<Page Include=\"../../upstream/WPF-Samples/Sample Applications/WPFGallery/Controls/*.xaml\"", StringComparison.Ordinal),
    "the WPF SDK compiles the upstream Gallery controls");
Require(galleryProject.Contains("<Page Include=\"../../upstream/WPF-Samples/Sample Applications/WPFGallery/Resources/*.xaml\"", StringComparison.Ordinal),
    "the WPF SDK compiles the source theme and template dictionaries");
Require(galleryProject.Contains("Views/**/*.xaml.cs", StringComparison.Ordinal) &&
        galleryProject.Contains("Controls/*.xaml.cs", StringComparison.Ordinal),
    "source view and control code-behind files are compiled with their XAML");
Require(galleryProject.Contains("Microsoft.Xaml.Behaviors.Wpf", StringComparison.Ordinal),
    "source pages that use WPF behaviors have their required package");
Require(galleryProject.Contains("WPFGallery.Models.ControlsInfoData.json", StringComparison.Ordinal),
    "the upstream catalog is embedded under the resource name consumed by the Gallery catalog loader");

var sourceViewsRoot = Path.Combine(upstreamGalleryRoot, "Views");
var sourceViewFiles = Directory.EnumerateFiles(sourceViewsRoot, "*.xaml", SearchOption.AllDirectories).ToArray();
var sourceViewRoots = sourceViewFiles.Select(path => (Path: path, Root: XDocument.Load(path).Root!)).ToArray();
var sourcePageClasses = sourceViewRoots
    .Where(static item => StringComparer.Ordinal.Equals(item.Root.Name.LocalName, "Page"))
    .Select(static item => ReadClassName(item.Root))
    .Where(static name => name is not null)
    .Select(static name => name!.Split('.').Last())
    .ToHashSet(StringComparer.Ordinal);
var sourceWindowClasses = sourceViewRoots
    .Where(static item => StringComparer.Ordinal.Equals(item.Root.Name.LocalName, "Window"))
    .Select(static item => ReadClassName(item.Root))
    .Where(static name => name is not null)
    .Select(static name => name!.Split('.').Last())
    .ToHashSet(StringComparer.Ordinal);
var missingSourcePages = pageNames.Except(sourcePageClasses, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
Require(missingSourcePages.Length == 0,
    "every catalog page has a source Page class: " + string.Join(", ", missingSourcePages));
Require(sourcePageClasses.Count == 64, $"expected 64 source Page classes, found {sourcePageClasses.Count}");
Require(sourceWindowClasses.Contains("FrameWindow"), "the source FrameWindow exists in the pinned Views tree");

foreach (var (path, root) in sourceViewRoots)
{
    if (ReadClassName(root) is not null)
    {
        Require(File.Exists(Path.ChangeExtension(path, ".xaml.cs")),
            "missing source code-behind for " + Path.GetRelativePath(upstreamGalleryRoot, path));
    }
}

var supplementalPages = new HashSet<string>(StringComparer.Ordinal)
{
    "MediaPage", "CanvasPage", "ImagePage", "SettingsPage", "Page1", "Page2",
    "TextSection", "FillSection", "StrokeSection", "BackgroundSection", "SignalSection", "HighContrastSection"
};
var unrepresentedViews = sourcePageClasses.Except(pageNames, StringComparer.Ordinal)
    .Except(supplementalPages, StringComparer.Ordinal)
    .Order(StringComparer.Ordinal)
    .ToArray();
Require(unrepresentedViews.Length == 0,
    "source pages are either navigable catalog entries or explicitly included supplemental pages: " + string.Join(", ", unrepresentedViews));

var galleryPagesSource = File.ReadAllText(Path.Combine(galleryRoot, "GalleryPages.cs"));
var galleryRootSource = File.ReadAllText(Path.Combine(galleryRoot, "GalleryRoot.cs"));
var galleryViewModelsSource = File.ReadAllText(Path.Combine(galleryRoot, "GalleryViewModels.cs"));
var upstreamAppSource = File.ReadAllText(Path.Combine(upstreamGalleryRoot, "App.xaml.cs"));
Require(galleryPagesSource.Contains("viewModels.GetPage(pageName)", StringComparison.Ordinal) &&
        galleryPagesSource.Contains("new WpfNativeInstanceElement(page)", StringComparison.Ordinal) &&
        galleryPagesSource.Contains("Key = pageName", StringComparison.Ordinal),
    "each source page is mounted as a keyed native WPF visual inside the Reactor tree");
Require(galleryRootSource.Contains("GalleryPages.Build(selectedEntry, _viewModels)", StringComparison.Ordinal) &&
        galleryRootSource.Contains("UseAnnounce(pageTitleRef", StringComparison.Ordinal),
    "the Reactor shell navigates source views and announces the active page title");
Require(galleryViewModelsSource.Contains("candidate.Name", StringComparison.Ordinal) &&
        galleryViewModelsSource.Contains("typeof(Page).IsAssignableFrom(candidate)", StringComparison.Ordinal) &&
        galleryViewModelsSource.Contains("SetNavigation", StringComparison.Ordinal) &&
        galleryRootSource.Contains("NavigateToPage", StringComparison.Ordinal),
    "the source page store resolves compiled source Page types by name, instantiates code-behind, and connects navigation");

var upstreamSingletonPages = Regex.Matches(upstreamAppSource, @"services\.AddSingleton<([A-Za-z0-9_]+Page)>\(\)")
    .Cast<Match>()
    .Select(static match => match.Groups[1].Value)
    .ToHashSet(StringComparer.Ordinal);
var gallerySingletonPagesMatch = Regex.Match(galleryViewModelsSource, @"SingletonPageNames\s*=\s*\[(?<items>[^\]]*)\]");
var gallerySingletonPages = Regex.Matches(gallerySingletonPagesMatch.Groups["items"].Value, @"""([A-Za-z0-9_]+Page)""")
    .Cast<Match>()
    .Select(static match => match.Groups[1].Value)
    .ToHashSet(StringComparer.Ordinal);
Require(gallerySingletonPagesMatch.Success && upstreamSingletonPages.SetEquals(gallerySingletonPages),
    "the Gallery page store mirrors the source app's singleton page registrations");
Require(galleryViewModelsSource.Contains("SetActivePage(string pageName)", StringComparison.Ordinal) &&
        galleryViewModelsSource.Contains("_pages.Remove(cachedPageName)", StringComparison.Ordinal) &&
        galleryViewModelsSource.Contains("_items.Remove(cachedPageName)", StringComparison.Ordinal),
    "transient source pages and view models are released when navigation changes");
Require(galleryViewModelsSource.Contains("FocusNavigationDirection.First", StringComparison.Ordinal) &&
        galleryRootSource.Contains("RequestPageFocus(adjustFocus)", StringComparison.Ordinal),
    "navigation restores the source Gallery's focus-first behavior");

var reconcilerSource = File.ReadAllText(Path.Combine(repoRoot, "src", "Avaron.UI.Reactor", "Core", "Reconciler.cs"));
Require(reconcilerSource.Contains("WpfNativeInstanceElement native => native.Instance", StringComparison.Ordinal) &&
        reconcilerSource.Contains("if (node.Element is WpfNativeInstanceElement)", StringComparison.Ordinal),
    "the reconciler mounts native pages without rebuilding their WPF-generated visual tree");

var galleryProgram = File.ReadAllText(Path.Combine(galleryRoot, "Program.cs"));
foreach (var resourcePath in new[]
{
    "Resources/PageStyles.xaml", "Resources/Templates.xaml", "Controls/ControlExample.xaml",
    "Controls/PageHeader.xaml", "Controls/ColorPageExample.xaml", "Controls/ColorTile.xaml"
})
{
    Require(galleryProgram.Contains(resourcePath, StringComparison.Ordinal), "source resource dictionary is loaded: " + resourcePath);
}

var localXamlFiles = Directory.EnumerateFiles(galleryRoot, "*.xaml", SearchOption.AllDirectories)
    .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(static part => part is "obj" or "bin"))
    .ToArray();
Require(localXamlFiles.Length == 0,
    "Gallery markup comes from the pinned upstream submodule rather than copied or drifted local XAML: " + string.Join(", ", localXamlFiles));

var galleryAssetPaths = Directory.EnumerateFiles(Path.Combine(galleryRoot, "Assets"), "*", SearchOption.AllDirectories)
    .Select(path => Path.GetRelativePath(galleryRoot, path).Replace(Path.DirectorySeparatorChar, '/'))
    .ToHashSet(StringComparer.OrdinalIgnoreCase);
var missingImages = imagePaths.Where(path => !galleryAssetPaths.Contains(path)).ToArray();
Require(missingImages.Length == 0, "catalog images missing from the Gallery assets: " + string.Join(", ", missingImages));

var galleryCatalogSource = File.ReadAllText(Path.Combine(galleryRoot, "GalleryCatalog.cs"));
Require(galleryCatalogSource.Contains("JsonSerializer.Deserialize<List<GalleryEntry>>(stream", StringComparison.Ordinal) &&
        !galleryCatalogSource.Contains("UniqueId = \"Media\"", StringComparison.Ordinal) &&
        !galleryCatalogSource.Contains("PageName = \"CanvasPage\"", StringComparison.Ordinal),
    "navigation uses the pinned source catalog without adding routes absent from the source Gallery");
foreach (var (catalogImageName, resourcePath) in new[]
{
    ("CheckBox.png", "Checkbox.png"),
    ("Listbox.png", "ListBox.png")
})
{
    Require(galleryCatalogSource.Contains($"{catalogImageName}\" => \"Assets/ControlImages/{resourcePath}", StringComparison.Ordinal),
        $"catalog image casing is mapped for {catalogImageName}");
    Require(galleryAssetPaths.Contains("Assets/ControlImages/" + resourcePath),
        $"canonical image asset is present for {catalogImageName}");
}

var upstreamAssetFiles = Directory.EnumerateFiles(Path.Combine(upstreamGalleryRoot, "Assets"), "*", SearchOption.AllDirectories)
    .Select(path => Path.GetRelativePath(upstreamGalleryRoot, path))
    .ToArray();
var missingAssets = upstreamAssetFiles.Select(relativePath => Path.Combine(galleryRoot, relativePath))
    .Where(path => !File.Exists(path))
    .ToArray();
Require(missingAssets.Length == 0, "assets omitted from the pinned WPF Gallery source: " + string.Join(", ", missingAssets));
var changedAssets = upstreamAssetFiles
    .Where(relativePath => !File.ReadAllBytes(Path.Combine(upstreamGalleryRoot, relativePath))
        .SequenceEqual(File.ReadAllBytes(Path.Combine(galleryRoot, relativePath))))
    .ToArray();
Require(changedAssets.Length == 0, "source assets differ from the pinned WPF Gallery commit: " + string.Join(", ", changedAssets));

Console.WriteLine($"PASS: {pageNames.Count} catalog pages; {sourcePageClasses.Count} source Page classes and {sourceWindowClasses.Count} source Window classes are compiled; {imagePaths.Count} catalog images resolve; all {upstreamAssetFiles.Length} source assets match the pinned commit.");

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

static string? ReadClassName(XElement root) =>
    root.Attributes().FirstOrDefault(static attribute => StringComparer.Ordinal.Equals(attribute.Name.LocalName, "Class"))?.Value;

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
