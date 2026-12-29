using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Avaron.UI.Reactor.Analyzers;

internal static class CustomEventDelegateTypeAnalyzerTests
{
    public static async Task RunAsync()
    {
        const string source = """
using System;
namespace System.Windows { public class FrameworkElement { } }
namespace Avaron.UI.Reactor
{
    using System.Windows;
    public class Element { }
    public readonly struct ReactorBinding<T> where T : Element
    {
        public void OnCustomEvent<TArgs>(
            Action<FrameworkElement, EventHandler<TArgs>> subscribe,
            Action<FrameworkElement, EventHandler<TArgs>> unsubscribe,
            Action<T, TArgs> handler) where TArgs : EventArgs { }
    }
}
namespace Fixture
{
    using System.Windows;
    using Avaron.UI.Reactor;

    public sealed class ComponentElement : Element { }
    public sealed class MatchingArgs : EventArgs { }
    public sealed class MismatchingArgs : EventArgs { }
    public delegate void ChangedHandler(object sender, MatchingArgs args);
    public sealed class Control : FrameworkElement
    {
        public event ChangedHandler Changed;
    }

    public sealed class Sample
    {
        public void Good(ReactorBinding<ComponentElement> binding)
        {
            binding.OnCustomEvent<MatchingArgs>(
                (control, handler) => ((Control)control).Changed += new ChangedHandler((sender, args) => handler(sender, args)),
                (control, handler) => ((Control)control).Changed -= new ChangedHandler((sender, args) => handler(sender, args)),
                (element, args) => { });
        }

        public void Bad(ReactorBinding<ComponentElement> binding)
        {
            binding.OnCustomEvent<MismatchingArgs>(
                (control, handler) => ((Control)control).Changed += new ChangedHandler((sender, args) => handler(sender, new MismatchingArgs())),
                (control, handler) => ((Control)control).Changed -= new ChangedHandler((sender, args) => handler(sender, new MismatchingArgs())),
                (element, args) => { });
        }
    }
}
""";

        var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "CustomEventAnalyzerFixture",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();
        Require(errors.Length == 0,
            "custom event analyzer fixture compiles\n" + string.Join(Environment.NewLine, errors.Select(static error => error.ToString())));

        var diagnostics = await compilation
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new CustomEventDelegateTypeAnalyzer()))
            .GetAnalyzerDiagnosticsAsync();
        Require(diagnostics.Count(diagnostic => diagnostic.Id == "REACTOR1002") == 2,
            "mismatched OnCustomEvent event arguments are reported for subscribe and unsubscribe");
        Console.WriteLine("PASS: OnCustomEvent event argument analyzer reports the WPF-compatible mismatch.");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException("FAIL: " + description);
    }
}
