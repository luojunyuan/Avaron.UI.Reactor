using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;

namespace Avaron.UI.Reactor;

public sealed record WebView2Element(Uri? Source = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new Uri? Source { get; init; } = Source;
    public Action<Uri>? OnNavigationStarting { get; init; }
    public Action<Uri>? OnNavigationCompleted { get; init; }
    public Action<string>? OnWebMessageReceived { get; init; }
    public Action? OnCoreWebView2Initialized { get; init; }

    private sealed class Browser : WebView2
    {
        internal WebView2Element? Current;
        internal Browser()
        {
            CoreWebView2InitializationCompleted += (_, e) =>
            {
                if (e.IsSuccess) Current?.OnCoreWebView2Initialized?.Invoke();
            };
            NavigationStarting += (_, e) =>
            {
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var url)) Current?.OnNavigationStarting?.Invoke(url);
            };
            NavigationCompleted += (_, _) =>
            {
                if (Source is { } url) Current?.OnNavigationCompleted?.Invoke(url);
            };
            WebMessageReceived += (_, args) =>
            {
                if (Current?.OnWebMessageReceived is not { } callback) return;
                string payload;
                try { payload = args.TryGetWebMessageAsString(); }
                catch (Exception ex) when (ex is ArgumentException or COMException) { payload = args.WebMessageAsJson; }
                callback(payload);
            };
        }
    }
    internal override FrameworkElement Create() => new Browser();
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var browser = (Browser)control;
        browser.Current = this;
        if (Source is not null && Source != (previous as WebView2Element)?.Source) browser.Source = Source;
        else if (Source is null && previous is WebView2Element { Source: not null }) browser.Source = new Uri("about:blank");
    }
    internal override void Release(FrameworkElement control)
    {
        var browser = (Browser)control;
        browser.Current = null;
        browser.Dispose();
    }
}

/// <summary>Hosts the Azure Maps Web SDK. No SDK or map requests are made until a token is supplied.</summary>
public sealed class MapControl : ContentControl, IDisposable
{
    private WebView2? _browser;
    public string? MapServiceToken { get; private set; }
    public double ZoomLevel { get; private set; } = 1;
    internal void SetMap(string? token, double zoom)
    {
        if (!double.IsFinite(zoom) || zoom is < 0 or > 24) throw new ArgumentOutOfRangeException(nameof(zoom));
        var oldToken = MapServiceToken;
        if (Equals(token, oldToken) && zoom == ZoomLevel && Content != null) return;
        MapServiceToken = token;
        ZoomLevel = zoom;
        if (string.IsNullOrWhiteSpace(token))
        {
            Dispose();
            Content = new TextBlock { Text = "An Azure Maps subscription key is required.", TextWrapping = TextWrapping.Wrap };
            return;
        }
        if (_browser == null)
        {
            _browser = new WebView2();
            Content = _browser;
        }
        var keyJson = JsonSerializer.Serialize(token);
        var zoomJson = JsonSerializer.Serialize(zoom);
        _browser.NavigateToString($$"""
            <!doctype html>
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline' https://atlas.microsoft.com; style-src 'unsafe-inline' https://atlas.microsoft.com; worker-src blob:; img-src data: blob: https://*.atlas.microsoft.com https://atlas.microsoft.com; connect-src https://*.atlas.microsoft.com https://atlas.microsoft.com">
            <link rel="stylesheet" href="https://atlas.microsoft.com/sdk/javascript/mapcontrol/3/atlas.min.css">
            <style>html,body,#map{height:100%;margin:0}</style>
            <div id="map"></div>
            <script src="https://atlas.microsoft.com/sdk/javascript/mapcontrol/3/atlas.min.js"></script>
            <script>
            const map = new atlas.Map('map', {
              zoom: {{zoomJson}},
              authOptions: { authType: 'subscriptionKey', subscriptionKey: {{keyJson}} }
            });
            </script>
            """);
    }
    public void Dispose()
    {
        Content = null;
        _browser?.Dispose();
        _browser = null;
    }
}

public sealed record MapControlElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? MapServiceToken { get; init; }
    public double ZoomLevel { get; init; } = 1;
    internal override bool OwnsVisualChildren => true;
    internal override FrameworkElement Create() => new MapControl();
    internal override void Patch(FrameworkElement control, Element? previous) =>
        ((MapControl)control).SetMap(MapServiceToken, ZoomLevel);
    internal override void Release(FrameworkElement control) => ((MapControl)control).Dispose();
}

public static partial class Factories
{
    public static WebView2Element WebView2(Uri? source = null) => new(source);
    public static MapControlElement MapControl(string? mapServiceToken = null, double zoomLevel = 1) =>
        new() { MapServiceToken = mapServiceToken, ZoomLevel = zoomLevel };
}

public static partial class ElementExtensions
{
    public static WebView2Element Set(this WebView2Element el, Action<WebView2> configure) => el.ConfigureNative(c => configure((WebView2)c));
    public static WebView2Element NavigationStarting(this WebView2Element el, Action<Uri> handler) => el with { OnNavigationStarting = handler };
    public static WebView2Element NavigationCompleted(this WebView2Element el, Action<Uri> handler) => el with { OnNavigationCompleted = handler };
    public static WebView2Element CoreWebView2Initialized(this WebView2Element el, Action handler) => el with { OnCoreWebView2Initialized = handler };
    public static WebView2Element WebMessageReceived(this WebView2Element el, Action<string> handler) => el with { OnWebMessageReceived = handler };
    public static MapControlElement Set(this MapControlElement el, Action<MapControl> configure) => el.ConfigureNative(c => configure((MapControl)c));
}
