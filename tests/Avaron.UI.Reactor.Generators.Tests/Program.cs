using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Avaron.UI.Reactor.Generators;
using Avaron.UI.Reactor.Generators.Localization;

var syntaxTree = CSharpSyntaxTree.ParseText(CreateTestSource());
var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
    .Split(Path.PathSeparator)
    .Select(path => MetadataReference.CreateFromFile(path));
var compilation = CSharpCompilation.Create(
    "WpfFactoryGeneratorFixture",
    [syntaxTree],
    references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

GeneratorDriver driver = CSharpGeneratorDriver.Create(new WpfControlFactoryGenerator());
driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var generatedCompilation, out var driverDiagnostics);

var generated = driver.GetRunResult().Results.Single().GeneratedSources.Single().SourceText.ToString();
Require(generated.Contains("WpfButton", StringComparison.Ordinal), "factory method was generated");
Require(generated.Contains("WpfCustomControl", StringComparison.Ordinal) &&
        generated.Contains("CustomControl.LabelProperty", StringComparison.Ordinal),
    "third-party WPF controls can opt into generated typed factories");
Require(generated.Contains("Button.ContentProperty", StringComparison.Ordinal), "local dependency property was generated");
Require(generated.Contains("Control.IsEnabledProperty", StringComparison.Ordinal), "inherited dependency property was generated");
Require(generated.Contains("GetProperty(nameof(global::System.Windows.Controls.Button.Label))", StringComparison.Ordinal), "selected CLR property was generated:\n" + generated);
Require(generated.Contains("GetEvent(nameof(global::System.Windows.Controls.ButtonBase.Click))", StringComparison.Ordinal), "event subscription was generated from the declaring owner");
Require(generated.Contains("CallerFilePath]", StringComparison.Ordinal) &&
        generated.Contains("CallerLineNumber]", StringComparison.Ordinal) &&
        generated.Contains("Source = new global::Avaron.UI.Reactor.Diagnostics.SourceLocation(sourceFilePath, sourceLine)", StringComparison.Ordinal),
    "generated WPF factories retain the call site's source file and line");
Require(!generated.Contains("ReadOnlyProperty", StringComparison.Ordinal), "read-only dependency properties were excluded");

var errors = generatedCompilation.GetDiagnostics()
    .Concat(driverDiagnostics)
    .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
    .ToArray();
if (errors.Length > 0)
{
    throw new InvalidOperationException("Generated compilation failed:\n" + string.Join(Environment.NewLine, errors.Select(static error => error.ToString())));
}

Console.WriteLine("PASS: WPF control factory generation and generated source compilation.");
VerifyDuplicateFactoryDiagnostic();
Console.WriteLine("PASS: duplicate generated factory names are rejected with a diagnostic.");
VerifyLocalizationGenerator();
Console.WriteLine("PASS: .resw localization key generation, locale diagnostics, and generated source compilation.");
VerifySourceMapGenerator();
Console.WriteLine("PASS: factory call-site source-map generation and generated source compilation.");

static void Require(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + description);
    }
}

static void VerifyLocalizationGenerator()
{
    var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
        .Split(Path.PathSeparator)
        .Select(path => MetadataReference.CreateFromFile(path));
    var syntaxTree = CSharpSyntaxTree.ParseText("""
namespace Avaron.UI.Reactor.Localization
{
    public readonly record struct MessageKey(string Namespace, string Key);
}
""");
    var compilation = CSharpCompilation.Create(
        "LocalizationGeneratorFixture",
        [syntaxTree],
        references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    var additionalTexts = ImmutableArray.Create<AdditionalText>(
        new InMemoryAdditionalText("/repo/Strings/en-US/Common.resw", """
            <root>
              <data name="Home.Title"><value>Welcome &amp; discover</value></data>
              <data name="Home-Title"><value>Welcome again</value></data>
            </root>
            """),
        new InMemoryAdditionalText("/repo/Strings/fr-FR/Common.resw", """
            <root>
              <data name="Home.Title"><value>Bienvenue</value></data>
            </root>
            """));

    GeneratorDriver driver = CSharpGeneratorDriver.Create(
        new ISourceGenerator[] { new LocSourceGenerator().AsSourceGenerator() });
    driver = driver.AddAdditionalTexts(additionalTexts);
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var generatedCompilation, out var driverDiagnostics);

    var result = driver.GetRunResult();
    var generated = result.Results.Single().GeneratedSources.Single().SourceText.ToString();
    Require(generated.Contains("Welcome &amp; discover", StringComparison.Ordinal), "resource values are XML-doc escaped");
    Require(generated.Contains("MessageKey Home_Title = new(\"Common\", \"Home-Title\")", StringComparison.Ordinal), "keys become typed message identifiers");
    Require(generated.Contains("MessageKey Home_Title_2 = new(\"Common\", \"Home.Title\")", StringComparison.Ordinal), "identifier collisions get stable suffixes");

    var missingKeyDiagnostic = result.Diagnostics.SingleOrDefault(static diagnostic => diagnostic.Id == "AVARONREACTORLOC001");
    Require(missingKeyDiagnostic is not null && missingKeyDiagnostic.Severity == DiagnosticSeverity.Warning,
        "missing localized keys report a warning by default");

    var errors = generatedCompilation.GetDiagnostics()
        .Concat(driverDiagnostics)
        .Concat(result.Diagnostics)
        .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .ToArray();
    if (errors.Length > 0)
    {
        throw new InvalidOperationException("Generated localization compilation failed:\n" + string.Join(Environment.NewLine, errors.Select(static error => error.ToString())));
    }
}

static void VerifyDuplicateFactoryDiagnostic()
{
    var syntaxTree = CSharpSyntaxTree.ParseText(CreateTestSource().Replace("WpfCustomControl", "WpfButton", StringComparison.Ordinal));
    var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
        .Split(Path.PathSeparator)
        .Select(path => MetadataReference.CreateFromFile(path));
    var compilation = CSharpCompilation.Create(
        "DuplicateWpfFactoryFixture",
        [syntaxTree],
        references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    GeneratorDriver driver = CSharpGeneratorDriver.Create(new WpfControlFactoryGenerator());
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out _);
    var diagnostic = driver.GetRunResult().Diagnostics.SingleOrDefault(static item => item.Id == "AVARONREACTOR004");
    Require(diagnostic is not null && diagnostic.Severity == DiagnosticSeverity.Error,
        "duplicate method names report a generator error");
}

static void VerifySourceMapGenerator()
{
    var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
        .Split(Path.PathSeparator)
        .Select(path => MetadataReference.CreateFromFile(path));
    const string source = """
namespace Avaron.UI.Reactor
{
    public abstract record Element;
    public sealed record NativeControlElement : Element;
    public static class Factories
    {
        public static Element Text(string value) => new NativeControlElement();
    }
    public static class NoiseExtensions
    {
        public static Element Noise(this Element value) => value;
    }
}


namespace Avaron.UI.Reactor.Diagnostics
{
    public readonly record struct SourceMapEntry(string Factory, string FilePath, int Line, int Column);
    public sealed record SourceLocation(string FilePath, int Line);
    public static class AvaronSourceMap
    {
        public static void Register(System.Reflection.Assembly assembly, System.Collections.Generic.IReadOnlyList<SourceMapEntry> entries) { }
    }
    public sealed class ReactorStaticInfoBuilder
    {
        public void Name(string filePath, int lineNumber, int columnNumber, string name) { }
    }
    public static class ReactorSourceMap
    {
        public static void RegisterStaticInfo(System.Reflection.Assembly assembly, System.Action<ReactorStaticInfoBuilder> fill) { }
    }
}
namespace Gallery
{
    using Avaron.UI.Reactor;
    public static class Sample
    {
        public static Element Render() => Factories.Text("hello").Noise();
    }
}
""";
    var expectedLine = Array.FindIndex(source.Split('\n'), static line => line.Contains("Factories.Text", StringComparison.Ordinal)) + 1;
    var tree = CSharpSyntaxTree.ParseText(source, path: "Samples/Gallery.cs");
    var compilation = CSharpCompilation.Create(
        "SourceMapGeneratorFixture",
        [tree],
        references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    GeneratorDriver driver = CSharpGeneratorDriver.Create(new SourceMapGenerator());
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var generatedCompilation, out var driverDiagnostics);

    var result = driver.GetRunResult();
    var generated = result.Results.Single().GeneratedSources.Single().SourceText.ToString();
    Require(generated.Contains($"new(\"Text\", \"Samples/Gallery.cs\", {expectedLine},", StringComparison.Ordinal),
        "the source map records the factory name, relative path, line and column:\n" + generated);
    Require(generated.Contains("ModuleInitializer", StringComparison.Ordinal) &&
            generated.Contains("AvaronSourceMap.Register", StringComparison.Ordinal),
        "the source map registers its entries with the runtime when the assembly loads");
    Require(generated.Contains("ReactorSourceMap.RegisterStaticInfo", StringComparison.Ordinal) &&
            generated.Contains("info.Name(\"Samples/Gallery.cs\"", StringComparison.Ordinal),
        "the source map registers declared factory names for diagnostic lookups");
    Require(!generated.Contains("Noise", StringComparison.Ordinal),
        "modifier and extension calls are excluded from the factory call-site map");

    var errors = generatedCompilation.GetDiagnostics()
        .Concat(driverDiagnostics)
        .Concat(result.Diagnostics)
        .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .ToArray();
    if (errors.Length > 0)
    {
        throw new InvalidOperationException("Generated source-map compilation failed:\n" + string.Join(Environment.NewLine, errors.Select(static error => error.ToString())));
    }
}

static string CreateTestSource() => """
#nullable enable
using System;
using System.Collections.Generic;

namespace System.Windows
{
    public class DependencyObject { }
    public class FrameworkElement : DependencyObject { }
    public sealed class DependencyProperty { }
    public sealed class RoutedEvent { }
    public class RoutedEventArgs : EventArgs { }
    public delegate void RoutedEventHandler(object? sender, RoutedEventArgs e);
}

namespace System.Windows.Controls
{
    using System.Windows;

    public class Control : FrameworkElement
    {
        public static readonly DependencyProperty IsEnabledProperty = new();
        public bool IsEnabled { get; set; }
        public static readonly DependencyProperty ReadOnlyProperty = new();
        public bool ReadOnly { get; }
    }

    public class ButtonBase : Control
    {
        public static readonly RoutedEvent ClickEvent = new();
        public event RoutedEventHandler? Click;
    }

    public sealed class Button : ButtonBase
    {
        public static readonly DependencyProperty ContentProperty = new();
        public string? Content { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    public sealed class CustomControl : FrameworkElement
    {
        public static readonly DependencyProperty LabelProperty = new();
        public string Label { get; set; } = string.Empty;
        public event RoutedEventHandler? Updated;
    }
}

namespace Avaron.UI.Reactor
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class GenerateWpfControlFactoryAttribute(Type controlType, string methodName) : Attribute
    {
        public string[] Events { get; set; } = Array.Empty<string>();
        public string[] IncludeProperties { get; set; } = Array.Empty<string>();
        public string[] ExcludeProperties { get; set; } = Array.Empty<string>();
    }

    public abstract record Element;
    public sealed class Ref<T> { public T Current { get; set; } = default!; }
    public sealed record WpfDependencyPropertyValue(System.Windows.DependencyProperty Property, object? Value);
    public sealed record WpfClrPropertyValue(System.Reflection.PropertyInfo Property, object? Value);
    public sealed record WpfEventHandler(System.Reflection.EventInfo Event, Action<System.Windows.FrameworkElement, EventArgs> Callback);
    public sealed record NativeControlElement(Type ControlType,
        IReadOnlyList<WpfDependencyPropertyValue> Properties,
        IReadOnlyList<WpfClrPropertyValue> ClrProperties,
        IReadOnlyList<WpfEventHandler> Events,
        IReadOnlyList<Element> Children) : Element
    {
        public Ref<System.Windows.FrameworkElement?>? FrameworkElementRef { get; init; }
        public Avaron.UI.Reactor.Diagnostics.SourceLocation? Source { get; init; }
    }
}

namespace Avaron.UI.Reactor.Diagnostics
{
    public sealed record SourceLocation(string FilePath, int Line);
}

namespace GeneratorFixture
{
    using Avaron.UI.Reactor;
    using System.Windows.Controls;

    [GenerateWpfControlFactory(typeof(Button), "WpfButton", Events = new[] { "Click" }, IncludeProperties = new[] { "Content", "Label", "IsEnabled" })]
    [GenerateWpfControlFactory(typeof(CustomControl), "WpfCustomControl", Events = new[] { "Updated" }, IncludeProperties = new[] { "Label" })]
    public static partial class GeneratedFactories { }
}
""";

sealed class InMemoryAdditionalText(string path, string content) : AdditionalText
{
    public override string Path => path;

    public override Microsoft.CodeAnalysis.Text.SourceText GetText(CancellationToken cancellationToken = default) =>
        Microsoft.CodeAnalysis.Text.SourceText.From(content, Encoding.UTF8);
}
