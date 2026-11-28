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
Require(generated.Contains("Button.ContentProperty", StringComparison.Ordinal), "local dependency property was generated");
Require(generated.Contains("Control.IsEnabledProperty", StringComparison.Ordinal), "inherited dependency property was generated");
Require(generated.Contains("GetProperty(nameof(global::System.Windows.Controls.Button.Label))", StringComparison.Ordinal), "selected CLR property was generated:\n" + generated);
Require(generated.Contains("GetEvent(nameof(global::System.Windows.Controls.ButtonBase.Click))", StringComparison.Ordinal), "event subscription was generated from the declaring owner");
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
VerifyLocalizationGenerator();
Console.WriteLine("PASS: .resw localization key generation, locale diagnostics, and generated source compilation.");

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
    public sealed record WpfDependencyPropertyValue(System.Windows.DependencyProperty Property, object? Value);
    public sealed record WpfClrPropertyValue(System.Reflection.PropertyInfo Property, object? Value);
    public sealed record WpfEventHandler(System.Reflection.EventInfo Event, Action<System.Windows.FrameworkElement, EventArgs> Callback);
    public sealed record NativeControlElement(Type ControlType,
        IReadOnlyList<WpfDependencyPropertyValue> Properties,
        IReadOnlyList<WpfClrPropertyValue> ClrProperties,
        IReadOnlyList<WpfEventHandler> Events,
        IReadOnlyList<Element> Children) : Element;
}

namespace GeneratorFixture
{
    using Avaron.UI.Reactor;
    using System.Windows.Controls;

    [GenerateWpfControlFactory(typeof(Button), "WpfButton", Events = new[] { "Click" }, IncludeProperties = new[] { "Content", "Label", "IsEnabled" })]
    public static partial class GeneratedFactories { }
}
""";

sealed class InMemoryAdditionalText(string path, string content) : AdditionalText
{
    public override string Path => path;

    public override Microsoft.CodeAnalysis.Text.SourceText GetText(CancellationToken cancellationToken = default) =>
        Microsoft.CodeAnalysis.Text.SourceText.From(content, Encoding.UTF8);
}
