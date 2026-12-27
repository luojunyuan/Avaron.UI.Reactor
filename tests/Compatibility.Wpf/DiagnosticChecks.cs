using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Controls;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Core.Diagnostics;
using Avaron.UI.Reactor.Diagnostics;
using Avaron.UI.Reactor.Hosting.Devtools;

namespace Compatibility;

internal static class DiagnosticChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        var originalEnabled = ReactorSourceMap.Enabled;
        var originalHandler = host.RenderErrorHandler;
        try
        {
            ReactorSourceMap.Enabled = true;
            var observed = 0;
            using var trace = ReactorTrace.Subscribe(_ => observed++);
            var before = host.Stats.TotalRenders;
            host.Mount(context =>
            {
                var (reverse, _) = context.UseState(false);
                var first = Factories.TextBlock("first").WithKey("first");
                var second = Factories.TextBlock("second").WithKey("second");
                return (reverse ? Factories.VStack(second, first) : Factories.VStack(first, second)) with
                {
                    CallSite = new("DiagnosticChecks.cs", 19, 1)
                };
            });
            var stack = (StackPanel)host.Content;
            var firstControl = stack.Children[0];
            if (host.Stats.TotalRenders != before + 1 || host.Stats.LastCreated != 3 ||
                ReactorDiagnostics.GetHosts().All(info => info.RootControl != stack) ||
                ReactorSourceMap.GetSource(stack)?.LineNumber != 19 ||
                ReactorDiagnostics.DescribeComponent(stack)?.State.Single().Value != "False" ||
                !ReactorTrace.TryGetComponentId(stack, out var id))
                throw new Exception("Mounted diagnostics do not describe the WPF root.");
            if (!ReactorDiagnostics.TrySetState(stack, 0, "true", out var error))
                throw new Exception(error);
            await host.WaitForIdleAsync();
            if (stack.Children[1] != firstControl || host.Stats.LastCreated != 0 ||
                host.Stats.TotalRenders != before + 2 || ReactorTrace.GetComponentControl(id) != stack)
                throw new Exception("Keyed reordering changed native identity or diagnostics.");
            var errors = new List<RenderError>();
            host.RenderErrorHandler = error =>
            {
                errors.Add(error);
                return Factories.TextBlock("fallback");
            };
            host.Mount(_ => throw new InvalidOperationException("render"));
            if (host.Content is not TextBlock { Text: "fallback" } || errors.Single().Source != RenderErrorSource.RootRender ||
                ReactorTrace.TryGetComponentId(stack, out _) || ReactorDiagnostics.DescribeComponent(stack) is not null)
                throw new Exception("Host fallback or diagnostic teardown failed.");
            host.Mount(context =>
            {
                context.UseEffect(() => (Action)(() => throw new InvalidOperationException("cleanup")));
                return Factories.TextBlock("cleanup");
            });
            host.Mount(_ => Factories.TextBlock("mounted"));
            if (errors.Count != 2 || errors[1].Source != RenderErrorSource.Cleanup || observed < 4)
                throw new Exception("Cleanup or render tracing was absent.");

            RunAccessibilityChecks();
            RunDevtoolsContractCheck();
        }
        finally
        {
            host.RenderErrorHandler = originalHandler;
            ReactorSourceMap.Enabled = originalEnabled;
        }
    }

    private static void RunAccessibilityChecks()
    {
        var tree = Factories.VStack(
            Factories.Button(Factories.Icon("delete")).Background(Brushes.Red).TabIndex(1),
            Factories.Image("missing.png"),
            Factories.TextBox(placeholderText: "Email").LabeledBy("missing-label"),
            new TextBlockElement("Large heading", 24, FontWeights.Bold),
            Factories.Button("next").TabIndex(3));
        var diagnostics = AccessibilityScanner.Scan(tree);
        var ids = diagnostics.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in new[] { "A11Y_001", "A11Y_002", "A11Y_004", "A11Y_005", "A11Y_006", "A11Y_007", "A11Y_008" })
            if (!ids.Contains(id)) throw new Exception($"Accessibility scanner did not report {id}.");
        if (diagnostics.SingleOrDefault(d => d.Id == "A11Y_003") is not null)
            throw new Exception("A labeled-by field was incorrectly reported as unlabeled.");

        var path = Path.Combine(Path.GetTempPath(), $"avaron-a11y-{Guid.NewGuid():N}.json");
        try
        {
            AccessibilityScanner.ExportJson(diagnostics, path);
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.GetProperty("diagnosticCount").GetInt32() != diagnostics.Count)
                throw new Exception("Accessibility JSON count did not match the scan.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void RunDevtoolsContractCheck()
    {
        var host = new DevtoolsProbeHost();
        ReactorDevtoolsBootstrap.Register(host);
        if (!ReferenceEquals(ReactorDevtoolsBootstrap.Current, host))
            throw new Exception("Devtools bootstrap did not retain the registered WPF host.");
        var options = DevtoolsCliParser.Parse(["app.exe", "--devtools", "run", "Preview", "--fps", "20"]);
        if (options.Subverb != DevtoolsSubverb.Run || options.ComponentName != "Preview" || options.Fps != 20)
            throw new Exception("Devtools command-line options were not parsed.");
    }

    private sealed class DevtoolsProbeHost : IReactorDevtoolsHost
    {
        public bool TryHandleCommandLine(ReactorDevtoolsBootRequest request) => request.Options.Subverb is not null;
    }

}
