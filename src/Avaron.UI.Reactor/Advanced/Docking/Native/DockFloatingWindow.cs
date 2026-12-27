using Avaron.UI.Reactor.Hosting;

namespace Avaron.UI.Reactor.Docking.Native;

/// <summary>Opens a WPF ReactorWindow for a dock pane.</summary>
public static class DockFloatingWindow
{
    public static ReactorWindow Open(
        DockableContent pane,
        string? title = null,
        double width = 480,
        double height = 320,
        ReactorWindow? owner = null,
        DockFloatingBounds? savedBounds = null,
        IReadOnlyList<DockDisplay>? displays = null,
        DockManager? manager = null,
        double opacity = 1,
        bool noActivate = false,
        bool ignorePointerInput = false,
        (double, double)? initialPosition = null)
    {
        ArgumentNullException.ThrowIfNull(pane);
        var bounds = savedBounds is { } saved && displays is not null
            ? DockFloatingClamp.Clamp(saved, displays) : savedBounds;
        var position = initialPosition ?? (bounds is { } b ? (b.X, b.Y) : null);
        var spec = new WindowSpec
        {
            Title = title ?? pane.Title,
            Width = width,
            Height = height,
            Opacity = Math.Clamp(opacity, 0, 1),
            NoActivate = noActivate,
            IgnorePointerInput = ignorePointerInput,
            StartPosition = position is null ? WindowStartPosition.CenterOnPrimary : WindowStartPosition.Manual,
            ManualPosition = position,
            Owner = owner,
            Style = WindowStyle.ToolWindow,
            Key = pane.Key is null ? null : WindowKey.Of($"dock-float:{pane.Key}")
        };
        var window = ReactorApp.OpenWindow(spec, _ => pane.Content ?? Factories.TextBlock(pane.Title));
        manager?.OnFloatingWindowCreated?.Invoke(new DockFloatingWindowCreatedEventArgs { DraggedSource = pane });
        window.Closed += (_, _) => manager?.OnFloatingWindowClosed?.Invoke(new DockFloatingWindowClosedEventArgs
        {
            Content = pane, Reason = DockFloatingCloseReason.ContentClosed
        });
        return window;
    }
}
