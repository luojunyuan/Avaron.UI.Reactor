using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Avaron.UI.Reactor;

/// <summary>WPF uses tint compositing or the explicit high-contrast fallback. It does not sample a WinUI backdrop.</summary>
public sealed record AcrylicBrush(Color TintColor, double TintOpacity, Color? FallbackColor, double? TintLuminosityOpacity)
{
    public static implicit operator Brush(AcrylicBrush value)
    {
        if (SystemParameters.HighContrast) return new SolidColorBrush(value.FallbackColor ?? SystemColors.WindowColor);
        var color = value.TintColor;
        double alpha = Math.Clamp(value.TintOpacity, 0, 1) * color.A / 255d;
        double luminosity = Math.Clamp(value.TintLuminosityOpacity ?? 0, 0, 1);
        var composite = Color.FromArgb((byte)Math.Round(255 * (alpha + (1 - alpha) * luminosity)),
            color.R, color.G, color.B);
        return new SolidColorBrush(composite);
    }
}

public sealed record IconSource(ImageSource Image);

/// <summary>Plays WPF bitmap frames with their individual GIF delays, suspending playback while unloaded.</summary>
public class AnimatedVisualPlayer : Image
{
    private readonly DispatcherTimer _timer = new();
    private IReadOnlyList<BitmapFrame>? _frames;
    private int _frame;
    private bool _autoPlay = true;
    public bool AutoPlay
    {
        get => _autoPlay;
        set { _autoPlay = value; if (value) Play(); else Pause(); }
    }
    public IReadOnlyList<BitmapFrame>? Frames
    {
        get => _frames;
        set
        {
            if (ReferenceEquals(value, _frames)) return;
            Pause();
            _frames = value;
            _frame = 0;
            ShowFrame();
            if (AutoPlay) Play();
        }
    }
    public AnimatedVisualPlayer()
    {
        Loaded += (_, _) => { if (AutoPlay) Play(); };
        Unloaded += (_, _) => Pause();
        _timer.Tick += (_, _) =>
        {
            if (Frames is not { Count: > 1 }) { Pause(); return; }
            _frame = (_frame + 1) % Frames.Count;
            ShowFrame();
        };
    }
    public void Play()
    {
        if (IsLoaded && Frames is { Count: > 1 } && SystemParameters.ClientAreaAnimation) _timer.Start();
    }
    public void Pause() => _timer.Stop();
    private void ShowFrame()
    {
        if (Frames is not { Count: > 0 }) { Source = null; return; }
        var frame = Frames[_frame];
        Source = frame;
        var delay = frame.Metadata is BitmapMetadata { Format: "gif" } metadata &&
            metadata.GetQuery("/grctlext/Delay") is ushort hundredths ? Math.Max(20, hundredths * 10) : 100;
        _timer.Interval = TimeSpan.FromMilliseconds(delay);
    }
}

public sealed class AnimatedIcon : AnimatedVisualPlayer
{
    internal void SetSource(object? source, IconSource? fallback)
    {
        Frames = source switch
        {
            BitmapDecoder decoder => decoder.Frames,
            IReadOnlyList<BitmapFrame> frames => frames,
            Uri uri => BitmapDecoder.Create(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames,
            _ => null
        };
        if (Frames is not { Count: > 0 }) Source = source as ImageSource ?? fallback?.Image;
        if (Source == null && source != null)
            throw new NotSupportedException("Supply a WPF bitmap, URI, frame list or fallback icon for this animation.");
    }
}

public sealed record AnimatedIconElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new object? Source { get; init; }
    public IconSource? FallbackIconSource { get; init; }
    internal override FrameworkElement Create() => new AnimatedIcon();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is not AnimatedIconElement old || !Equals(old.Source, Source) || old.FallbackIconSource != FallbackIconSource)
            ((AnimatedIcon)control).SetSource(Source, FallbackIconSource);
    }
    internal override void Release(FrameworkElement control) => ((AnimatedIcon)control).Pause();
}

public sealed record AnimatedVisualPlayerElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public bool AutoPlay { get; init; } = true;
    internal override FrameworkElement Create() => new AnimatedVisualPlayer();
    internal override void Patch(FrameworkElement control, Element? previous) => ((AnimatedVisualPlayer)control).AutoPlay = AutoPlay;
    internal override void Release(FrameworkElement control) => ((AnimatedVisualPlayer)control).Pause();
}

public static partial class Factories
{
    public static AcrylicBrush AcrylicBrush(Color tintColor, double tintOpacity = 0.8, Color? fallbackColor = null,
        double? tintLuminosityOpacity = null) => new(tintColor, tintOpacity, fallbackColor, tintLuminosityOpacity);
    public static AnimatedIconElement AnimatedIcon(object? source = null, IconSource? fallbackIconSource = null) =>
        new() { Source = source, FallbackIconSource = fallbackIconSource };
    public static AnimatedVisualPlayerElement AnimatedVisualPlayer() => new();
}

public static partial class ElementExtensions
{
    public static AnimatedIconElement Set(this AnimatedIconElement el, Action<AnimatedIcon> configure) =>
        el.ConfigureNative(c => configure((AnimatedIcon)c));
    public static AnimatedVisualPlayerElement Set(this AnimatedVisualPlayerElement el, Action<AnimatedVisualPlayer> configure) =>
        el.ConfigureNative(c => configure((AnimatedVisualPlayer)c));
}
