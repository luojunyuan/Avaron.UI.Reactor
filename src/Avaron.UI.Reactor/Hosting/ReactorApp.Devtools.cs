using Avaron.UI.Reactor.Diagnostics;
using Avaron.UI.Reactor.Hosting.Devtools;

namespace Avaron.UI.Reactor.Hosting;

public static partial class ReactorApp
{
    // Test seam matching the native host contract.  Production callers use the
    // process command line, while compatibility tests can provide a fixed array.
    internal static string[]? CommandLineArgsForTest { get; set; }

    internal static bool TryRunDevtoolsForTest(string[] args, string title,
        double? width, double? height, Action<ReactorHost>? configure = null,
        Type? hostRoot = null)
    {
        return TryRunDevtoolsCore(args, title, width, height, false, configure,
            hostRoot, null, null);
    }

    internal static void ResetDevtoolsEnabledForTests()
    {
        DevtoolsEnabled = false;
        ReactorSourceMap.Enabled = false;
    }

    private static bool TryRunDevtools(string title, double? width, double? height,
        bool fullScreen, Action<ReactorHost>? configure, Type? hostRoot,
        Func<Component>? hostRootFactory, Func<RenderContext, Element>? rootRenderFunc) =>
        TryRunDevtoolsCore(CommandLineArgsForTest ?? Environment.GetCommandLineArgs(),
            title, width, height, fullScreen, configure, hostRoot, hostRootFactory,
            rootRenderFunc);

    private static bool TryRunDevtoolsCore(string[] args, string title, double? width,
        double? height, bool fullScreen, Action<ReactorHost>? configure, Type? hostRoot,
        Func<Component>? hostRootFactory, Func<RenderContext, Element>? rootRenderFunc)
    {
        var options = DevtoolsCliParser.Parse(args);
        if (DevtoolsCliParser.RemovedAppVerbNotice(args) is { } appNotice)
            Console.Error.WriteLine($"[reactor] {appNotice}");
        if (options.Subverb is null) return false;

        if (DevtoolsCliParser.RemovedFlagsNotice(args) is { } removed)
            Console.Error.WriteLine($"[reactor] {removed}");
        if (options.EmbedValidationError is { } validation)
        {
            Console.Error.WriteLine($"[reactor] {validation}");
            Environment.ExitCode = 2;
            return true;
        }

        var host = ReactorDevtoolsBootstrap.Current;
        if (host is null)
        {
            Console.Error.WriteLine("[reactor] --devtools was requested, but no WPF devtools host is registered.");
            Environment.ExitCode = 2;
            return true;
        }

        DevtoolsEnabled = true;
        ReactorSourceMap.Enabled = true;
        var request = new ReactorDevtoolsBootRequest(
            options,
            title,
            options.WindowWidth ?? width,
            options.WindowHeight ?? height,
            fullScreen,
            hostRoot,
            hostRootFactory,
            rootRenderFunc,
            configure);
        return host.TryHandleCommandLine(request);
    }
}
