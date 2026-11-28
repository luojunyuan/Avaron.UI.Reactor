namespace Avaron.UI.Reactor;

/// <summary>Base type for a stateful component that returns an immutable element tree.</summary>
public abstract class Component
{
    private RenderContext? _context;

    /// <summary>Describes this component's UI. Call hooks in the same order on every render.</summary>
    public abstract Element Render();

    /// <summary>Creates persistent state that requests a render when its setter changes the value.</summary>
    protected (T Value, Action<T> Set) UseState<T>(T initialValue, bool threadSafe = false)
    {
        _ = threadSafe; // State writes are always dispatched to the host's WPF dispatcher.
        return (_context ?? throw new InvalidOperationException("UseState can only be called while the component is mounted."))
            .UseState(initialValue);
    }

    internal void Attach(RenderContext context)
    {
        if (_context is not null)
        {
            throw new InvalidOperationException("A component instance can only be mounted in one ReactorHost at a time.");
        }

        _context = context;
    }

    internal void Detach() => _context = null;
}

internal sealed class RenderContext(Action<Action> dispatch, Action requestRender) : IDisposable
{
    private readonly List<IStateSlot> _slots = [];
    private int _nextSlot;
    private bool _isRendering;
    private bool _isDisposed;

    public void BeginRender()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _nextSlot = 0;
        _isRendering = true;
    }

    public void EndRender()
    {
        _isRendering = false;
        if (_nextSlot != _slots.Count)
        {
            throw new InvalidOperationException(
                $"Component hook order changed: this render used {_nextSlot} state hook(s), but previous renders used {_slots.Count}.");
        }
    }

    public (T Value, Action<T> Set) UseState<T>(T initialValue)
    {
        if (!_isRendering)
        {
            throw new InvalidOperationException("UseState must be called from Component.Render().");
        }

        var slotIndex = _nextSlot++;
        StateSlot<T> slot;
        if (slotIndex == _slots.Count)
        {
            slot = new StateSlot<T>(initialValue);
            _slots.Add(slot);
        }
        else if (_slots[slotIndex] is StateSlot<T> existing)
        {
            slot = existing;
        }
        else
        {
            throw new InvalidOperationException(
                $"The state type at hook position {slotIndex} changed between renders.");
        }

        return (slot.Value, value => dispatch(() =>
        {
            if (_isDisposed || EqualityComparer<T>.Default.Equals(slot.Value, value))
            {
                return;
            }

            slot.Value = value;
            requestRender();
        }));
    }

    public void Dispose() => _isDisposed = true;

    private interface IStateSlot;

    private sealed class StateSlot<T>(T value) : IStateSlot
    {
        public T Value { get; set; } = value;
    }
}
