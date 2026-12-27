using System.ComponentModel;
using System.Reflection;

namespace Avaron.UI.Reactor;

/// <summary>
/// Keeps the subscriptions for <see cref="RenderContext.UseObservableTree{T}"/>
/// in sync with the object graph reachable from an INPC root.
/// </summary>
/// <remarks>
/// A view model commonly replaces a nested property while it is being edited.
/// Listening only to the original object would miss all subsequent changes, so
/// the tracker walks the graph again whenever a notification arrives. Cycles
/// are ignored and the walk is bounded to keep a malformed graph from blocking
/// the UI thread indefinitely.
/// </remarks>
internal sealed class ObservableTreeTracker : IDisposable
{
    private const int MaxNodesPerWalk = 1024;

    private readonly Action _changed;
    private readonly Dictionary<INotifyPropertyChanged, PropertyChangedEventHandler> _subscriptions =
        new(ReferenceEqualityComparer.Instance);
    private INotifyPropertyChanged? _root;
    private bool _disposed;

    private static readonly Dictionary<Type, PropertyInfo[]> PropertyCache = [];
    private static readonly object PropertyCacheGate = new();

    public ObservableTreeTracker(Action changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        _changed = changed;
    }

    public void SyncSubscriptions(INotifyPropertyChanged root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (_disposed)
        {
            return;
        }

        _root = root;
        var desired = new HashSet<INotifyPropertyChanged>(ReferenceEqualityComparer.Instance);
        Walk(root, desired, new HashSet<INotifyPropertyChanged>(ReferenceEqualityComparer.Instance));

        foreach (var pair in _subscriptions.ToArray())
        {
            if (desired.Contains(pair.Key))
            {
                continue;
            }

            pair.Key.PropertyChanged -= pair.Value;
            _subscriptions.Remove(pair.Key);
        }

        foreach (var node in desired)
        {
            if (_subscriptions.ContainsKey(node))
            {
                continue;
            }

            PropertyChangedEventHandler handler = OnPropertyChanged;
            node.PropertyChanged += handler;
            _subscriptions[node] = handler;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var pair in _subscriptions)
        {
            pair.Key.PropertyChanged -= pair.Value;
        }

        _subscriptions.Clear();
        _root = null;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        // The setter itself is dispatched by RenderContext, so this callback
        // is safe for background INPC notifications as well. Re-synchronizing
        // here also catches a property that was replaced by the notification.
        _changed();
        if (_root is not null)
        {
            SyncSubscriptions(_root);
        }
    }

    private static void Walk(
        INotifyPropertyChanged? node,
        HashSet<INotifyPropertyChanged> desired,
        HashSet<INotifyPropertyChanged> visiting)
    {
        if (node is null || desired.Count >= MaxNodesPerWalk || !visiting.Add(node))
        {
            return;
        }

        desired.Add(node);
        foreach (var property in GetCandidateProperties(node.GetType()))
        {
            if (desired.Count >= MaxNodesPerWalk)
            {
                break;
            }

            object? value;
            try
            {
                value = property.GetValue(node);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
            {
                continue;
            }

            if (value is INotifyPropertyChanged child)
            {
                Walk(child, desired, visiting);
            }
        }

        visiting.Remove(node);
    }

    private static PropertyInfo[] GetCandidateProperties(Type type)
    {
        lock (PropertyCacheGate)
        {
            if (PropertyCache.TryGetValue(type, out var cached))
            {
                return cached;
            }

            cached = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.CanRead && !property.PropertyType.IsValueType)
                .ToArray();
            PropertyCache[type] = cached;
            return cached;
        }
    }
}
