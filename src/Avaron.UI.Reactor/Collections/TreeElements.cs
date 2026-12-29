using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor;

public enum TreeViewSelectionMode
{
    None,
    Single,
    Multiple,
}

/// <summary>A node consumed by the node-mode TreeView factory.</summary>
public sealed record TreeViewNodeData(string Content, TreeViewNodeData[]? Children = null)
{
    public bool IsExpanded { get; init; }
}

internal sealed class TreeNodeState
{
    public TreeViewNodeData? Node;
    public Action<TreeViewNodeData>? OnInvoked;
    public Action<TreeViewNodeData>? OnExpanding;
}

internal static class TreeNodeEvents
{
    private static readonly ConditionalWeakTable<TreeViewItem, TreeNodeState> s_states = new();

    public static void Attach(TreeViewItem item)
    {
        s_states.GetValue(item, static _ => new TreeNodeState());
        item.Selected += OnSelected;
        item.Expanded += OnExpanded;
    }

    public static TreeNodeState State(TreeViewItem item) => s_states.GetValue(item, static _ => new TreeNodeState());

    private static void OnSelected(object sender, RoutedEventArgs _)
    {
        if (sender is TreeViewItem item && s_states.TryGetValue(item, out var state))
            state.OnInvoked?.Invoke(state.Node!);
    }

    private static void OnExpanded(object sender, RoutedEventArgs _)
    {
        if (sender is TreeViewItem item && s_states.TryGetValue(item, out var state))
            state.OnExpanding?.Invoke(state.Node!);
    }
}

internal sealed record TreeNodeElement(
    TreeViewNodeData Node,
    Action<TreeViewNodeData>? OnInvoked,
    Action<TreeViewNodeData>? OnExpanding) : WpfElement
{
    public override IReadOnlyList<Element> Children =>
        Node.Children is null
            ? Array.Empty<Element>()
            : Node.Children.Select((child, index) => (Element)new TreeNodeElement(child, OnInvoked, OnExpanding)
            {
                Key = $"tree-{index}-{child.Content}",
            }).ToArray();

    internal override FrameworkElement Create()
    {
        var item = new TreeViewItem();
        TreeNodeEvents.Attach(item);
        return item;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var item = (TreeViewItem)control;
        item.Header = Node.Content;
        item.IsExpanded = Node.IsExpanded;
        var state = TreeNodeEvents.State(item);
        state.Node = Node;
        state.OnInvoked = OnInvoked;
        state.OnExpanding = OnExpanding;
    }
}

/// <summary>Node-mode WPF TreeView descriptor.</summary>
public sealed record TreeViewElement(TreeViewNodeData[] Nodes) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Action<TreeViewNodeData>? OnItemInvoked { get; init; }
    public Action<TreeViewNodeData>? OnExpanding { get; init; }
    public TreeViewSelectionMode SelectionMode { get; init; } = TreeViewSelectionMode.Single;
    public bool CanDragItems { get; init; }
    public bool AllowDrop { get; init; }
    public bool CanReorderItems { get; init; }

    public override IReadOnlyList<Element> Children => Nodes.Select((node, index) =>
        (Element)new TreeNodeElement(node, OnItemInvoked, OnExpanding) { Key = $"tree-root-{index}-{node.Content}" }).ToArray();

    internal override FrameworkElement Create() => new TreeView();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var tree = (TreeView)control;
        tree.AllowDrop = AllowDrop;
        tree.IsHitTestVisible = SelectionMode != TreeViewSelectionMode.None;
    }
}

/// <summary>Base for a typed, hierarchical TreeView.</summary>
public abstract record TemplatedTreeViewElementBase : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public abstract IReadOnlyList<object> GetRoots();
    public abstract IReadOnlyList<object>? GetChildren(object item);
    public abstract string GetKey(object item);
    public abstract Element BuildView(object item);
    public abstract bool GetIsExpanded(object item);
    public abstract void InvokeItemInvoked(object item);
    public abstract void InvokeExpanding(object item);
    public abstract TreeViewSelectionMode GetSelectionMode();
    public abstract bool GetCanDragItems();
    public abstract bool GetAllowDrop();
    public abstract bool GetCanReorderItems();
    public virtual void ApplyControlSetters(object control)
    {
        if (control is FrameworkElement element)
            Configure?.Invoke(element);
    }

    protected abstract IReadOnlyList<Element> BuildChildren();
    public override IReadOnlyList<Element> Children => BuildChildren();

    internal override FrameworkElement Create() => new TreeView();
    internal override void Patch(FrameworkElement control, Element? previous) { }
}

internal sealed record TemplatedTreeNodeElement(
    object Value,
    Func<object, string> GetKey,
    Func<object, IReadOnlyList<object>?> GetChildren,
    Func<object, Element> BuildView,
    Func<object, bool> IsExpanded,
    Action<object> OnInvoked,
    Action<object> OnExpanding) : WpfElement, IChildPresenter
{
    public override IReadOnlyList<Element> Children =>
        [
            BuildView(Value),
            .. (GetChildren(Value) is not { } children
                ? Array.Empty<Element>()
                : children.Select((child, index) => (Element)new TemplatedTreeNodeElement(
                    child, GetKey, GetChildren, BuildView, IsExpanded, OnInvoked, OnExpanding)
                {
                    Key = $"tree-{GetKey(child)}",
                }))
        ];

    internal override FrameworkElement Create()
    {
        var item = new TreeViewItem();
        TreeNodeEvents.Attach(item);
        return item;
    }

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var item = (TreeViewItem)control;
        item.IsExpanded = IsExpanded(Value);
        // TreeNodeState is specialized for node-mode data; typed callbacks are
        // bridged through a temporary data object so the same native event hook
        // is shared by both descriptor families.
        var state = TreeNodeEvents.State(item);
        var data = new TreeViewNodeData(Value.ToString() ?? string.Empty);
        state.Node = data;
        state.OnInvoked = _ => OnInvoked(Value);
        state.OnExpanding = _ => OnExpanding(Value);
    }

    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children)
    {
        if (control is not TreeViewItem item) return;
        item.Header = children.Count == 0 ? null : children[0];
        item.Items.Clear();
        for (var index = 1; index < children.Count; index++)
            item.Items.Add(children[index]);
    }
}

public sealed record TemplatedTreeViewElement<T>(
    IReadOnlyList<T> Items,
    Func<T, string> KeySelector,
    Func<T, IReadOnlyList<T>?> ChildrenSelector,
    Func<T, Element> ViewBuilder) : TemplatedTreeViewElementBase
{
    public Action<T>? OnItemInvoked { get; init; }
    public Action<T>? OnExpanding { get; init; }
    public Func<T, bool>? IsExpanded { get; init; }
    public TreeViewSelectionMode SelectionMode { get; init; } = TreeViewSelectionMode.Single;
    public bool CanDragItems { get; init; }
    public bool AllowDrop { get; init; }
    public bool CanReorderItems { get; init; }

    public override IReadOnlyList<object> GetRoots() => Items.Cast<object>().ToArray();
    public override IReadOnlyList<object>? GetChildren(object item) =>
        ChildrenSelector((T)item)?.Cast<object>().ToArray();
    public override string GetKey(object item) => KeySelector((T)item);
    public override Element BuildView(object item) => ViewBuilder((T)item);
    public override bool GetIsExpanded(object item) => IsExpanded?.Invoke((T)item) ?? false;
    public override void InvokeItemInvoked(object item) => OnItemInvoked?.Invoke((T)item);
    public override void InvokeExpanding(object item) => OnExpanding?.Invoke((T)item);
    public override TreeViewSelectionMode GetSelectionMode() => SelectionMode;
    public override bool GetCanDragItems() => CanDragItems;
    public override bool GetAllowDrop() => AllowDrop;
    public override bool GetCanReorderItems() => CanReorderItems;
    public override void ApplyControlSetters(object control) => base.ApplyControlSetters(control);

    protected override IReadOnlyList<Element> BuildChildren() =>
        Items.Select((item, index) => (Element)new TemplatedTreeNodeElement(
            item!,
            value => GetKey(value),
            value => GetChildren(value),
            value => BuildView(value),
            value => GetIsExpanded(value),
            value => InvokeItemInvoked(value),
            value => InvokeExpanding(value)).WithKey($"tree-root-{GetKey(item!)}")).ToArray();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var tree = (TreeView)control;
        tree.AllowDrop = AllowDrop;
        tree.IsHitTestVisible = SelectionMode != TreeViewSelectionMode.None;
    }
}
