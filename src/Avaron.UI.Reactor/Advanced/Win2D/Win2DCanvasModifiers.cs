using System.Windows;
using System.Windows.Media;

namespace Avaron.UI.Reactor.Advanced.Win2D;

public static class Win2DCanvasModifiers
{
    public static Win2DCanvasElement ClearColor(this Win2DCanvasElement element, Color color) => element with { ClearColor = color };
    public static Win2DAnimatedCanvasElement ClearColor(this Win2DAnimatedCanvasElement element, Color color) => element with { ClearColor = color };
    public static Win2DAnimatedCanvasElement Paused(this Win2DAnimatedCanvasElement element, bool paused = true) => element with { IsPaused = paused };
    public static Win2DAnimatedCanvasElement TargetFps(this Win2DAnimatedCanvasElement element, double fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);
        return element with { TargetElapsedTime = TimeSpan.FromSeconds(1 / fps) };
    }
    public static Win2DCanvasElement UseSharedDevice(this Win2DCanvasElement element, bool useSharedDevice = true) => element with { UseSharedDevice = useSharedDevice };
    public static Win2DAnimatedCanvasElement UseSharedDevice(this Win2DAnimatedCanvasElement element, bool useSharedDevice = true) => element with { UseSharedDevice = useSharedDevice };
    public static Win2DVirtualCanvasElement UseSharedDevice(this Win2DVirtualCanvasElement element, bool useSharedDevice = true) => element with { UseSharedDevice = useSharedDevice };
    public static Win2DCanvasElement Set(this Win2DCanvasElement element, Action<CanvasControl> setter) => element with { Setters = [.. element.Setters, setter] };
    public static Win2DAnimatedCanvasElement Set(this Win2DAnimatedCanvasElement element, Action<CanvasAnimatedControl> setter) => element with { Setters = [.. element.Setters, setter] };
    public static Win2DVirtualCanvasElement Set(this Win2DVirtualCanvasElement element, Action<CanvasVirtualControl> setter) => element with { Setters = [.. element.Setters, setter] };
}

internal static class Win2DSharedDeviceGuard
{
    internal static void EnsureUseSharedDeviceUnchanged(bool oldValue, bool newValue)
    {
        if (oldValue != newValue) throw new InvalidOperationException("Win2D canvas UseSharedDevice cannot change after mount; remount the canvas to change it.");
    }
}
