using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor.Core;

namespace Avaron.UI.Reactor;

/// <summary>
/// WPF equivalent of the ItemsRepeater element factory contract.
///
/// WPF does not expose WinUI's <c>IElementFactory</c> callback interface, so
/// the port keeps the contract platform neutral and passes WPF controls in the
/// argument records.  A factory owns the standalone Reactor roots it realizes
/// and keeps recycled rows mounted until they are used again.  This is the
/// same lifetime that a WPF virtualizing items host needs: recycling must not
/// run an effect cleanup while a row is merely outside the viewport.
/// </summary>
public interface IElementFactory
{
    UIElement GetElement(ElementFactoryGetArgs args);
    void RecycleElement(ElementFactoryRecycleArgs args);
}

/// <summary>Data supplied by a WPF items host when it realizes a row.</summary>
public sealed class ElementFactoryGetArgs
{
    /// <summary>
    /// Usually an <see cref="int"/> index.  A host may pass an item object;
    /// factories that can map it to an index may use that form as well.
    /// </summary>
    public object? Data { get; init; }

    /// <summary>The realizing WPF host, when one is available.</summary>
    public UIElement? Parent { get; init; }
}

/// <summary>Data supplied by a WPF items host when it recycles a row.</summary>
public sealed class ElementFactoryRecycleArgs
{
    public UIElement? Element { get; init; }
    public UIElement? Parent { get; init; }
}

/// <summary>
/// Realizes typed Reactor rows and reuses their native WPF controls.
/// </summary>
/// <typeparam name="T">The item type in the source list.</typeparam>
public sealed class ElementFactory<T> : IElementFactory, IDisposable
{
    private IReadOnlyList<T> _items;
    private Func<T, int, Element> _viewBuilder;
    private readonly Reconciler _reconciler;
    private readonly Action _requestRerender;
    private readonly ElementPool? _pool;
    private readonly Dictionary<UIElement, RealizedRow> _realized =
        new(ReferenceEqualityComparer.Instance);
    private readonly Stack<RecycledRow> _recycled = new();
    private bool _stopped;

    private sealed record RealizedRow(Element Description, int Index, string Key);
    private sealed record RecycledRow(UIElement Control, RealizedRow Row);

    public ElementFactory(
        IReadOnlyList<T> items,
        Func<T, int, Element> viewBuilder,
        Reconciler reconciler,
        Action requestRerender,
        ElementPool? pool = null)
    {
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _viewBuilder = viewBuilder ?? throw new ArgumentNullException(nameof(viewBuilder));
        _reconciler = reconciler ?? throw new ArgumentNullException(nameof(reconciler));
        _requestRerender = requestRerender ?? throw new ArgumentNullException(nameof(requestRerender));
        _pool = pool;
    }

    /// <summary>Replaces the source and view callback without dropping realized rows.</summary>
    public void UpdateInPlace(IReadOnlyList<T> items, Func<T, int, Element> viewBuilder)
    {
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _viewBuilder = viewBuilder ?? throw new ArgumentNullException(nameof(viewBuilder));
    }

    /// <summary>
    /// Stops future realization and releases rows that are already in the
    /// recycle queue. Rows currently displayed by a host remain its owner's
    /// responsibility and are released by the host's unmount path.
    /// </summary>
    public void StopRealizing()
    {
        if (_stopped) return;
        _stopped = true;
        while (_recycled.TryPop(out var row))
            _reconciler.UnmountChild(row.Control);
    }

    public UIElement GetElement(ElementFactoryGetArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (_stopped)
            return new TextBlock();

        var index = ResolveIndex(args.Data);
        if ((uint)index >= (uint)_items.Count)
            return new TextBlock();

        var item = _items[index];
        var description = _viewBuilder(item, index) ??
            throw new InvalidOperationException($"The collection view builder returned null at index {index}.");
        var key = description.Key ?? index.ToString(CultureInfo.InvariantCulture);

        // Prefer a recycled row.  The old description is retained so the
        // reconciler can update the existing native tree instead of remounting
        // it and losing component state.
        while (_recycled.TryPop(out var recycled))
        {
            var replacement = _reconciler.UpdateChild(
                recycled.Row.Description, description, recycled.Control, _requestRerender);
            var control = replacement ?? recycled.Control;
            _realized[control] = new RealizedRow(description, index, key);
            if (!ReferenceEquals(control, recycled.Control))
                _reconciler.UnmountChild(recycled.Control);
            return control;
        }

        var mounted = _reconciler.Mount(description, _requestRerender);
        if (mounted is null)
            throw new InvalidOperationException("The reconciler did not return a native row control.");
        _realized[mounted] = new RealizedRow(description, index, key);
        return mounted;
    }

    public void RecycleElement(ElementFactoryRecycleArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (_stopped || args.Element is not { } control)
            return;
        if (!_realized.Remove(control, out var row))
            return;

        // WPF's ItemsControl detaches an item before handing it back to a
        // recycling host.  Keep the standalone root alive while it is parked;
        // effects and references are cleaned only when the row is evicted.
        _recycled.Push(new RecycledRow(control, row));
    }

    /// <summary>
    /// Reconciles every row currently realized by this factory.  The WPF
    /// repeater is optional because callers may drive a factory directly in a
    /// headless check; when supplied, a replacement control is swapped into
    /// the host's item collection at the same position.
    /// </summary>
    public void RefreshRealizedItems(ItemsRepeater? repeater = null)
    {
        foreach (var pair in _realized.ToArray())
        {
            var oldControl = pair.Key;
            var row = pair.Value;
            if ((uint)row.Index >= (uint)_items.Count)
            {
                _realized.Remove(oldControl);
                _reconciler.UnmountChild(oldControl);
                continue;
            }

            var description = _viewBuilder(_items[row.Index], row.Index) ??
                throw new InvalidOperationException($"The collection view builder returned null at index {row.Index}.");
            var replacement = _reconciler.UpdateChild(row.Description, description, oldControl, _requestRerender);
            if (replacement is null || ReferenceEquals(replacement, oldControl))
            {
                _realized[oldControl] = row with { Description = description };
                continue;
            }

            _realized.Remove(oldControl);
            _realized[replacement] = row with { Description = description };
            if (repeater is not null)
            {
                var itemIndex = repeater.Items.IndexOf(oldControl);
                if (itemIndex >= 0)
                    repeater.Items[itemIndex] = replacement;
            }
            _reconciler.UnmountChild(oldControl);
        }
    }

    public void Dispose()
    {
        StopRealizing();
        foreach (var control in _realized.Keys.ToArray())
            _reconciler.UnmountChild(control);
        _realized.Clear();
    }

    private static int ResolveIndex(object? data) => data switch
    {
        int index => index,
        uint index when index <= int.MaxValue => (int)index,
        long index when index is >= 0 and <= int.MaxValue => (int)index,
        _ => 0,
    };
}
