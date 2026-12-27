using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Compatibility;

internal static class ScrollChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        await VerifyClassicScrollViewer(host);
        await VerifyModernScrollView(host);
        await VerifyScrollLinkedAnimation(host);
    }

    private static async Task VerifyClassicScrollViewer(ReactorHost host)
    {
        var callbackCount = 0;
        ScrollViewerViewChangedEventArgs? callbackArgs = null;
        host.Mount(_ => ScrollViewer(TextBlock("classic").Height(1000))
            .HorizontalScrollMode(ScrollMode.Disabled)
            .VerticalScrollMode(ScrollMode.Enabled)
            .ZoomMode(ZoomMode.Enabled)
            .ViewChanged(args =>
            {
                callbackCount++;
                callbackArgs = args;
            }));
        await host.WaitForIdleAsync();

        var viewer = host.Content as ScrollViewer ?? throw new InvalidOperationException("ScrollViewer did not mount.");
        Check(viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled,
            "Disabled horizontal scrolling did not disable the WPF bar.");
        Check(viewer.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled,
            "Enabled vertical scrolling disabled the WPF bar.");
        viewer.ScrollToVerticalOffset(40);
        await host.WaitForIdleAsync();
        Check(callbackCount > 0 && callbackArgs is { IsIntermediate: false },
            "ScrollViewer.ViewChanged did not report a WPF ScrollChanged event.");

        host.Mount(_ => TextBlock("released"));
        await host.WaitForIdleAsync();
        var before = callbackCount;
        viewer.ScrollToVerticalOffset(80);
        Check(callbackCount == before, "A released ScrollViewer kept its ViewChanged callback.");
    }

    private static async Task VerifyModernScrollView(ReactorHost host)
    {
        var callbackCount = 0;
        host.Mount(_ => ScrollView(TextBlock("modern").Height(1000))
            .ContentOrientation(ScrollingContentOrientation.Both)
            .HorizontalScrollMode(ScrollingScrollMode.Enabled)
            .VerticalScrollMode(ScrollingScrollMode.Enabled)
            .ZoomMode(ScrollingZoomMode.Enabled)
            .ZoomRange(.5, 2)
            .AnchorRatio(.25, .75)
            .ViewChanged(() => callbackCount++));
        await host.WaitForIdleAsync();

        var view = host.Content as ScrollView ?? throw new InvalidOperationException("ScrollView did not mount.");
        Check(view.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled &&
              view.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled,
            "ScrollView content orientation did not enable both axes.");
        Check(view.ZoomEnabled && view.MinZoomFactor == .5 && view.MaxZoomFactor == 2 &&
              view.HorizontalAnchorRatio == .25 && view.VerticalAnchorRatio == .75,
            "ScrollView zoom and anchor properties were not projected.");
        view.ZoomTo(4);
        Check(view.ZoomFactor == 2 && view.Content is TextBlock { LayoutTransform: ScaleTransform { ScaleX: 2, ScaleY: 2 } },
            "ScrollView did not clamp and apply its zoom range.");
        view.ScrollToVerticalOffset(35);
        await host.WaitForIdleAsync();
        Check(callbackCount > 0, "ScrollView.ViewChanged did not report a settled WPF scroll event.");
    }

    private static async Task VerifyScrollLinkedAnimation(ReactorHost host)
    {
        var source = new ScrollView
        {
            Width = 120,
            Height = 120,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            Content = new TextBlock { Text = "source", Height = 1000 },
        };
        var targetRef = TypedElementRef.Create<TextBlock>();
        host.Mount(_ => HStack(
            new WpfNativeInstanceElement(source),
            TextBlock("animated").Ref(targetRef).ScrollLinked(source, animation => animation
                .Parallax(.5f)
                .FadeOut(0, 100))));
        await host.WaitForIdleAsync();

        var target = targetRef.Current ?? throw new InvalidOperationException("Scroll-linked target did not mount.");
        source.ScrollToVerticalOffset(40);
        await host.WaitForIdleAsync();
        Check(Math.Abs(target.RenderTransform.Value.OffsetY + 20) < .01 &&
              Math.Abs(target.Opacity - .6) < .01,
            $"Scroll-linked expressions were not projected onto the WPF target: offset={source.VerticalOffset}, " +
            $"transform={target.RenderTransform?.GetType().Name}:{target.RenderTransform?.Value}, opacity={target.Opacity}.");

        host.Mount(_ => TextBlock("released"));
        await host.WaitForIdleAsync();
        Check(target.RenderTransform is { } restored && restored.Value == Matrix.Identity &&
              Math.Abs(target.Opacity - 1) < .01,
            "Scroll-linked animation state survived unmount.");
    }
}
