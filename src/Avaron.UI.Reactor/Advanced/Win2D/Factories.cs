using System.Windows;
using Avaron.UI.Reactor.Advanced.Win2D;
using Avaron.UI.Reactor.Core.V1Protocol;

namespace Avaron.UI.Reactor;

public static partial class Factories
{
    static Factories() => Hosting.ReactorApp.RegisterAllBuiltIns();

    internal static void RegisterCanvasHandlers()
    {
        ControlRegistry.Register<Win2DCanvasElement, CanvasControl>(static () => new Win2DCanvasHandler());
        ControlRegistry.Register<Win2DAnimatedCanvasElement, CanvasAnimatedControl>(static () => new Win2DAnimatedCanvasHandler());
        ControlRegistry.Register<Win2DVirtualCanvasElement, CanvasVirtualControl>(static () => new Win2DVirtualCanvasHandler());
    }

    public static Win2DCanvasElement Win2DCanvas(Action<CanvasDrawingSession, CanvasDrawEventArgs> onDraw, object? redrawKey = null) =>
        new() { OnDraw = onDraw, RedrawKey = redrawKey };
    public static Win2DCanvasElement Win2DCanvas(Action<CanvasDrawingSession, CanvasDrawEventArgs> onDraw, Func<CanvasControl, Task> onCreateResources, object? redrawKey = null) =>
        new() { OnDraw = onDraw, OnCreateResources = onCreateResources, RedrawKey = redrawKey };
    public static Win2DAnimatedCanvasElement Win2DAnimatedCanvas(Action<CanvasAnimatedUpdateEventArgs, object?> onUpdate, Action<CanvasDrawingSession, CanvasAnimatedDrawEventArgs, object?> onDraw, object? drawState = null, bool isPaused = false) =>
        new() { OnUpdate = onUpdate, OnDraw = onDraw, DrawState = drawState, IsPaused = isPaused };
    public static Win2DVirtualCanvasElement Win2DVirtualCanvas(Action<CanvasDrawingSession, Rect> onRegionDraw, Size contentSize) =>
        new() { OnRegionDraw = onRegionDraw, ContentSize = contentSize };
}
