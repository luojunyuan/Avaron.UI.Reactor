using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Avaron.UI.Reactor.Input;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

internal static class DragChecks
{
    private sealed class SingleElement : Component
    {
        private readonly Element _element;

        internal SingleElement(Element element) => _element = element;

        public override Element Render() => _element;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var text = new DragData()
            .WithText("hello")
            .WithHtml("<b>hello</b>")
            .WithRtf(@"{\rtf1 hello}")
            .WithUri(new Uri("https://example.test/item"));
        Require(text.TryGetText(out var plain) && plain == "hello",
            "WPF drag text did not round-trip.");
        Require(text.TryGetHtml(out var html) && html.Contains("hello", StringComparison.Ordinal),
            "WPF drag HTML did not round-trip.");
        Require(text.TryGetRtf(out var rtf) && rtf.Contains("hello", StringComparison.Ordinal),
            "WPF drag RTF did not round-trip.");
        Require(text.TryGetUri(out var uri) && uri.AbsoluteUri == "https://example.test/item",
            "WPF drag URI did not round-trip.");

        // Use an in-memory IDataObject so neither the clipboard nor Explorer is touched.
        var nativeData = new DataObject();
        nativeData.SetData(DataFormats.UnicodeText, "中文");
        nativeData.SetData(DataFormats.Html, "ok");
        var import = typeof(DragData).GetMethod("FromDataObject",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .CreateDelegate<Func<IDataObject, int, DragData>>();
        var below = import(nativeData, 5);
        Require(!below.TryGetText(out _) && below.TryGetHtml(out var shortHtml) && shortHtml == "ok",
            "The per-format limit must count encoded bytes and keep smaller formats.");
        Require(import(nativeData, 6).TryGetText(out var boundary) && boundary == "中文",
            "A payload exactly at the byte limit was rejected.");
        var typed = DragData.Typed(new Card("c1", "Card"));
        Require(typed.TryGetTypedPayload<Card>(out var card) && card.Id == "c1",
            "WPF typed drag payload did not round-trip.");
        Require(typed.HasFormat(DragData.TypedFormatId<Card>()),
            "WPF typed drag format was not advertised.");

        var calls = 0;
        var lazy = new DragData().WithText(() =>
        {
            calls++;
            return "lazy";
        });
        Require(calls == 0, "WPF drag provider ran while configuring the payload.");
        Require((await lazy.GetTextAsync()) == "lazy" && calls == 1,
            "WPF drag provider did not resolve on demand.");

        Require(DragOperationNegotiation.Negotiate(
            DragOperations.Copy | DragOperations.Move,
            DragOperations.Copy | DragOperations.Move) == DragOperations.Move,
            "Drag operation negotiation did not prefer Move.");
        Require(DragOperationNegotiation.Negotiate(DragOperations.Copy, DragOperations.Link) == DragOperations.None,
            "Drag operation negotiation accepted a disjoint operation.");

        var args = new DragTargetArgs(
            typed,
            new Point(4, 8),
            DragOperations.All,
            DragDropModifiers.Ctrl | DragDropModifiers.LeftButton,
            new DragUIOverrideHandle());
        args.UIOverride.Caption = "Drop card";
        args.UIOverride.IsGlyphVisible = false;
        args.AcceptedOperation = DragOperations.Copy;
        Require(args.Modifiers.HasFlag(DragDropModifiers.Ctrl) &&
                args.UIOverride.Caption == "Drop card" &&
                args.AcceptedOperation == DragOperations.Copy,
            "Drag target arguments did not retain WPF modifiers or UI overrides.");

        var ended = new DragEndContext(DragOperations.Move, false);
        Require(ended.CompletedOperation == DragOperations.Move && !ended.WasCancelled,
            "Drag end context did not retain the completed operation.");
        var cancelled = new DragEndContext(DragOperations.None, true);
        Require(cancelled.WasCancelled && cancelled.CompletedOperation == DragOperations.None,
            "Drag end context did not retain cancellation.");

        var sourceData = DragData.Typed(new Card("source", "Source"));
        var sourceElement = Button("source")
            .OnDragStart(() => sourceData, DragOperations.Copy | DragOperations.Move);
        await Mount<Button>(host, sourceElement);
        Require(sourceElement.Modifiers.DragSource is { } sourceConfig &&
                sourceConfig.AllowedOperations == (DragOperations.Copy | DragOperations.Move),
            "Drag source configuration was not stored on ElementModifiers.");

        var targetElement = Button("target").OnDrop<ButtonElement, Card>(_ => { }, DragOperations.Copy);
        var target = await Mount<Button>(host, targetElement);
        Require(target.AllowDrop && targetElement.Modifiers.DropTarget is { } targetConfig &&
                targetConfig.AcceptedOperations == DragOperations.Copy,
            "WPF drop target was not enabled from ElementModifiers.");

        var direct = new ElementModifiers { DropTarget = new DropTargetConfig { MaxPayloadBytes = 32 } };
        Action<bool> change = null!;
        host.Mount(ctx =>
        {
            var (enabled, set) = ctx.UseState(true);
            change = set;
            return Button("direct") with { Modifiers = enabled ? direct.Merge(new() { Width = 80 }) : new() };
        });
        await host.WaitForIdleAsync();
        var initial = (Button)host.Content;
        Require(initial.AllowDrop, "Assigning DropTarget directly did not enable native drops.");
        change(false);
        await host.WaitForIdleAsync();
        Require(ReferenceEquals(initial, host.Content) && !initial.AllowDrop,
            "Removing a direct DropTarget must detach from a reused control.");
        var oldTarget = target;
        await Mount<Button>(host, Button("replacement"));
        Require(!oldTarget.AllowDrop,
            "WPF drop handlers survived element replacement.");
    }

    private static async Task<T> Mount<T>(ReactorHost host, Element element)
        where T : class
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return host.Content as T ?? throw new Exception(
            $"Expected mounted control of type {typeof(T).Name}, got {host.Content?.GetType().Name ?? "null"}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    private sealed record Card(string Id, string Title);
}
