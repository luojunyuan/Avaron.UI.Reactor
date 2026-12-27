using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

/// <summary>Runtime checks for media, shape, expander and password adapters.</summary>
internal static class MediaRuntimeChecks
{
    private sealed class SingleElement(Element value) : Component
    {
        public override Element Render() => value;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        CheckNineGrid();
        await CheckTransport(host);
        var imageFailed = 0;
        var image = await Mount<Image>(host,
            Image("http://[")
                .ImageFailed(_ => imageFailed++)
                .NineGrid(new Thickness(1, 2, 3, 4)) with
            {
                Width = 42,
                Height = 24,
                Stretch = "Fill",
            });
        Require(image.Width == 42 && image.Height == 24 && image.Stretch == Stretch.Fill,
            "Image dimensions or Stretch did not map to WPF.");
        Require((Thickness)image.GetValue(WpfModifierProperties.NineGridProperty) == new Thickness(1, 2, 3, 4),
            "Image NineGrid was not retained on the mounted WPF image.");
        Require(imageFailed > 0 && image.Source is null,
            "Image source failure did not clear the WPF image source.");

        var mountedImage = image;
        host.Mount(new SingleElement(TextBlock("replacement")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(mountedImage.Source is null,
            "Image source was not released when the element unmounted.");

        var rectangle = await Mount<Rectangle>(host,
            RectangleElement.Rectangle(Brushes.Red, 3, 4, Brushes.Blue, 2)
                .Set(shape => shape.Opacity = .5));
        Require(rectangle.Fill == Brushes.Red && rectangle.Stroke == Brushes.Blue &&
                rectangle.StrokeThickness == 2 && rectangle.RadiusX == 3 && rectangle.RadiusY == 4 &&
                Math.Abs(rectangle.Opacity - .5) < .001,
            "Rectangle constructor values or Set callback did not reach WPF.");

        var ellipse = await Mount<Ellipse>(host,
            EllipseElement.Ellipse(Brushes.Green, Brushes.Black, 4));
        Require(ellipse.Fill == Brushes.Green && ellipse.Stroke == Brushes.Black &&
                ellipse.StrokeThickness == 4,
            "Ellipse constructor values did not reach WPF.");

        var header = await Mount<Expander>(host,
            Expander("fallback", TextBlock("content"))
                .HeaderContent(TextBlock("custom header")));
        Require(header.Header is TextBlock { Text: "custom header" } &&
                header.Content is TextBlock { Text: "content" },
            "Expander HeaderContent did not reconcile its mounted header and content.");

        var password = await Mount<PasswordBox>(host,
            PasswordBox("secret")
                .PasswordRevealMode(PasswordRevealMode.Hidden)
                .PasswordChar("*"));
        Require(password.PasswordChar == '*',
            "PasswordBox PasswordChar did not map to WPF.");

        // A name with spaces is a valid relative URI. Do not wait for a decoder
        // or a file-system error to decide whether URI parsing succeeded.
        using (var engine = new Reconciler())
        {
            var source = new Uri("relative clip.mp4", UriKind.Relative);
            var relativePlayer = (MediaElement)engine.Mount(MediaPlayerElement(source.OriginalString), static () => { })!;
            Require(relativePlayer.Source == source, "A relative media URI was rejected.");
        }

        var decodeFailure = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var missing = new Uri(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Guid.NewGuid():N}.mp4"));
        await Mount<MediaElement>(host, MediaPlayerElement(missing.AbsoluteUri) with
        {
            AutoPlay = true,
            OnMediaFailed = message => decodeFailure.TrySetResult(message)
        });
        var reason = await decodeFailure.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Require(!string.IsNullOrWhiteSpace(reason), "Media load failure had no description.");

        var mediaFailed = new List<string>();
        var ended = 0;
        var mediaElement = await Mount<MediaElement>(host,
            MediaPlayerElement("http://[") with
            {
                AutoPlay = true,
                OnMediaFailed = message => mediaFailed.Add(message),
                OnMediaEnded = () => ended++,
            });
        Require(mediaElement.LoadedBehavior == MediaState.Manual &&
                mediaElement.UnloadedBehavior == MediaState.Close,
            "MediaPlayerElement did not configure manual WPF playback behavior.");
        Require(mediaFailed.Count == 1 && mediaElement.Source is null,
            "A malformed media URI must fail once and clear the source. Source=" + mediaElement.Source + " errors=" + string.Join(", ", mediaFailed));
        mediaElement.RaiseEvent(new RoutedEventArgs(MediaElement.MediaEndedEvent));
        Require(ended == 1, "Native playback callbacks were not delivered.");
        var mountedMedia = mediaElement;
        host.Mount(new SingleElement(TextBlock("replacement")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        mountedMedia.RaiseEvent(new RoutedEventArgs(MediaElement.MediaEndedEvent));
        Require(ended == 1 && mountedMedia.Source is null,
            "Media source was not cleared when the element unmounted.");
    }

    private static void CheckNineGrid()
    {
        using var engine = new Reconciler();
        var descriptor = Image("").NineGrid(new Thickness(1)) with { Width = 12, Height = 12 };
        var image = (Image)engine.Mount(descriptor, static () => { })!;
        const uint red = 0xffff0000, blue = 0xff0000ff;
        uint[] pixels = [red, red, red, red, blue, red, red, red, red];
        image.Source = BitmapSource.Create(3, 3, 96, 96, PixelFormats.Bgra32, null, pixels, 12);
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        image.Measure(new Size(12, 12));
        image.Arrange(new Rect(0, 0, 12, 12));
        var rendered = new RenderTargetBitmap(12, 12, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(image);
        var output = new uint[144];
        rendered.CopyPixels(output, 48, 0);
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 12; x++)
            Require(output[12 * y + x] == (x is 0 or 11 || y is 0 or 11 ? red : blue),
                $"NineGrid did not preserve a one-pixel border at {x},{y}.");
    }

    private static async Task CheckTransport(ReactorHost host)
    {
        var enabled = MediaPlayerElement();
        var player = await Mount<MediaElement>(host, enabled);
        var layer = AdornerLayer.GetAdornerLayer(player) ?? throw new Exception("Missing media adorner layer.");
        var controls = layer.GetAdorners(player)?.SingleOrDefault(a => a.GetType().Name == "MediaTransport");
        Require(controls is not null && VisualTreeHelper.GetChild(controls, 0) is StackPanel { Children.Count: 3 },
            "Media transport did not attach its playback controls.");
        host.Mount(new SingleElement(TextBlock("replacement")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(layer.GetAdorners(player)?.Contains(controls!) != true, "Media transport was not detached.");
        player = await Mount<MediaElement>(host, enabled with { AreTransportControlsEnabled = false });
        Require(layer.GetAdorners(player)?.Any(a => a.GetType().Name == "MediaTransport") != true,
            "Disabled media controls are still visible.");
    }

    private static async Task<T> Mount<T>(ReactorHost host, Element element) where T : class
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return host.Content as T ?? throw new Exception(
            $"Expected mounted {typeof(T).Name}, got {host.Content?.GetType().Name ?? "null"}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }
}
