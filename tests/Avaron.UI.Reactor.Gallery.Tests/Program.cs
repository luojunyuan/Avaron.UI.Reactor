using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
var galleryRoot = Path.Combine(repoRoot, "samples", "Avaron.UI.Reactor.Gallery");
var projectPath = Path.Combine(galleryRoot, "Avaron.UI.Reactor.Gallery.csproj");
var project = XDocument.Load(projectPath);
var projectText = File.ReadAllText(projectPath);
var sourceFiles = Directory.EnumerateFiles(galleryRoot, "*", SearchOption.AllDirectories)
    .Where(path => !Path.GetRelativePath(galleryRoot, path)
        .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        .Any(static part => part is "bin" or "obj"))
    .ToArray();
var csharpFiles = sourceFiles.Where(static path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToArray();
var projectSource = string.Join(Environment.NewLine, csharpFiles.Select(File.ReadAllText));

Require(projectText.Contains("<EnableDefaultPageItems>false</EnableDefaultPageItems>", StringComparison.Ordinal),
    "the Gallery explicitly disables WPF SDK default Page/XAML items");
Require(!projectText.Contains("upstream", StringComparison.OrdinalIgnoreCase) &&
        !project.Descendants().Any(static element => element.Name.LocalName is "Page" or "ApplicationDefinition"),
    "the Gallery project does not compile upstream or local XAML/Page items");
Require(!sourceFiles.Any(static path => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".xaml.cs", StringComparison.OrdinalIgnoreCase)),
    "the Gallery source tree contains no XAML files or XAML code-behind");
Require(!projectSource.Contains("WPFGallery", StringComparison.Ordinal) &&
        !projectSource.Contains("XamlReader", StringComparison.Ordinal) &&
        !projectSource.Contains("Application.LoadComponent", StringComparison.Ordinal),
    "the Gallery runtime does not reference upstream pages or load XAML at runtime");
Require(projectSource.Contains("class GalleryRoot : Component", StringComparison.Ordinal) &&
        projectSource.Contains("new ReactorHost(new GalleryRoot())", StringComparison.Ordinal) &&
        projectSource.Contains("class GalleryPages", StringComparison.Ordinal),
    "the Gallery window, root, and page renderer are mounted as Reactor components");

var samplePath = Path.Combine(galleryRoot, "Models", "GalleryCodeSamples.json");
var samples = JsonSerializer.Deserialize<List<GallerySample>>(File.ReadAllText(samplePath),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
Require(samples.Count == 77, $"expected 77 copyable C# examples, found {samples.Count}");

var catalogPath = Path.Combine(galleryRoot, "Models", "ControlsInfoData.json");
using var catalogDocument = JsonDocument.Parse(File.ReadAllText(catalogPath));
var catalogPages = new HashSet<string>(StringComparer.Ordinal);
CollectPages(catalogDocument.RootElement, catalogPages);
Require(catalogPages.Contains("CanvasPage"), "the Canvas sample is reachable from the local Gallery navigation catalog");
Require(catalogPages.Contains("CalendarPage") && catalogPages.Contains("DatePickerPage"),
    "Calendar and DatePicker examples are reachable from the local Gallery navigation catalog");

var galleryPagesSource = File.ReadAllText(Path.Combine(galleryRoot, "GalleryPages.cs"));
var samplePages = samples.Select(static sample => sample.PageName)
    .Distinct(StringComparer.Ordinal)
    .ToArray();
foreach (var pageName in samplePages)
{
    Require(catalogPages.Contains(pageName), $"sample page '{pageName}' is present in the local navigation catalog");
    Require(galleryPagesSource.Contains($"\"{pageName}\"", StringComparison.Ordinal),
        $"sample page '{pageName}' has a dedicated Reactor preview route");
}

var directWpfControlTypes = new HashSet<string>(StringComparer.Ordinal)
{
    "Button", "CheckBox", "RadioButton", "TextBox", "TextBlock", "Border", "Grid", "StackPanel",
    "WrapPanel", "Canvas", "DockPanel", "ItemsControl", "ListBox", "ListView", "TreeView", "ComboBox",
    "ComboBoxItem", "DataGrid", "Frame", "Page", "TabControl", "TabItem", "Menu", "MenuItem", "Image",
    "Slider", "PasswordBox", "RichTextBox", "Calendar", "DatePicker", "ProgressBar", "Expander", "GroupBox",
    "Label", "Hyperlink", "ResizeGrip", "ToolTip"
};
var galleryTrees = csharpFiles.Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path)).ToArray();
var galleryConstructsNativeControlsDirectly = galleryTrees
    .SelectMany(static tree => tree.GetRoot().DescendantNodes())
    .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ObjectCreationExpressionSyntax>()
    .Select(static creation => creation.Type.ToString().Split('.').Last())
    .Any(directWpfControlTypes.Contains);
Require(!galleryConstructsNativeControlsDirectly,
    "Gallery page and preview visual trees are composed through Reactor elements and builders");

var xmlTagPattern = new Regex(@"(?m)^\s*</?[A-Za-z][A-Za-z0-9_.:-]*(?:\s+[^<>]*)?/?>\s*$", RegexOptions.CultureInvariant);
foreach (var sample in samples)
{
    Require(!string.IsNullOrWhiteSpace(sample.PageName) && !string.IsNullOrWhiteSpace(sample.Header),
        $"sample metadata is complete for '{sample.PageName}'");
    Require(sample.Code.Contains("using Avaron.UI.Reactor;", StringComparison.Ordinal) &&
            sample.Code.Contains(": Component", StringComparison.Ordinal),
        $"'{sample.Header}' is presented as an Avaron.UI.Reactor component");
    Require(!sample.Code.Contains("WPFGallery", StringComparison.Ordinal) &&
            !sample.Code.Contains(".xaml", StringComparison.OrdinalIgnoreCase) &&
            !sample.Code.Contains("XamlCode", StringComparison.OrdinalIgnoreCase) &&
            !sample.Code.Contains("xmlns:", StringComparison.OrdinalIgnoreCase) &&
            !xmlTagPattern.IsMatch(sample.Code),
        $"'{sample.Header}' contains only C# and no XAML markup or upstream references");

    var syntaxTree = CSharpSyntaxTree.ParseText(sample.Code,
        new CSharpParseOptions(LanguageVersion.Preview), path: $"{sample.PageName}/{sample.Header}.cs");
    var syntaxErrors = syntaxTree.GetDiagnostics()
        .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .ToArray();
    Require(syntaxErrors.Length == 0,
        $"'{sample.Header}' parses as C#: {string.Join(" | ", syntaxErrors.Select(static error => error.ToString()))}");

    var constructsNativeControlsDirectly = syntaxTree.GetRoot()
        .DescendantNodes()
        .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ObjectCreationExpressionSyntax>()
        .Select(static creation => creation.Type.ToString().Split('.').Last())
        .Any(directWpfControlTypes.Contains);
    Require(!constructsNativeControlsDirectly,
        $"'{sample.Header}' builds its visual tree through Reactor elements instead of direct WPF control constructors");
}

var requiredSamples = new[] { "CalendarPage", "DatePickerPage", "CanvasPage" };
foreach (var pageName in requiredSamples)
{
    Require(samples.Any(sample => StringComparer.Ordinal.Equals(sample.PageName, pageName)),
        $"the '{pageName}' page has a C# Reactor sample");
}

Console.WriteLine($"Gallery Reactor contract passed: {samples.Count} C# examples across {samplePages.Length} pages; no Gallery XAML is compiled or loaded.");

static void CollectPages(JsonElement element, ISet<string> pages)
{
    if (element.ValueKind == JsonValueKind.Array)
    {
        foreach (var child in element.EnumerateArray())
        {
            CollectPages(child, pages);
        }

        return;
    }

    if (element.ValueKind != JsonValueKind.Object)
    {
        return;
    }

    if (element.TryGetProperty("PageName", out var pageName) && pageName.ValueKind == JsonValueKind.String)
    {
        pages.Add(pageName.GetString()!);
    }

    if (element.TryGetProperty("Items", out var items))
    {
        CollectPages(items, pages);
    }
}

static string FindRepositoryRoot(string start)
{
    var directory = new DirectoryInfo(start);
    while (directory is not null)
    {
        if (Directory.Exists(Path.Combine(directory.FullName, "samples", "Avaron.UI.Reactor.Gallery")) &&
            Directory.Exists(Path.Combine(directory.FullName, "src", "Avaron.UI.Reactor")))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    throw new DirectoryNotFoundException($"Could not locate repository root from '{start}'.");
}

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

internal sealed record GallerySample(string PageName, string Header, string Code);