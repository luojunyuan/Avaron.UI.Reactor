using System.Windows;
using System.Windows.Media;

namespace Avaron.UI.Reactor.Core;

public sealed class PoolPolicy<TControl> where TControl : class
{
    public bool IsPoolable { get; init; } = true;
    public Action<TControl>? Reset { get; init; }
}

public sealed class ElementPool : IDisposable
{
    private const int CapacityPerType = 32;
    private readonly Dictionary<Type, Stack<FrameworkElement>> _items = [];
    private bool _enabled = true;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value)
                Clear();
        }
    }

    public FrameworkElement? TryRent(Type type)
    {
        if (!Enabled || !_items.TryGetValue(type, out var entries))
            return null;

        while (entries.TryPop(out var control))
        {
            if (IsDetached(control))
                return control;
        }

        return null;
    }

    public void Return(FrameworkElement element)
    {
        if (!Enabled || !IsDetached(element))
            return;

        if (!_items.TryGetValue(element.GetType(), out var entries))
            _items.Add(element.GetType(), entries = new());
        if (entries.Count < CapacityPerType && !entries.Contains(element))
            entries.Push(element);
    }

    public void Clear() => _items.Clear();

    public void Dispose()
    {
        Enabled = false;
    }

    internal static bool IsDetached(FrameworkElement element) =>
        element.Parent is null && VisualTreeHelper.GetParent(element) is null;
}
