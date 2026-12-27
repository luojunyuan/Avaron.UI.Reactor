using Avaron.UI.Reactor.Diagnostics;

namespace Avaron.UI.Reactor.Hosting.Devtools;

/// <summary>
/// Request passed to the optional in-process devtools package.  The request is
/// immutable so a host can safely queue it while creating its preview window.
/// </summary>
public sealed record ReactorDevtoolsBootRequest(
    DevtoolsCliOptions Options,
    string Title,
    double? Width,
    double? Height,
    bool FullScreen,
    Type? HostRoot,
    Func<Component>? HostRootFactory,
    Func<RenderContext, Element>? RootRenderFunc,
    Action<ReactorHost>? Configure)
{
    /// <summary>Source call site that requested the root mount, when available.</summary>
    internal SourceLocation? RootMountSite { get; init; }
}

/// <summary>
/// Implemented by an optional preview package.  Returning true means the host
/// consumed the request and the normal application window should not be started.
/// </summary>
public interface IReactorDevtoolsHost
{
    bool TryHandleCommandLine(ReactorDevtoolsBootRequest request);
}

/// <summary>Process-wide registration point for the optional devtools host.</summary>
public static class ReactorDevtoolsBootstrap
{
    private static IReactorDevtoolsHost? s_host;
    private static int s_loadAttempted;

    public static void Register(IReactorDevtoolsHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        Volatile.Write(ref s_host, host);
    }

    /// <summary>Gets the registered host, loading an optional package once if needed.</summary>
    public static IReactorDevtoolsHost? Current
    {
        get
        {
            var host = Volatile.Read(ref s_host);
            if (host is not null) return host;
            if (Interlocked.CompareExchange(ref s_loadAttempted, 1, 0) == 0)
                TryLoadOptionalDevtoolsPackage();
            return Volatile.Read(ref s_host);
        }
    }

    internal static IReactorDevtoolsHost? CurrentForTests => Volatile.Read(ref s_host);
    internal static void RestoreForTests(IReactorDevtoolsHost? host) => Volatile.Write(ref s_host, host);

    private static void TryLoadOptionalDevtoolsPackage()
    {
        foreach (var name in new[] { "Avaron.UI.Reactor.Devtools", "Microsoft.UI.Reactor.Devtools" })
        {
            try
            {
                // Keep this intentionally name based.  The package is optional and
                // must not become a compile-time dependency of the WPF core.
                var assembly = global::System.Reflection.Assembly.Load(name);
                if (Volatile.Read(ref s_host) is not null) return;
                global::System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
                if (Volatile.Read(ref s_host) is not null) return;
            }
            catch
            {
                // A missing or incompatible optional package leaves devtools unavailable;
                // try the alternate package identity, then keep the normal app usable.
            }
        }
    }
}
