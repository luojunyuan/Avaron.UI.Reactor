using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Avaron.UI.Reactor.Advanced.Win2D;
using Avaron.UI.Reactor.Docking;
using Avaron.UI.Reactor.Docking.Native;

namespace Compatibility;

internal static class CanvasProtocolChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        await VerifyManualCanvas(host);
        await VerifyAnimatedCanvas(host);
        await VerifyVirtualCanvas(host);
        await VerifyDockingRegistration(host);
    }

    private static async Task VerifyManualCanvas(ReactorHost host)
    {
        var draws = 0;
        Action<int> setRedrawKey = null!;
        host.Mount(ctx =>
        {
            var (key, set) = ctx.UseState(0);
            setRedrawKey = set;
            return Factories.Win2DCanvas((_, _) => draws++, key)
                .Width(140)
                .Height(60);
        });
        await host.WaitForIdleAsync();
        host.UpdateLayout();
        var canvas = host.Content as CanvasControl
            ?? throw new InvalidOperationException("Win2DCanvas did not mount a WPF CanvasControl.");
        canvas.Invalidate();
        await Dispatcher.Yield(DispatcherPriority.Render);
        Require(draws > 0, "Win2DCanvas did not dispatch its draw callback.");

        var before = draws;
        setRedrawKey(1);
        await host.WaitForIdleAsync();
        Require(ReferenceEquals(canvas, host.Content), "Win2DCanvas replaced its control during an update.");
        await Dispatcher.Yield(DispatcherPriority.Render);
        Require(draws > before, "Win2DCanvas redraw key did not invalidate the same control.");

        host.Mount(_ => TextBlock("canvas released"));
        await host.WaitForIdleAsync();
        Require(canvas.Parent is null, "Win2DCanvas remained attached after unmount.");
    }

    private static async Task VerifyAnimatedCanvas(ReactorHost host)
    {
        var updates = 0;
        var draws = 0;
        Action<bool> setPaused = null!;
        host.Mount(ctx =>
        {
            var (paused, set) = ctx.UseState(false);
            setPaused = set;
            return Factories.Win2DAnimatedCanvas(
                (_, _) => updates++,
                (_, _, _) => draws++)
                .TargetFps(120)
                .Paused(paused)
                .Width(140)
                .Height(60);
        });
        await host.WaitForIdleAsync();
        var canvas = host.Content as CanvasAnimatedControl
            ?? throw new InvalidOperationException("Win2DAnimatedCanvas did not mount a WPF CanvasAnimatedControl.");
        await Task.Delay(100);
        Require(updates > 0 && draws > 0, "Win2DAnimatedCanvas did not run its update and draw callbacks.");

        setPaused(true);
        await host.WaitForIdleAsync();
        var pausedUpdates = updates;
        Require(canvas.Paused, "Win2DAnimatedCanvas did not apply its paused state.");
        await Task.Delay(60);
        Require(updates == pausedUpdates, "A paused Win2DAnimatedCanvas kept invoking OnUpdate.");

        setPaused(false);
        await host.WaitForIdleAsync();
        await Task.Delay(100);
        Require(!canvas.Paused && updates > pausedUpdates,
            "Win2DAnimatedCanvas did not resume after an update.");

        host.Mount(_ => TextBlock("animated canvas released"));
        await host.WaitForIdleAsync();
        Require(canvas.Parent is null, "Win2DAnimatedCanvas remained attached after unmount.");
    }

    private static async Task VerifyVirtualCanvas(ReactorHost host)
    {
        var regions = 0;
        var drawnRegions = new List<Rect>();
        Action<int> setVersion = null!;
        host.Mount(ctx =>
        {
            var (version, set) = ctx.UseState(0);
            setVersion = set;
            var invalidated = version == 0 ? null : (IReadOnlyList<Rect>)[new Rect(12, 14, 20, 18)];
            return Factories.Win2DVirtualCanvas((_, region) =>
            {
                regions++;
                drawnRegions.Add(region);
            }, new Size(320, 240)) with
            {
                InvalidateRegions = invalidated
            };
        });
        await host.WaitForIdleAsync();
        host.UpdateLayout();
        var canvas = host.Content as CanvasVirtualControl
            ?? throw new InvalidOperationException("Win2DVirtualCanvas did not mount a WPF CanvasVirtualControl.");
        await Dispatcher.Yield(DispatcherPriority.Render);
        Require(regions > 0, "Win2DVirtualCanvas did not render its initial region.");

        var before = regions;
        setVersion(1);
        await host.WaitForIdleAsync();
        Require(ReferenceEquals(canvas, host.Content), "Win2DVirtualCanvas replaced its control during an update.");
        await Dispatcher.Yield(DispatcherPriority.Render);
        Require(regions > before && drawnRegions.Any(region => region == new Rect(12, 14, 20, 18)),
            "Win2DVirtualCanvas did not draw the requested invalidated region.");

        host.Mount(_ => TextBlock("virtual canvas released"));
        await host.WaitForIdleAsync();
        Require(canvas.Parent is null, "Win2DVirtualCanvas remained attached after unmount.");
    }

    private static async Task VerifyDockingRegistration(ReactorHost host)
    {
        DockingNativeInterop.Register(host.Reconciler);
        DockingNativeInterop.Register(host.Reconciler);
        var manager = new DockManager
        {
            Layout = new DockTabGroup([
                new Document { Key = "canvas-protocol", Title = "Canvas protocol", Content = TextBlock("dock") }
            ])
        };
        host.Mount(_ => manager);
        await host.WaitForIdleAsync();
        Require(DockHostRegistry.Snapshot().Any(record => ReferenceEquals(record.Manager, manager)),
            "DockingNativeInterop did not register the mounted DockManager host.");

        host.Mount(_ => TextBlock("docking released"));
        await host.WaitForIdleAsync();
        Require(DockHostRegistry.Snapshot().All(record => !ReferenceEquals(record.Manager, manager)),
            "DockingNativeInterop left a host registry entry after unmount.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
