using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor.Hosting;

public static partial class ReactorApp
{
    /// <summary>
    /// Register the built-in handlers that use the WPF protocol. Core controls
    /// are dispatched directly. Existing application registrations are preserved.
    /// </summary>
    public static void RegisterAllBuiltIns() => Factories.RegisterCanvasHandlers();

    /// <summary>Default logger captured when a host is constructed.</summary>
    public static Microsoft.Extensions.Logging.ILogger? AppLogger { get; set; }
    public static RenderErrorHandler? DefaultRenderErrorHandler { get; set; }
}
