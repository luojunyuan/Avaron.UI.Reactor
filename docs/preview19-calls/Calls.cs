// Compile only. Both platforms must receive the same calls and named arguments.
#if WINUI
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Core.V1Protocol.Descriptor;
using Microsoft.UI.Reactor.Hosting;
using Microsoft.UI.Reactor.Charting;
using Microsoft.UI.Reactor.Charting.D3;
using Color = Windows.UI.Color;
using NativeButton = Microsoft.UI.Xaml.Controls.Button;
#else
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Core.V1Protocol.Descriptor;
using Avaron.UI.Reactor.Hosting;
using Avaron.UI.Reactor.Charting;
using Avaron.UI.Reactor.Charting.D3;
using Color = System.Windows.Media.Color;
using NativeButton = System.Windows.Controls.Button;
#endif
internal static class Calls
{
    static void Named(ChartElement<int> chart, PieChartElement<int> pie,
        DescriptorHandler<ButtonElement, NativeButton> handler, D3Color color)
    {
        CommandBindings.EffectiveCallback(userCallback: null, cmd: null);
        CommandBindings.Invoke(cmd: null);
        handler.Update(ctx: default, oldEl: null, newEl: null, ctrl: null);
        chart.ChartBackground(background: default(Color));
        chart.ChartBackground(background: color);
        chart.ChartBackground(background: "#112233");
        pie.ChartBackground(background: default(Color));
        pie.ChartBackground(background: color);
        pie.ChartBackground(background: "#112233");
        D3Charts.Brush(c: color);
        D3Charts.Brush(c: color, opacity: 0.5);
        D3Charts.Gray(v: 80);
        D3Charts.Fmt(v: 1200);
        D3Charts.ChartSeries(seriesIndex: 1);
        D3Charts.ChartSeriesMarker(seriesIndex: 2);
        D3Charts.ChartSeriesDash(seriesIndex: 3);
    }
    static void Native(FlyoutElement fly, ItemsViewElement<int> items, LazyVStackElement<int> v,
        LazyHStackElement<int> h, TemplatedListViewElement<int> list, TemplatedGridViewElement<int> grid,
        TemplatedFlipViewElement<int> flip, TemplatedTreeViewElement<int> tree)
    {
        fly.Set(configure: _ => { });
        items.Set(configure: _ => { });
        h.Set(configure: _ => { });
        v.Set(configure: _ => { });
        list.Set(configure: _ => { });
        grid.Set(configure: _ => { });
        flip.Set(configure: _ => { });
        tree.Set(configure: _ => { });
    }
    static void Members(ReactorHostControl host, SplitButtonElement split, ToggleSplitButtonElement toggle,
        StackElement stack, GridElement grid, WrapGridElement wrap, RelativePanelElement relative,
        FlexElement flex, CanvasElement canvas, GroupElement group)
    {
        host.OnRenderComplete = (_, _, _) => { };
        host.RenderErrorHandler = host.EffectiveRenderErrorHandler;
        _ = host.IsIdle;
        _ = host.WaitForIdleAsync(maxYields: 1);
        _ = split with { Label = "a", Flyout = null, ContentElement = null };
        _ = toggle with { Label = "b", Flyout = null, ContentElement = null };
        _ = stack with { Orientation = stack.Orientation, Spacing = 1 };
        _ = stack with { Children = [] };
        _ = grid with { Children = [] };
        _ = wrap with { Children = [] };
        _ = relative with { Children = [] };
        _ = flex with { Children = [] };
        _ = canvas with { Children = [] };
        _ = group with { Children = [] };
        _ = new FrameElement();
        _ = Create<FrameElement>();
    }
    static T Create<T>() where T : new() => new();

    static void Options(ExpanderElement expander, NumberBoxElement number, RichTextInline inline)
    {
        _ = expander with { ContentTransitions = null };
        _ = number with { NumberFormatter = null };
        _ = inline with { FontFamily = "Arial" };
    }
}
