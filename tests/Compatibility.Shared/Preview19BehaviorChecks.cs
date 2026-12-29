namespace Compatibility;

internal static class Preview19BehaviorChecks
{
#if WINUI
    private sealed class SingleElement(Element value) : Component
    {
        public override Element Render() => value;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        ReactorApp.RegisterAllBuiltIns();

        async Task<string> Tag(Element element, string marker, string nativeType)
        {
            host.Mount(new SingleElement(element));
            await host.WaitForIdleAsync();
            var dispatcher = ReactorApp.UIDispatcher
                ?? throw new InvalidOperationException("The WinUI preview.19 probe has no dispatcher.");
            var completion = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!dispatcher.TryEnqueue(DispatcherQueuePriority.Low, () => completion.TrySetResult(null)))
                throw new InvalidOperationException("The WinUI preview.19 probe could not yield the dispatcher.");
            await completion.Task;
            await host.WaitForIdleAsync();
            var content = host.Window.Content as DependencyObject
                ?? throw new InvalidOperationException("The WinUI preview.19 probe did not mount a FrameworkElement.");
            return ContainsType(content, nativeType) ? marker : "unset";
        }

        static bool ContainsType(DependencyObject node, string typeName)
        {
            if (node.GetType().Name == typeName)
                return true;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            {
                if (ContainsType(VisualTreeHelper.GetChild(node, index), typeName))
                    return true;
            }
            return false;
        }

        var items = new[] { 1, 2 };
        var itemView = new ItemsViewElement<int>(items, value => value.ToString(),
            (value, _) => ItemContainer(TextBlock(value.ToString())));
        var list = new TemplatedListViewElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var grid = new TemplatedGridViewElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var flip = new TemplatedFlipViewElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var tree = new TemplatedTreeViewElement<int>(items, value => value.ToString(),
            value => [], value => TextBlock(value.ToString()));
        var horizontal = new LazyHStackElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var vertical = new LazyVStackElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));

        var tags = new[]
        {
            "items=" + await Tag(itemView.Set(_ => { }), "items", "ItemsView"),
            "list=" + await Tag(list.Set(_ => { }), "list", "ListView"),
            "grid=" + await Tag(grid.Set(_ => { }), "grid", "GridView"),
            "flip=" + await Tag(flip.Set(_ => { }), "flip", "FlipView"),
            "tree=" + await Tag(tree.Set(_ => { }), "tree", "TreeView"),
            "lazy-h=" + await Tag(horizontal.Set(_ => { }), "lazy-h", "ScrollViewer"),
            "lazy-v=" + await Tag(vertical.Set(_ => { }), "lazy-v", "ScrollViewer")
        };
        Preview19BehaviorCases.SetPlatform(tags);
        host.Mount(new InputCase());
        await host.WaitForIdleAsync();
    }
#else
    private sealed class SingleElement(Element value) : Component
    {
        public override Element Render() => value;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        async Task<string> Tag(Element element)
        {
            host.Mount(new SingleElement(element));
            await host.WaitForIdleAsync();
            var control = host.Content as FrameworkElement
                ?? throw new InvalidOperationException("The WPF preview.19 probe did not mount a FrameworkElement.");
            return control.Tag?.ToString() ?? "unset";
        }

        var items = new[] { 1, 2 };
        var itemView = new ItemsViewElement<int>(items, value => value.ToString(),
            (value, _) => ItemContainer(TextBlock(value.ToString())));
        var list = new TemplatedListViewElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var grid = new TemplatedGridViewElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var flip = new TemplatedFlipViewElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var tree = new TemplatedTreeViewElement<int>(items, value => value.ToString(),
            value => [], value => TextBlock(value.ToString()));
        var horizontal = new LazyHStackElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));
        var vertical = new LazyVStackElement<int>(items, value => value.ToString(),
            (value, _) => TextBlock(value.ToString()));

        var tags = new[]
        {
            "items=" + await Tag(itemView.Set(control => control.Tag = "items")),
            "list=" + await Tag(list.Set(control => control.Tag = "list")),
            "grid=" + await Tag(grid.Set(control => control.Tag = "grid")),
            "flip=" + await Tag(flip.Set(control => control.Tag = "flip")),
            "tree=" + await Tag(tree.Set(control => control.Tag = "tree")),
            "lazy-h=" + await Tag(horizontal.Set(control => control.Tag = "lazy-h")),
            "lazy-v=" + await Tag(vertical.Set(control => control.Tag = "lazy-v"))
        };
        Preview19BehaviorCases.SetPlatform(tags);
        host.Mount(new InputCase());
        await host.WaitForIdleAsync();
    }
#endif
}
