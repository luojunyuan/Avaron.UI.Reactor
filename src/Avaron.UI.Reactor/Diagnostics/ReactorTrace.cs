using System.Diagnostics.Tracing;
using System.Runtime.CompilerServices;
using System.Windows;

namespace Avaron.UI.Reactor.Diagnostics;

public readonly record struct ReactorEvent(int EventId, string EventName, EventLevel Level,
    EventKeywords Keywords, DateTime TimestampUtc, int ThreadId,
    IReadOnlyList<object?> Payload, IReadOnlyList<string> PayloadNames);

public static class ReactorTrace
{
    private static readonly object Gate = new();
    private static readonly List<Subscription> Subscribers = [];
    private static readonly ConditionalWeakTable<RenderContext, ComponentId> ContextIds = new();
    private static readonly ConditionalWeakTable<UIElement, ComponentId> ControlIds = new();
    private static readonly Dictionary<long, WeakReference<UIElement>> Controls = [];
    private static long _nextId;
    private sealed record ComponentId(long Value);

    public static IDisposable Subscribe(Action<ReactorEvent> onEvent, EventLevel level = EventLevel.Verbose,
        EventKeywords keywords = (EventKeywords)(-1))
    {
        ArgumentNullException.ThrowIfNull(onEvent);
        var subscription = new Subscription(onEvent, level, keywords);
        lock (Gate) Subscribers.Add(subscription);
        return subscription;
    }

    public static UIElement? GetComponentControl(long componentId)
    {
        lock (Gate)
        {
            if (Controls.TryGetValue(componentId, out var reference) && reference.TryGetTarget(out var control))
                return control;
            Controls.Remove(componentId);
            return null;
        }
    }

    public static bool TryGetComponentId(UIElement control, out long componentId)
    {
        ArgumentNullException.ThrowIfNull(control);
        lock (Gate)
        {
            if (ControlIds.TryGetValue(control, out var value))
            {
                componentId = value.Value;
                return true;
            }
        }
        componentId = 0;
        return false;
    }

    internal static void Register(UIElement control, RenderContext context)
    {
        lock (Gate)
        {
            var id = ContextIds.GetValue(context, static _ => new(++_nextId));
            if (ControlIds.TryGetValue(control, out var existing) && existing == id) return;
            Unregister(control);
            ControlIds.Add(control, id);
            Controls[id.Value] = new(control);
            if (Controls.Count % 64 == 0)
            {
                var dead = Controls.Where(static entry => !entry.Value.TryGetTarget(out _)).Select(static entry => entry.Key).ToArray();
                foreach (var key in dead) Controls.Remove(key);
            }
        }
    }

    internal static void Unregister(UIElement control)
    {
        lock (Gate)
        {
            if (!ControlIds.TryGetValue(control, out var id)) return;
            ControlIds.Remove(control);
            if (Controls.TryGetValue(id.Value, out var reference) &&
                reference.TryGetTarget(out var current) && ReferenceEquals(current, control))
                Controls.Remove(id.Value);
        }
    }

    internal static void Publish(int id, string name, EventLevel level, EventKeywords keywords,
        object?[] payload, string[] payloadNames)
    {
        Subscription[] subscribers;
        lock (Gate)
        {
            if (Subscribers.Count == 0) return;
            subscribers = Subscribers.ToArray();
        }
        var entry = new ReactorEvent(id, name, level, keywords, DateTime.UtcNow,
            Environment.CurrentManagedThreadId, Array.AsReadOnly(payload), Array.AsReadOnly(payloadNames));
        foreach (var subscriber in subscribers)
            subscriber.Deliver(entry);
    }

    private sealed class Subscription(Action<ReactorEvent> callback, EventLevel level, EventKeywords keywords) : IDisposable
    {
        private int _disposed;

        internal void Deliver(ReactorEvent entry)
        {
            if (Volatile.Read(ref _disposed) != 0 || (level != EventLevel.LogAlways && entry.Level > level) ||
                (keywords != (EventKeywords)(-1) && entry.Keywords != 0 && (entry.Keywords & keywords) == 0))
                return;
            try { callback(entry); }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            lock (Gate) Subscribers.Remove(this);
        }
    }
}
