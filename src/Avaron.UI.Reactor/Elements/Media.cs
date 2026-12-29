using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.Windows.Shapes.Path;

namespace Avaron.UI.Reactor;

public sealed record XamlHostElement(Func<FrameworkElement> Factory, Action<FrameworkElement>? Updater = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? TypeKey { get; init; }
    internal override bool OwnsVisualChildren => true;
    internal override FrameworkElement Create() => Factory() ?? throw new InvalidOperationException("XamlHost returned null.");
    internal override void Patch(FrameworkElement control, Element? previous) => Updater?.Invoke(control);
}

public sealed record XamlPageElement(Type PageType, object? Parameter = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    internal override bool OwnsVisualChildren => true;
    internal override FrameworkElement Create() => new Frame { NavigationUIVisibility = System.Windows.Navigation.NavigationUIVisibility.Hidden };
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is XamlPageElement old && Equals(old.Parameter, Parameter)) return;
        if (Activator.CreateInstance(PageType) is not Page page) throw new InvalidOperationException($"{PageType} must be a WPF Page.");
        ((Frame)control).Navigate(page, Parameter);
    }
    internal override void Release(FrameworkElement control) => ((Frame)control).StopLoading();
}

public sealed record ImageElement(string Source) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new string Source { get; init; } = Source;
    public double? Width { get; init; }
    public double? Height { get; init; }
    public string? Stretch { get; init; }
    /// <summary>Fixed image edges in device-independent units. The center fills the remaining area.</summary>
    public Thickness? NineGrid { get; init; }
    public Action? OnImageOpened { get; init; }
    public Action<string>? OnImageFailed { get; init; }
    private sealed class Picture : Image
    {
        internal ImageElement? Current;

        protected override void OnRender(DrawingContext context)
        {
            if (Source is not { Width: > 0, Height: > 0 } source ||
                GetValue(WpfModifierProperties.NineGridProperty) is not Thickness grid || grid == default)
            {
                base.OnRender(context);
                return;
            }

            Span<double> sx = stackalloc double[4], sy = stackalloc double[4];
            Span<double> dx = stackalloc double[4], dy = stackalloc double[4];
            Edges(sx, source.Width, grid.Left, grid.Right);
            Edges(sy, source.Height, grid.Top, grid.Bottom);
            Edges(dx, RenderSize.Width, sx[1], source.Width - sx[2]);
            Edges(dy, RenderSize.Height, sy[1], source.Height - sy[2]);
            for (var y = 0; y < 3; y++)
            for (var x = 0; x < 3; x++)
            {
                var width = sx[x + 1] - sx[x];
                var height = sy[y + 1] - sy[y];
                var destinationWidth = dx[x + 1] - dx[x];
                var destinationHeight = dy[y + 1] - dy[y];
                if (width <= 0 || height <= 0 || destinationWidth <= 0 || destinationHeight <= 0) continue;
                var brush = new ImageBrush(source)
                {
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(sx[x], sy[y], width, height),
                    Stretch = System.Windows.Media.Stretch.Fill
                };
                context.DrawRectangle(brush, null, new Rect(dx[x], dy[y], destinationWidth, destinationHeight));
            }
        }

        private static void Edges(Span<double> edges, double length, double first, double last)
        {
            first = double.IsFinite(first) ? Math.Clamp(first, 0, length) : 0;
            last = double.IsFinite(last) ? Math.Clamp(last, 0, length) : 0;
            var scale = first + last > length ? length / (first + last) : 1;
            edges[0] = 0;
            edges[1] = first * scale;
            edges[2] = Math.Max(edges[1], length - last * scale);
            edges[3] = length;
        }

        internal void Completed(object? sender, EventArgs e)
        {
            if (ReferenceEquals(sender, Source)) Current?.OnImageOpened?.Invoke();
        }
        internal void Failed(object? sender, ExceptionEventArgs e)
        {
            if (ReferenceEquals(sender, Source)) Current?.OnImageFailed?.Invoke(e.ErrorException.Message);
        }
        internal void Detach()
        {
            if (Source is BitmapImage image)
            {
                image.DownloadCompleted -= Completed;
                image.DownloadFailed -= Failed;
                image.DecodeFailed -= Failed;
            }
            Current = null;
        }
    }
    internal override FrameworkElement Create() => new Picture();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var picture = (Picture)control;
        picture.Current = this;
        picture.Width = Width ?? double.NaN;
        picture.Height = Height ?? double.NaN;
        picture.Stretch = NineGrid is { } edges && edges != default ? System.Windows.Media.Stretch.Fill : ParseStretch(Stretch);
        if (NineGrid != (previous as ImageElement)?.NineGrid) picture.InvalidateVisual();
        if (NineGrid is { } nineGrid)
            picture.SetValue(WpfModifierProperties.NineGridProperty, nineGrid);
        else
            picture.ClearValue(WpfModifierProperties.NineGridProperty);

        if (previous is ImageElement old && old.Source == Source) return;
        picture.Detach();
        picture.Current = this;
        picture.Source = null;
        if (string.IsNullOrWhiteSpace(Source)) return;
        try
        {
            var image = new BitmapImage(new Uri(Source, UriKind.RelativeOrAbsolute));
            picture.Source = image;
            if (image.IsDownloading)
            {
                image.DownloadCompleted += picture.Completed;
                image.DownloadFailed += picture.Failed;
                image.DecodeFailed += picture.Failed;
                return;
            }
        }
        catch (Exception error) when (error is System.IO.IOException or UriFormatException or NotSupportedException or ArgumentException)
        {
            OnImageFailed?.Invoke(error.Message);
            return;
        }
        OnImageOpened?.Invoke();
    }
    internal override void Release(FrameworkElement control)
    {
        var picture = (Picture)control;
        picture.Detach();
        picture.Source = null;
    }

    private static System.Windows.Media.Stretch ParseStretch(string? value) =>
        Enum.TryParse<System.Windows.Media.Stretch>(value, true, out var stretch)
            ? stretch
            : System.Windows.Media.Stretch.Uniform;
}

public sealed record MediaPlayerElementElement(string? Source = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new string? Source { get; init; } = Source;
    public bool AreTransportControlsEnabled { get; init; } = true;
    public bool AutoPlay { get; init; }
    public Action? OnMediaOpened { get; init; }
    public Action? OnMediaEnded { get; init; }
    public Action<string>? OnMediaFailed { get; init; }
    internal override FrameworkElement Create() =>
        new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close };
    private void Opened(object sender, RoutedEventArgs e)
    {
        OnMediaOpened?.Invoke();
        if (AutoPlay && sender is MediaElement player)
            TryPlay(player);
    }
    private void Ended(object sender, RoutedEventArgs e) => OnMediaEnded?.Invoke();
    private void Failed(object? sender, ExceptionRoutedEventArgs e)
    {
        // WPF can raise a player-initialization failure even when no source is set.
        // A malformed URI has its own diagnostic and must not report twice.
        if (sender is MediaElement { Source: not null })
            OnMediaFailed?.Invoke(e.ErrorException.Message);
    }
    private void Detach(MediaElement player)
    {
        player.MediaOpened -= Opened;
        player.MediaEnded -= Ended;
        player.MediaFailed -= Failed;
    }
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var player = (MediaElement)control;
        var old = previous as MediaPlayerElementElement;
        old?.Detach(player);
        MediaTransport.SetEnabled(player, AreTransportControlsEnabled);
        player.MediaOpened += Opened;
        player.MediaEnded += Ended;
        player.MediaFailed += Failed;
        if (old is null || old.Source != Source)
        {
            if (Source is null)
            {
                player.Source = null;
            }
            else if (Uri.TryCreate(Source, UriKind.RelativeOrAbsolute, out var uri))
            {
                player.Source = uri;
            }
            else
            {
                OnMediaFailed?.Invoke($"Invalid media URI '{Source}'.");
                player.Source = null;
            }
        }

        if (AutoPlay && player.Source is not null && (old?.AutoPlay != true || old.Source != Source))
            TryPlay(player);
        else if (old?.AutoPlay == true && !AutoPlay)
            TryPause(player);
    }
    internal override void Release(FrameworkElement control)
    {
        var player = (MediaElement)control;
        Detach(player);
        MediaTransport.SetEnabled(player, false);
        TryStop(player);
        player.Close();
        player.Source = null;
    }

    private static void TryPlay(MediaElement player)
    {
        try { player.Play(); }
        catch (InvalidOperationException) { }
    }

    private static void TryPause(MediaElement player)
    {
        try { player.Pause(); }
        catch (InvalidOperationException) { }
    }

    private static void TryStop(MediaElement player)
    {
        try { player.Stop(); }
        catch (InvalidOperationException) { }
    }
}

public sealed record IconElement(IconData Data) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    internal override bool OwnsVisualChildren => true;
    internal override FrameworkElement Create() => new Viewbox { StretchDirection = System.Windows.Controls.StretchDirection.DownOnly };
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is IconElement old && old.Data == Data) return;
        ((Viewbox)control).Child = Data switch
        {
            SymbolIconData symbol => Glyph(Enum.TryParse<Symbol>(symbol.Symbol, true, out var value)
                ? char.ConvertFromUtf32((int)value) : symbol.Symbol, null, null),
            FontIconData font => Glyph(font.Glyph, font.FontFamily, font.FontSize),
            ImageIconData image => new Image { Source = new BitmapImage(image.Source) },
            BitmapIconData bitmap when bitmap.ShowAsMonochrome => new Border
            {
                Width = 16, Height = 16, Background = SystemColors.WindowTextBrush,
                OpacityMask = new ImageBrush(new BitmapImage(bitmap.Source))
            },
            BitmapIconData bitmap => new Image { Source = new BitmapImage(bitmap.Source) },
            PathIconData path => new Path { Data = Geometry.Parse(path.Data), Fill = SystemColors.WindowTextBrush },
            _ => throw new ArgumentException($"Unknown icon {Data.GetType()}.")
        };
    }
    private static TextBlock Glyph(string glyph, string? family, double? size) => new()
    {
        Text = glyph, FontFamily = new FontFamily(family ?? "Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = size ?? 16
    };
}

public static partial class Factories
{
    public static XamlHostElement XamlHost(Func<FrameworkElement> factory, Action<FrameworkElement>? updater = null, string? typeKey = null) =>
        new(factory, updater) { TypeKey = typeKey };
    public static XamlPageElement XamlPage(Type pageType, object? parameter = null) => new(pageType, parameter);
    public static ImageElement Image(string source) => new(source);
    public static MediaPlayerElementElement MediaPlayerElement(string? source = null) => new(source);
    public static IconElement Icon(IconData data) => new(data);
    public static IconElement Icon(Symbol symbol) => Icon(symbol.ToString());
    public static IconElement Icon(string symbol) => new(SymbolIcon(symbol));
    public static SymbolIconData SymbolIcon(string symbol) => new(symbol);
    public static FontIconData FontIcon(string glyph, string? fontFamily = null, double? fontSize = null) => new(glyph, fontFamily, fontSize);
    public static BitmapIconData BitmapIcon(Uri source, bool showAsMonochrome = true) => new(source, showAsMonochrome);
    public static ImageIconData ImageIcon(Uri source) => new(source);
    public static PathIconData PathIcon(string data) => new(data);
}

public static partial class ElementExtensions
{
    public static ImageElement Set(this ImageElement el, Action<Image> configure) => el.ConfigureNative(c => configure((Image)c));
    public static ImageElement ImageOpened(this ImageElement el, Action? handler) => el with { OnImageOpened = handler };
    public static ImageElement ImageFailed(this ImageElement el, Action<string>? handler) => el with { OnImageFailed = handler };
    public static MediaPlayerElementElement Set(this MediaPlayerElementElement el, Action<MediaElement> configure) =>
        el.ConfigureNative(c => configure((MediaElement)c));
    public static MediaPlayerElementElement MediaOpened(this MediaPlayerElementElement el, Action? handler) => el with { OnMediaOpened = handler };
    public static MediaPlayerElementElement MediaEnded(this MediaPlayerElementElement el, Action? handler) => el with { OnMediaEnded = handler };
    public static MediaPlayerElementElement MediaFailed(this MediaPlayerElementElement el, Action<string>? handler) => el with { OnMediaFailed = handler };
}
