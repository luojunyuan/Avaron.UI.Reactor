using Avaron.UI.Reactor.Hosting;
using Avaron.UI.Reactor.Navigation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Avaron.UI.Reactor.Animation;

namespace Compatibility;

internal static class DesktopChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        var log = new List<string>();
        NavigationHandle<int> nav = null!;
        bool block = true;
        host.Mount(ctx =>
        {
            nav = ctx.UseNavigation(0);
            return NavigationHost(nav, page => RenderEachTime(child =>
            {
                child.UseNavigationLifecycle(
                    onNavigatingTo: e =>
                    {
                        log.Add($"enter {page}");
                        if (page == 5) e.Cancel();
                    },
                    onNavigatedTo: e => log.Add($"arrived {page} {e.Mode}"),
                    onNavigatingFrom: e =>
                    {
                        log.Add($"leaving {page}");
                        if (block) e.Cancel();
                    },
                    onNavigatedFrom: e => log.Add($"left {page}"));
                return TextBlock(page.ToString());
            }));
        });
        if (nav.Navigate(1) || nav.CurrentRoute != 0) throw new Exception("Source guard did not cancel.");
        block = false;
        if (!nav.Navigate(2)) throw new Exception("Unexpected cancellation.");
        await host.WaitForIdleAsync();
        if (!log.SequenceEqual(["leaving 0", "leaving 0", "enter 2", "arrived 2 Push", "left 0"]))
            throw new Exception("Navigation lifecycle order: " + string.Join(",", log));
        nav.GoBack();
        await host.WaitForIdleAsync();
        if (!log.Contains("arrived 0 Pop")) throw new Exception("Back mode did not reach the destination.");
        nav.Navigate(5);
        await host.WaitForIdleAsync();
        if (host.Content is not Border { Child: TextBlock { Text: "0" } } || log.Last() != "enter 5")
            throw new Exception("Cancelled destination replaced the visible page.");

        var icon = WindowIcon.FromRgba([50, 100, 150, 255], 1, 1);
        var key = WindowKey.Of("test-icon");
        Action<string> change = null!;
        ReactorTrayIcon? tray = null;
        host.Mount(ctx =>
        {
            var (caption, set) = ctx.UseState("initial");
            change = set;
            var displays = ctx.UseDisplays();
            if (displays.Count == 0 || !displays.Contains(ReactorDisplay.Primary) ||
                ReactorDisplay.NearestTo(0, 0).Dpi == 0 || ctx.UseIsCovered())
                throw new Exception("Display enumeration or embedded window coverage failed.");
            tray = ctx.UseTrayIcon(new TrayIconSpec(icon, caption, key, IsVisible: false));
            return TextBlock(caption);
        });
        var first = tray ?? throw new Exception("Tray registration failed.");
        change("edited");
        await host.WaitForIdleAsync();
        if (tray != first || tray.Tooltip != "edited" || ReactorApp.FindTrayIcon(key) != tray)
            throw new Exception("Tray icon was recreated or retained an old spec.");
        host.Mount(_ => TextBlock("unmounted"));
        if (ReactorApp.FindTrayIcon(key) != null) throw new Exception("Tray icon survived unmount.");

        using var cache = new QueryCache();
        var callbacks = new List<string>();
        Mutation<int, int> mutation = null!;
        host.Mount(ctx =>
        {
            mutation = ctx.UseMutation<int, int>((input, _) => Task.FromResult(input + 1), cache,
                new(OnOptimistic: x => callbacks.Add($"start{x}"),
                    OnSuccess: (result, x) => callbacks.Add($"done{result}"), InvalidateKeys: ["item"]));
            return TextBlock(mutation.LastResult.ToString());
        });
        if (await mutation.RunAsync(3) != 4 || mutation.LastResult != 4 || !callbacks.SequenceEqual(["start3", "done4"]))
            throw new Exception("Mutation did not deliver the expected callbacks.");
        mutation.Reset();
        await host.WaitForIdleAsync();
        if (mutation.IsPending || mutation.LastResult != 0) throw new Exception("Mutation reset failed.");
        var chord = Accelerator(VirtualKey.K, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu);
        if (chord is not { Key: VirtualKey.K, Modifiers: VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu } ||
            chord != Accelerator(Key.K, ModifierKeys.Control | ModifierKeys.Alt))
            throw new Exception("Virtual key mapping failed.");

        host.Mount(_ => ScrollView(TextBlock("example").Height(450)).ZoomMode(ScrollingZoomMode.Enabled)
            .ZoomRange(1, 3).AnchorRatio(.5, .5).VerticalScrollMode(ScrollingScrollMode.Enabled));
        var surface = (ScrollView)host.Content;
        surface.ZoomTo(4);
        if (!surface.ZoomEnabled || surface.ZoomFactor != 3 || surface.Content is not TextBlock { LayoutTransform: ScaleTransform { ScaleY: 3 } })
            throw new Exception("Zoom range was not enforced.");
        var image = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 255, 255 }, 4);
        host.Mount(_ => AnimatedIcon(fallbackIconSource: new IconSource(image)));
        if (host.Content is not AnimatedIcon animated || !ReferenceEquals(image, animated.Source))
            throw new Exception("Animated icon fallback failed.");
        host.Mount(_ => AnimatedVisualPlayer().Set(player => player.Frames = [BitmapFrame.Create(image)]));
        if (host.Content is not AnimatedVisualPlayer { Source: BitmapFrame }) throw new Exception("Frame initialization failed.");
        Action<float> turn = null!;
        host.Mount(ctx =>
        {
            var (angle, setAngle) = ctx.UseState(0f);
            turn = setAngle;
            return TextBlock("transform").Background(AcrylicBrush(Colors.CornflowerBlue)).Scale(2).Rotation(angle)
                .Translation(5, 6, 0).Animate(Curve.Linear(30));
        });
        turn(60);
        await host.WaitForIdleAsync();
        if (host.Content is not TextBlock { RenderTransform: TransformGroup group, Background: SolidColorBrush }
            || group.Children[0] is not ScaleTransform { ScaleX: 2 } || group.Children[2] is not TranslateTransform { X: 5 }
            || (double)group.Children[1].GetAnimationBaseValue(RotateTransform.AngleProperty) != 60)
            throw new Exception("WPF transform composition failed.");

        // Exercise the native WPF adapter without starting Edge or reaching a remote service.
        host.Mount(_ => WebView2().Set(view => view.Tag = "native"));
        if (host.Content is not Microsoft.Web.WebView2.Wpf.WebView2 { Tag: "native" })
            throw new Exception("WebView2 adapter not mounted.");
        host.Mount(_ => MapControl(zoomLevel: 3));
        if (host.Content is not MapControl { ZoomLevel: 3, Content: TextBlock { } })
            throw new Exception("A map without a service key must not start a browser.");

        Action<int> patch = null!;
        int tipDisposed = 0, unmounts = 0;
        host.Mount(ctx =>
        {
            var (step, set) = ctx.UseState(0);
            patch = set;
            var target = Button("drop").OnUnmount(_ => unmounts++);
            if (step == 2) return target;
            target = target.OnPan(_ => { });
            if (step == 1) return target;
            return target.OnDrop((string _) => { }).Resources(r => r.Set("accent", Brushes.Red))
                .WithToolTip(RenderEachTime(tip =>
                {
                    tip.UseEffect(() => () => tipDisposed++);
                    return TextBlock("tip");
                }));
        });
        var original = (Button)host.Content;
        if (!original.AllowDrop || !original.Resources.Contains("accent") ||
            original.ToolTip is not ToolTip { Content: ReactorHost { Content: TextBlock { Text: "tip" } } })
            throw new Exception("Native modifiers were not installed.");
        patch(1);
        await host.WaitForIdleAsync();
        if (original != host.Content || original.AllowDrop || original.ToolTip != null || original.Resources.Contains("accent")
            || tipDisposed != 1 || unmounts != 0)
            throw new Exception("Removed modifiers survived a patch or triggered an unrelated unmount.");
        patch(2);
        await host.WaitForIdleAsync();
        host.Mount(_ => TextBlock("finished"));
        if (tipDisposed != 1 || unmounts != 1) throw new Exception("Duplicate modifier cleanup.");

        int childCleanup = 0;
        host.Mount(_ => ErrorBoundary(RenderEachTime(child =>
        {
            var (step, set) = child.UseState(0);
            patch = set;
            child.UseEffect(() => () => childCleanup++);
            return step == 0 ? TextBlock("ok") : throw new InvalidOperationException("local update failed");
        }), ex => TextBlock(ex.Message)));
        patch(1);
        await host.WaitForIdleAsync();
        if (host.Content is not Border { Child: TextBlock { Text: "local update failed" } } || childCleanup != 1)
            throw new Exception("Error boundary missed a child-local update or did not dispose the child.");

        int clicked = -1;
        host.Mount(_ => ListView(TextBlock("a"), TextBlock("b")).ItemClick(index => clicked = index));
        await host.WaitForIdleAsync();
        var list = (ListView)host.Content;
        var second = (ListViewItem)list.ItemContainerGenerator.ContainerFromIndex(1);
        second.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            { RoutedEvent = Mouse.MouseUpEvent });
        if (clicked != 1) throw new Exception("A single click must invoke the clicked item even without a selection.");
    }
}
