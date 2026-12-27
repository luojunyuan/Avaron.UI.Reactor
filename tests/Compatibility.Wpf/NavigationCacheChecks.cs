using System.Windows.Controls;
using Avaron.UI.Reactor.Navigation;
using Avaron.UI.Reactor.Hosting;

namespace Compatibility;

internal static class NavigationCacheChecks
{
    private sealed class NavigationRoot(NavigationCacheMode cacheMode, int cacheSize) : Component
    {
        internal NavigationHandle<string>? Handle { get; private set; }

        public override Element Render()
        {
            Handle = UseNavigation("home");
            return NavigationHost(Handle, route => TextBlock(route)) with
            {
                CacheMode = cacheMode,
                CacheSize = cacheSize
            };
        }
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        await CheckEnabled(host);
        await CheckDisabled(host);
        await CheckLru(host);
        await CheckRequired(host);
    }

    private static async Task CheckEnabled(ReactorHost host)
    {
        var root = new NavigationRoot(NavigationCacheMode.Enabled, 2);
        host.Mount(root);
        var home = Page(host);
        var nav = root.Handle!;
        if (!nav.Navigate("second")) throw new Exception("Enabled navigation did not push a route.");
        await host.WaitForIdleAsync();
        if (Page(host).Text != "second") throw new Exception("Enabled navigation rendered the wrong route.");
        if (!nav.GoBack()) throw new Exception("Enabled navigation could not go back.");
        await host.WaitForIdleAsync();
        if (!ReferenceEquals(home, Page(host)))
            throw new Exception("Enabled navigation did not restore the cached page control.");
    }

    private static async Task CheckDisabled(ReactorHost host)
    {
        var root = new NavigationRoot(NavigationCacheMode.Disabled, 2);
        host.Mount(root);
        var home = Page(host);
        var nav = root.Handle!;
        nav.Navigate("second");
        await host.WaitForIdleAsync();
        nav.GoBack();
        await host.WaitForIdleAsync();
        if (ReferenceEquals(home, Page(host)))
            throw new Exception("Disabled navigation retained a page control.");
    }

    private static async Task CheckLru(ReactorHost host)
    {
        var root = new NavigationRoot(NavigationCacheMode.Enabled, 1);
        host.Mount(root);
        var nav = root.Handle!;
        var home = Page(host);
        nav.Navigate("b");
        await host.WaitForIdleAsync();
        var b = Page(host);
        nav.Navigate("c");
        await host.WaitForIdleAsync();
        nav.GoBack();
        await host.WaitForIdleAsync();
        if (!ReferenceEquals(b, Page(host)))
            throw new Exception("LRU navigation did not retain the most recent page.");
        nav.GoBack();
        await host.WaitForIdleAsync();
        if (ReferenceEquals(home, Page(host)))
            throw new Exception("LRU navigation retained an evicted page.");
    }

    private static async Task CheckRequired(ReactorHost host)
    {
        var root = new NavigationRoot(NavigationCacheMode.Required, 1);
        host.Mount(root);
        var nav = root.Handle!;
        var home = Page(host);
        nav.Navigate("b");
        await host.WaitForIdleAsync();
        var b = Page(host);
        nav.Navigate("c");
        await host.WaitForIdleAsync();
        nav.GoBack();
        await host.WaitForIdleAsync();
        if (!ReferenceEquals(b, Page(host)))
            throw new Exception("Required navigation did not retain the intermediate page.");
        nav.GoBack();
        await host.WaitForIdleAsync();
        if (!ReferenceEquals(home, Page(host)))
            throw new Exception("Required navigation evicted a required page.");
    }

    private static TextBlock Page(ReactorHost host) =>
        (host.Content as Border)?.Child as TextBlock ??
        throw new Exception("Navigation host did not expose a text page.");
}
