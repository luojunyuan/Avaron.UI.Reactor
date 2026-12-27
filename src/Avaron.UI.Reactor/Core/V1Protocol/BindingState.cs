using System.Runtime.CompilerServices;
using System.Windows;

namespace Avaron.UI.Reactor.Core
{
    public static class ReactorBinding
    {
        public static void WriteSuppressed(UIElement target, Action mutate) =>
            WriteSuppressed(target, _ => mutate());

        public static void WriteSuppressed<T>(T target, Action<T> mutate) where T : UIElement
        {
            ArgumentNullException.ThrowIfNull(mutate);
            var state = V1Protocol.ProtocolState.Get(target);
            state.SuppressDepth++;
            try { mutate(target); }
            finally { state.SuppressDepth--; }
        }

        public static bool ShouldSuppressEcho(UIElement target) =>
            V1Protocol.ProtocolState.TryGet(target, out var state) && state!.SuppressDepth > 0;
    }
}

namespace Avaron.UI.Reactor.Core.V1Protocol
{
    internal sealed class ProtocolState
    {
        private static readonly ConditionalWeakTable<UIElement, ProtocolState> States = new();
        internal Element? Current;
        internal int SuppressDepth;
        internal Func<object?, bool>? ExpectedEcho;
        internal Dictionary<object, Action> Unsubscribe { get; } = [];
        private readonly Dictionary<Type, object> _payloads = [];

        internal static ProtocolState Get(UIElement target) => States.GetOrCreateValue(target);
        internal static bool TryGet(UIElement target, out ProtocolState? state) => States.TryGetValue(target, out state);
        internal static void SetCurrent(UIElement target, Element element) => Get(target).Current = element;

        public static T GetPayload<T>(UIElement target) where T : class, new()
        {
            var state = Get(target);
            if (!state._payloads.TryGetValue(typeof(T), out var value))
                state._payloads.Add(typeof(T), value = new T());
            return (T)value;
        }

        internal static void Detach(UIElement target)
        {
            if (!TryGet(target, out var state))
                return;

            state!.Current = null;
            state.ExpectedEcho = null;
            foreach (var unsubscribe in state.Unsubscribe.Values)
                unsubscribe();
            state.Unsubscribe.Clear();
        }
    }

    internal static class ChangeEchoSuppressor
    {
        internal static void ClearExpectedEcho(UIElement control) => ProtocolState.Get(control).ExpectedEcho = null;
        internal static void ArmExpectedEcho(UIElement control, Func<object?, bool> expected) => ProtocolState.Get(control).ExpectedEcho = expected;
    }
}
