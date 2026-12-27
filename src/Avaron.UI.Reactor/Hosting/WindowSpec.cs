using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Avaron.UI.Reactor.Hosting;

public enum WindowLevel { Normal, Floating, AlwaysOnTop }
public enum WindowResizeMode { CanResize, NoResize, CanMinimize }
public enum WindowSizeToContent { Manual, Width, Height, WidthAndHeight }
public enum WindowStartPosition { Default, CenterOnPrimary, CenterOnOwner, Manual, CenterOnCurrent }
public enum WindowState { Normal, Minimized, Maximized, FullScreen, CompactOverlay }
public enum WindowStyle { Default, None, ToolWindow }
public enum WindowCloseReason { UserClosed, AppClosed, OwnerClosed }
public enum WindowIconKind { Path, Resource, Binary }
public enum PresenterKind { Overlapped, FullScreen, CompactOverlay }
public enum ShutdownPolicy { OnPrimaryWindowClosed, OnLastSurfaceClosed, Explicit }

public readonly record struct WindowKey(string Name)
{
    public static WindowKey Of(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new(name);
    }
    public override string ToString() => Name;
}

public sealed class WindowIcon
{
    private WindowIcon(WindowIconKind kind, string source, ImageSource image) => (Kind, Source, Image) = (kind, source, image);
    public WindowIconKind Kind { get; }
    public string Source { get; }
    public bool IsBinary => Kind == WindowIconKind.Binary;
    public bool IsResource => Kind == WindowIconKind.Resource;
    internal ImageSource Image { get; }
    public static WindowIcon FromPath(string path) =>
        new(WindowIconKind.Path, path, new BitmapImage(new Uri(Path.GetFullPath(path))));
    public static WindowIcon FromResource(string uri) =>
        new(WindowIconKind.Resource, uri, new BitmapImage(new Uri(uri, UriKind.RelativeOrAbsolute)));
    public static WindowIcon FromBytes(ReadOnlySpan<byte> data)
    {
        using var stream = new MemoryStream(data.ToArray());
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return new(WindowIconKind.Binary, "", frame);
    }
    public static WindowIcon FromRgba(ReadOnlySpan<byte> pixels, int width, int height)
    {
        if (width <= 0 || height <= 0 || pixels.Length != checked(width * height * 4))
            throw new ArgumentException("Expected four channels per pixel.", nameof(pixels));
        var bgra = pixels.ToArray();
        for (int i = 0; i < bgra.Length; i += 4) (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
        var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bgra, width * 4);
        image.Freeze();
        return new(WindowIconKind.Binary, "", image);
    }
}

public sealed record WindowSpec
{
    public WindowKey? Key { get; init; }
    public string Title { get; init; } = "Reactor App";
    public double? Width { get; init; }
    public double? Height { get; init; }
    public double? MinWidth { get; init; }
    public double? MinHeight { get; init; }
    public double? MaxWidth { get; init; }
    public double? MaxHeight { get; init; }
    public double? AspectRatio { get; init; }
    public double Opacity { get; init; } = 1;
    public bool ShowInTaskbar { get; init; } = true;
    public bool ActivateOnOpen { get; init; } = true;
    public bool NoActivate { get; init; }
    public bool IgnorePointerInput { get; init; }
    public bool IsMovableByBackground { get; init; }
    public WindowIcon? Icon { get; init; }
    public WindowLevel Level { get; init; }
    public WindowStyle Style { get; init; }
    public WindowResizeMode ResizeMode { get; init; }
    public WindowSizeToContent SizeToContent { get; init; }
    public WindowStartPosition StartPosition { get; init; }
    public PresenterKind Presenter { get; init; }
    public (double X, double Y)? ManualPosition { get; init; }
    public ReactorWindow? Owner { get; init; }

    public void Validate()
    {
        foreach (var value in new[] { Width, Height, MaxHeight, MaxWidth, AspectRatio })
            if (value is double n && (!double.IsFinite(n) || n <= 0)) throw new ArgumentOutOfRangeException(nameof(value));
        if (MinWidth < 0 || MinHeight < 0 || MinWidth > MaxWidth || MinHeight > MaxHeight ||
            !double.IsFinite(MinWidth ?? 0) || !double.IsFinite(MinHeight ?? 0))
            throw new ArgumentException("Invalid window size constraints.");
        if (!double.IsFinite(Opacity) || Opacity is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(Opacity));
        if (ManualPosition is { } p && (!double.IsFinite(p.X) || !double.IsFinite(p.Y)))
            throw new ArgumentException("Invalid window coordinates.", nameof(ManualPosition));
        if (StartPosition == WindowStartPosition.Manual && ManualPosition == null)
            throw new ArgumentException("Manual positioning requires coordinates.", nameof(ManualPosition));
    }
}

public sealed class WindowClosingEventArgs(WindowCloseReason reason) : EventArgs
{
    public WindowCloseReason Reason { get; } = reason;
    public bool Cancel { get; set; }
}

public sealed class WindowDipPositionChangedEventArgs((double X, double Y) position) : EventArgs
{
    public (double X, double Y) Position { get; } = position;
}

public sealed class WindowDipSizeChangedEventArgs((double Width, double Height) size, System.Windows.SizeChangedEventArgs raw) : EventArgs
{
    public (double Width, double Height) Size { get; } = size;
    public System.Windows.SizeChangedEventArgs Raw { get; } = raw;
}
