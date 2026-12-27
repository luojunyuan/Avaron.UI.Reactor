using System.Text.Json;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
var galleryRoot = Path.Combine(repoRoot, "samples", "Avaron.UI.Reactor.Gallery");
var projectPath = Path.Combine(galleryRoot, "Avaron.UI.Reactor.Gallery.csproj");
var project = XDocument.Load(projectPath);
var sourceFiles = Directory.EnumerateFiles(galleryRoot, "*", SearchOption.AllDirectories)
    .Where(path => !Path.GetRelativePath(galleryRoot, path)
        .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        .Any(static part => part is "bin" or "obj"))
    .ToArray();
var csharpFiles = sourceFiles.Where(static path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToArray();
var galleryTrees = csharpFiles
    .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path))
    .ToArray();

Require(project.Descendants().Any(static element =>
        element.Name.LocalName == "EnableDefaultPageItems" &&
        string.Equals(element.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase)),
    "the Gallery explicitly disables WPF SDK default Page/XAML items");
Require(!project.Descendants().Any(static element => element.Name.LocalName is "Page" or "ApplicationDefinition") &&
        !project.Descendants("ProjectReference").Attributes("Include").Any(static attribute =>
            attribute.Value.Contains("WPFGallery", StringComparison.OrdinalIgnoreCase)),
    "the Gallery project does not compile upstream or local XAML/Page items");
Require(!sourceFiles.Any(static path => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".xaml.cs", StringComparison.OrdinalIgnoreCase)),
    "the Gallery source tree contains no XAML files or XAML code-behind");
Require(!galleryTrees.Any(tree => ContainsIdentifier(tree, "WPFGallery")) &&
        !galleryTrees.Any(tree => ContainsIdentifier(tree, "XamlReader")) &&
        !galleryTrees.Any(tree => ContainsInvocationNamed(tree, "LoadComponent")),
    "the Gallery runtime does not reference upstream pages or load XAML at runtime");
Require(galleryTrees.Any(tree => HasComponentClass(tree, "GalleryRoot")) &&
        galleryTrees.Any(HasGalleryHostRoot) &&
        galleryTrees.Any(tree => HasClass(tree, "GalleryPages")),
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

var samplePages = samples.Select(static sample => sample.PageName)
    .Distinct(StringComparer.Ordinal)
    .ToArray();
foreach (var pageName in samplePages)
{
    Require(catalogPages.Contains(pageName), $"sample page '{pageName}' is present in the local navigation catalog");
    Require(galleryTrees.Any(tree => HasPreviewRoute(tree, pageName)),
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
var galleryConstructsNativeControlsDirectly = galleryTrees
    .SelectMany(static tree => tree.GetRoot().DescendantNodes())
    .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ObjectCreationExpressionSyntax>()
    // A transient Frame used by the navigation-window demo is an interop host;
    // inspect only methods that build Reactor Element visual trees.
    .Where(static creation => creation.FirstAncestorOrSelf<MethodDeclarationSyntax>() is
        { ReturnType: IdentifierNameSyntax returnType } &&
        StringComparer.Ordinal.Equals(returnType.Identifier.ValueText, "Element"))
    .Select(static creation => creation.Type.ToString().Split('.').Last())
    .Any(directWpfControlTypes.Contains);
Require(!galleryConstructsNativeControlsDirectly,
    "Gallery page and preview visual trees are composed through Reactor elements and builders");

foreach (var sample in samples)
{
    Require(!string.IsNullOrWhiteSpace(sample.PageName) && !string.IsNullOrWhiteSpace(sample.Header),
        $"sample metadata is complete for '{sample.PageName}'");
    var syntaxTree = CSharpSyntaxTree.ParseText(sample.Code,
        new CSharpParseOptions(LanguageVersion.Preview), path: $"{sample.PageName}/{sample.Header}.cs");
    Require(HasUsingDirective(syntaxTree, "Avaron.UI.Reactor") &&
            HasComponentClass(syntaxTree, "ExampleComponent"),
        $"'{sample.Header}' is presented as an Avaron.UI.Reactor component");
    Require(!syntaxTree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>().Any(identifier =>
                identifier.Identifier.ValueText is "WPFGallery" or "XamlCode" or "XamlReader") &&
            !syntaxTree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>()
                .Where(static literal => literal.IsKind(SyntaxKind.StringLiteralExpression))
                .Any(static literal => literal.Token.ValueText.Contains(".xaml", StringComparison.OrdinalIgnoreCase) ||
                    literal.Token.ValueText.Contains("xmlns:", StringComparison.OrdinalIgnoreCase)),
        $"'{sample.Header}' contains only C# and no XAML markup or upstream references");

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

static bool HasClass(SyntaxTree tree, string className) =>
    tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Any(declaration =>
        StringComparer.Ordinal.Equals(declaration.Identifier.ValueText, className));

static bool HasComponentClass(SyntaxTree tree, string className) =>
    tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Any(declaration =>
        StringComparer.Ordinal.Equals(declaration.Identifier.ValueText, className) &&
        declaration.BaseList?.Types.Any(type => SimpleName(type.Type) == "Component") == true &&
        declaration.Members.OfType<MethodDeclarationSyntax>().Any(method =>
            StringComparer.Ordinal.Equals(method.Identifier.ValueText, "Render")));

static bool HasGalleryHostRoot(SyntaxTree tree) =>
    tree.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Any(creation =>
        SimpleName(creation.Type) == "ReactorHost" &&
        creation.ArgumentList?.Arguments.Any(argument =>
            argument.Expression is ObjectCreationExpressionSyntax rootCreation &&
            SimpleName(rootCreation.Type) == "GalleryRoot") == true);

static bool ContainsIdentifier(SyntaxTree tree, string identifier) =>
    tree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>().Any(name =>
        StringComparer.Ordinal.Equals(name.Identifier.ValueText, identifier));

static bool ContainsInvocationNamed(SyntaxTree tree, string methodName) =>
    tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
        invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
        StringComparer.Ordinal.Equals(memberAccess.Name.Identifier.ValueText, methodName));

static bool HasUsingDirective(SyntaxTree tree, string namespaceName) =>
    tree.GetRoot().DescendantNodes().OfType<UsingDirectiveSyntax>().Any(usingDirective =>
        StringComparer.Ordinal.Equals(usingDirective.Name?.ToString(), namespaceName));

static bool HasPreviewRoute(SyntaxTree tree, string pageName) =>
    tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Any(method =>
        StringComparer.Ordinal.Equals(method.Identifier.ValueText, "BuildPreview") &&
        method.DescendantNodes().OfType<SwitchExpressionArmSyntax>().Any(arm =>
            arm.Pattern.DescendantTokens().Any(token =>
                token.IsKind(SyntaxKind.StringLiteralToken) &&
                StringComparer.Ordinal.Equals(token.ValueText, pageName))));

static string SimpleName(TypeSyntax type) => type switch
{
    IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
    GenericNameSyntax generic => generic.Identifier.ValueText,
    QualifiedNameSyntax qualified => SimpleName(qualified.Right),
    AliasQualifiedNameSyntax alias => SimpleName(alias.Name),
    _ => type.ToString().Split('.').Last()
};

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
