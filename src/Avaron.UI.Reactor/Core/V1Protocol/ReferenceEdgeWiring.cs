using System.Runtime.CompilerServices;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

/// <summary>
/// Keeps imperative reference properties synchronized with the cells that back
/// them.  A cell can resolve after its referrer (forward references are common
/// in a declarative tree), so the edge subscribes to <see cref="ElementRef.Current"/>
/// rather than taking a one-time snapshot.
/// </summary>
internal static class ReferenceEdgeWiring
{
    private sealed class EdgeBag
    {
        public Dictionary<int, ScalarEdge> Scalars { get; } = [];
        public Dictionary<int, ListEdge> Lists { get; } = [];
    }

    private sealed class ScalarEdge
    {
        public ElementRef? Cell;
        public Action<FrameworkElement?>? Handler;
        public Action<FrameworkElement, FrameworkElement?>? Apply;
    }

    private sealed class ListEdge
    {
        public List<ElementRef> Cells { get; } = [];
        public Action<FrameworkElement?>? Handler;
        public Action<FrameworkElement>? Recompute;
        public Action<FrameworkElement>? Clear;
    }

    private static readonly ConditionalWeakTable<FrameworkElement, EdgeBag> s_edges = new();

    internal static List<Diagnostics.ReferenceEdgeSnapshot> Describe(FrameworkElement control)
    {
        var result = new List<Diagnostics.ReferenceEdgeSnapshot>();
        if (!s_edges.TryGetValue(control, out var bag)) return result;
        foreach (var (slot, edge) in bag.Scalars.OrderBy(static entry => entry.Key))
            if (edge.Cell is { } cell) result.Add(DescribeCell(slot, false, 0, cell));
        foreach (var (slot, edge) in bag.Lists.OrderBy(static entry => entry.Key))
            for (var i = 0; i < edge.Cells.Count; i++) result.Add(DescribeCell(slot, true, i, edge.Cells[i]));
        return result;
    }

    private static Diagnostics.ReferenceEdgeSnapshot DescribeCell(int slot, bool isList, int index, ElementRef cell)
    {
        var target = cell.Current;
        var name = slot == -1 ? "LabeledBy" : slot.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new(name, isList, index,
            target is null ? null : System.Windows.Automation.AutomationProperties.GetAutomationId(target),
            nameof(FrameworkElement), target is not null, target);
    }

    internal static void WireReferenceEdge(
        FrameworkElement control,
        int slot,
        ElementRef? cell,
        Action<FrameworkElement, FrameworkElement?> apply)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(apply);

        var bag = s_edges.GetOrCreateValue(control);
        if (!bag.Scalars.TryGetValue(slot, out var edge))
            bag.Scalars.Add(slot, edge = new ScalarEdge());

        edge.Apply = apply;
        if (!ReferenceEquals(edge.Cell, cell))
        {
            if (edge.Cell is not null && edge.Handler is not null)
                edge.Cell.CurrentChanged -= edge.Handler;

            edge.Cell = cell;
            edge.Handler = cell is null
                ? null
                : target => edge.Apply?.Invoke(control, target);

            if (cell is not null)
                cell.CurrentChanged += edge.Handler;
        }

        // Always apply the current value.  The setter can change when a record
        // is replaced even though its reference cell remains the same.
        apply(control, cell?.Current);
    }

    internal static void WireReferenceListEdge(
        FrameworkElement control,
        int slot,
        IReadOnlyList<ElementRef>? cells,
        Action<FrameworkElement> recompute,
        Action<FrameworkElement>? clearTarget = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(recompute);

        var bag = s_edges.GetOrCreateValue(control);
        if (!bag.Lists.TryGetValue(slot, out var edge))
            bag.Lists.Add(slot, edge = new ListEdge());

        edge.Recompute = recompute;
        edge.Clear = clearTarget;
        edge.Handler ??= _ => edge.Recompute?.Invoke(control);

        var next = new List<ElementRef>();
        if (cells is not null)
        {
            foreach (var cell in cells)
            {
                if (cell is null || next.Any(existing => ReferenceEquals(existing, cell)))
                    continue;
                next.Add(cell);
            }
        }

        for (var i = edge.Cells.Count - 1; i >= 0; --i)
        {
            var existing = edge.Cells[i];
            if (next.Any(cell => ReferenceEquals(existing, cell))) continue;
            if (edge.Handler is not null) existing.CurrentChanged -= edge.Handler;
            edge.Cells.RemoveAt(i);
        }

        foreach (var cell in next)
        {
            if (edge.Cells.Any(existing => ReferenceEquals(existing, cell))) continue;
            edge.Cells.Add(cell);
            if (edge.Handler is not null) cell.CurrentChanged += edge.Handler;
        }

        recompute(control);
    }

    /// <summary>Removes one edge when a modifier/property is removed during a patch.</summary>
    internal static void ClearReferenceEdge(FrameworkElement control, int slot)
    {
        if (!s_edges.TryGetValue(control, out var bag)) return;
        if (bag.Scalars.Remove(slot, out var scalar))
        {
            if (scalar.Cell is not null && scalar.Handler is not null)
                scalar.Cell.CurrentChanged -= scalar.Handler;
            scalar.Apply?.Invoke(control, null);
        }
        if (bag.Lists.Remove(slot, out var list))
        {
            foreach (var cell in list.Cells)
                if (list.Handler is not null) cell.CurrentChanged -= list.Handler;
            list.Clear?.Invoke(control);
        }

        if (bag.Scalars.Count == 0 && bag.Lists.Count == 0)
            s_edges.Remove(control);
    }

    /// <summary>
    /// Unsubscribes every reference edge and clears the properties it owned.
    /// This runs before a control is released so a held or pooled WPF control
    /// cannot retain either a target control or an ElementRef cell.
    /// </summary>
    internal static void TeardownReferenceEdges(FrameworkElement control)
    {
        if (!s_edges.TryGetValue(control, out var bag)) return;

        foreach (var scalar in bag.Scalars.Values)
        {
            if (scalar.Cell is not null && scalar.Handler is not null)
                scalar.Cell.CurrentChanged -= scalar.Handler;
            scalar.Apply?.Invoke(control, null);
        }

        foreach (var list in bag.Lists.Values)
        {
            foreach (var cell in list.Cells)
                if (list.Handler is not null) cell.CurrentChanged -= list.Handler;
            list.Clear?.Invoke(control);
        }

        bag.Scalars.Clear();
        bag.Lists.Clear();
        s_edges.Remove(control);
    }
}
