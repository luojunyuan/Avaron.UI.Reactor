using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Avaron.UI.Reactor.Analyzers;

const string source = """
using System;
using System.Threading.Tasks;
namespace Avaron.UI.Reactor
{
    public abstract class Component
    {
        public abstract Element Render();
        protected void UseState<T>(T value) { }
        protected void UseEffect(Action effect) { }
    }
    public sealed class Element { }
}
namespace Fixture
{
    using Avaron.UI.Reactor;
    sealed class Sample : Component
    {
        public override Element Render()
        {
            UseState(0);
            if (DateTime.Now.Ticks > 0) UseState(1);
            UseEffect(async () => await Task.Yield());
            return new Element();
        }

        public void OnClick() => UseState(2);
    }
}
""";

var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
    .Split(Path.PathSeparator)
    .Select(path => MetadataReference.CreateFromFile(path));
var compilation = CSharpCompilation.Create(
    "HookAnalyzerFixture",
    [CSharpSyntaxTree.ParseText(source)],
    references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
var compilationErrors = compilation.GetDiagnostics()
    .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
    .ToArray();
if (compilationErrors.Length > 0)
{
    throw new InvalidOperationException("Analyzer fixture does not compile:\n" + string.Join(Environment.NewLine, compilationErrors.Select(static error => error.ToString())));
}

var diagnostics = await compilation
    .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new HookRulesAnalyzer()))
    .GetAnalyzerDiagnosticsAsync();
var ids = diagnostics.Select(static diagnostic => diagnostic.Id).ToHashSet(StringComparer.Ordinal);
Require(ids.Contains(HookRulesAnalyzer.ConditionalHookId), "conditional hook calls are reported");
Require(ids.Contains(HookRulesAnalyzer.HookOutsideRenderId), "hooks called from event handlers are reported");
Require(ids.Contains(HookRulesAnalyzer.AsyncEffectId), "async-void effect callbacks are reported");
Require(diagnostics.Length == 3, "only the three unsafe fixture calls produce diagnostics");

Console.WriteLine("PASS: conditional hooks, hooks outside render, and async UseEffect diagnostics.");
await CustomEventDelegateTypeAnalyzerTests.RunAsync();

static void Require(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + description);
    }
}
