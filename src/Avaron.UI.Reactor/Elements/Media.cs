using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.Windows.Shapes.Path;

namespace Avaron.UI.Reactor;

public sealed record XamlHostElement(Func<FrameworkElement> Factory, Action<FrameworkElement>? Updater = null) : WpfElement
{
    public string? TypeKey { get; init; }
    internal override bool OwnsVisualChildren => true;
    internal override FrameworkElement Create() => Factory() ?? throw new InvalidOperationException("XamlHost returned null.");
    internal override void Patch(FrameworkElement control, Element? previous) => Updater?.Invoke(control);
}

public sealed record XamlPageElement(Type PageType, object? Parameter = null) : WpfElement
{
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
    public new string Source { get; init; } = Source;
    public Action? OnImageOpened { get; init; }
    public Action<string>? OnImageFailed { get; init; }
    private sealed class Picture : Image
    {
        internal ImageElement? Current;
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
    internal override void Release(FrameworkElement control) => ((Picture)control).Detach();
}

public sealed record MediaPlayerElementElement(string? Source = null) : WpfElement
{
    public new string? Source { get; init; } = Source;
    public Action? OnMediaOpened { get; init; }
    public Action? OnMediaEnded { get; init; }
    public Action<string>? OnMediaFailed { get; init; }
    internal override FrameworkElement Create() =>
        new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close };
    private void Opened(object sender, RoutedEventArgs e) => OnMediaOpened?.Invoke();
    private void Ended(object sender, RoutedEventArgs e) => OnMediaEnded?.Invoke();
    private void Failed(object? sender, ExceptionRoutedEventArgs e) => OnMediaFailed?.Invoke(e.ErrorException.Message);
    private void Detach(MediaElement player)
    {
        player.MediaOpened -= Opened;
        player.MediaEnded -= Ended;
        player.MediaFailed -= Failed;
    }
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var player = (MediaElement)control;
        (previous as MediaPlayerElementElement)?.Detach(player);
        player.MediaOpened += Opened;
        player.MediaEnded += Ended;
        player.MediaFailed += Failed;
        if (previous is not MediaPlayerElementElement old || old.Source != Source)
            player.Source = Source is null ? null : new Uri(Source, UriKind.RelativeOrAbsolute);
    }
    internal override void Release(FrameworkElement control)
    {
        var player = (MediaElement)control;
        Detach(player);
        player.Close();
    }
}

public sealed record IconElement(IconData Data) : WpfElement
{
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
    public static ImageElement ImageOpened(this ImageElement el, Action handler) => el with { OnImageOpened = handler };
    public static ImageElement ImageFailed(this ImageElement el, Action<string> handler) => el with { OnImageFailed = handler };
    public static MediaPlayerElementElement Set(this MediaPlayerElementElement el, Action<MediaElement> configure) =>
        el.ConfigureNative(c => configure((MediaElement)c));
    public static MediaPlayerElementElement MediaOpened(this MediaPlayerElementElement el, Action handler) => el with { OnMediaOpened = handler };
    public static MediaPlayerElementElement MediaEnded(this MediaPlayerElementElement el, Action handler) => el with { OnMediaEnded = handler };
    public static MediaPlayerElementElement MediaFailed(this MediaPlayerElementElement el, Action<string> handler) => el with { OnMediaFailed = handler };
}
