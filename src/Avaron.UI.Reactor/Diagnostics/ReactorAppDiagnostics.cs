using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor.Hosting;

public static partial class ReactorApp
{
    /// <summary>Default logger captured when a host is constructed.</summary>
    public static Microsoft.Extensions.Logging.ILogger? AppLogger { get; set; }
    public static RenderErrorHandler? DefaultRenderErrorHandler { get; set; }
}
