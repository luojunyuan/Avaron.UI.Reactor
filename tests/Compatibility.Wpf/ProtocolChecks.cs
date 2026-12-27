using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Core.V1Protocol;
using Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

namespace Compatibility;

internal static class ProtocolChecks
{
    private sealed record Input(string Text, Optional<double> Width, int Initial, Action<string>? Changed) : Element;
    private sealed record Container(bool Reverse, bool IncludeChildren) : Element;
    private sealed record SlotElement(Element? Child, string Fallback) : Element;
    private sealed record HandlerElement(string Label, Action<string> OnSignal) : Element;

    private sealed class SignalControl : FrameworkElement
    {
        public event EventHandler<string>? Signal;
        public void Emit(string signal) => Signal?.Invoke(this, signal);
    }

    private sealed class SignalHandler : IElementHandler<HandlerElement, SignalControl>
    {
        public SignalControl Mount(MountContext ctx, HandlerElement element)
        {
            var control = new SignalControl();
            var binding = ctx.BindFor(control, element);
            binding.OnCustomEvent<string>(
                (target, handler) => ((SignalControl)target).Signal += handler,
                (target, handler) => ((SignalControl)target).Signal -= handler,
                (live, message) => live.OnSignal(live.Label + message));
            return control;
        }

        public void Update(UpdateContext ctx, HandlerElement oldEl, HandlerElement newEl, SignalControl control) { }
    }

    public static async Task RunAsync(ReactorHost host)
    {
        await VerifyDescriptor(host);
        await VerifyPanel(host);
        await VerifyElementSlot(host);
        await VerifyHandler(host);
    }

    private static async Task VerifyDescriptor(ReactorHost host)
    {
        int mounts = 0, unmounts = 0, resets = 0;
        var descriptor = new ControlDescriptor<Input, TextBox>
        {
            PoolPolicy = new PoolPolicy<TextBox> { Reset = _ => resets++ }
        }
        .Controlled<string, EventArgs>(
            e => e.Text, (control, value) => control.Text = value,
            (control, handler) => SignalTextChanged((TextBox)control, handler, true),
            (control, handler) => SignalTextChanged((TextBox)control, handler, false),
            e => e.Changed, control => control.Text)
        .OneWay(e => e.Width, (control, value) => control.Width = value, FrameworkElement.WidthProperty)
        .Initial(e => e.Initial, (control, value) => control.Tag = value)
        .WithAfterChildrenMount((in MountContext _, Input _, TextBox _) => mounts++)
        .WithUnmount((in UnmountContext _, TextBox _) => unmounts++);
        ControlRegistry.Register<Input, TextBox>(() => new DescriptorHandler<Input, TextBox>(descriptor));
        try
        {
            Action<int> update = null!;
            var observations = new List<string>();
            host.Mount(context =>
            {
                var (version, set) = context.UseState(0);
                update = set;
                if (version == 2)
                    return TextBlock("unmounted");
                return version == 1
                    ? new Input("updated", Optional<double>.Unset, 2, value => observations.Add("new:" + value))
                    : new Input("initial", 120, 1, value => observations.Add("old:" + value));
            });
            await host.WaitForIdleAsync();
            var control = (TextBox)host.Content;
            Check(control.Text == "initial" && control.Width == 120 && (int)control.Tag == 1 && mounts == 1,
                "The descriptor did not write its mount properties.");
            control.Text = "typed";
            Check(observations.SequenceEqual(["old:typed"]), "The initial native edit was not delivered.");
            update(1);
            await host.WaitForIdleAsync();
            Check(ReferenceEquals(host.Content, control) && control.Text == "updated" &&
                control.ReadLocalValue(FrameworkElement.WidthProperty) == DependencyProperty.UnsetValue && (int)control.Tag == 1,
                "The descriptor replaced the control or patched its properties incorrectly.");
            control.Text = "typed again";
            Check(observations.SequenceEqual(["old:typed", "new:typed again"]),
                "The controlled event echoed a render or delivered to a stale record.");
            update(2);
            await host.WaitForIdleAsync();
            control.Text = "detached";
            Check(unmounts == 1 && observations.Count == 2, "An unmounted descriptor retained its native event.");
            update(3);
            await host.WaitForIdleAsync();
            Check(ReferenceEquals(host.Content, control) && resets == 1 && mounts == 2 && control.Text == "initial",
                "The configured pool did not reset and reuse the detached control.");
        }
        finally
        {
            ControlRegistry.Unregister<Input>();
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EventHandler<EventArgs>, TextChangedEventHandler> TextHandlers = new();

    private static void SignalTextChanged(TextBox control, EventHandler<EventArgs> handler, bool subscribe)
    {
        if (subscribe)
        {
            TextChangedEventHandler native = (sender, args) => handler(sender, args);
            TextHandlers.Add(handler, native);
            control.TextChanged += native;
        }
        else if (TextHandlers.TryGetValue(handler, out var native))
        {
            control.TextChanged -= native;
            TextHandlers.Remove(handler);
        }
    }

    private static async Task VerifyPanel(ReactorHost host)
    {
        var first = TypedElementRef.Create<TextBlock>();
        var second = TypedElementRef.Create<TextBlock>();
        var mountedChildren = 0;
        Element First() => TextBlock("first").WithKey("first").Ref(first);
        Element Second() => TextBlock("second").WithKey("second").Ref(second);
        var descriptor = new ControlDescriptor<Container, StackPanel>
        {
            Children = new Panel<Container, StackPanel>(
                element => element.IncludeChildren
                    ? element.Reverse ? [Second(), First()] : [First(), Second()]
                    : [],
                panel => panel.Children)
        }.WithAfterChildrenMount((in MountContext _, Container _, StackPanel panel) => mountedChildren = panel.Children.Count);

        ControlRegistry.Register<Container, StackPanel>(() => new DescriptorHandler<Container, StackPanel>(descriptor));
        try
        {
            Action<int> update = null!;
            host.Mount(context =>
            {
                var (version, set) = context.UseState(0);
                update = set;
                return new Container(version == 1, version < 2);
            });
            await host.WaitForIdleAsync();
            var panel = (StackPanel)host.Content;
            var firstChild = first.Current;
            var secondChild = second.Current;
            Check(mountedChildren == 2 && ReferenceEquals(panel.Children[0], firstChild) &&
                ReferenceEquals(panel.Children[1], secondChild), "The panel did not attach children before its callback.");
            update(1);
            await host.WaitForIdleAsync();
            Check(ReferenceEquals(panel.Children[0], secondChild) && ReferenceEquals(panel.Children[1], firstChild),
                "The panel did not retain and reorder the keyed controls.");
            update(2);
            await host.WaitForIdleAsync();
            Check(panel.Children.Count == 0 && first.Current is null && second.Current is null,
                "The panel did not release removed child controls.");
        }
        finally
        {
            ControlRegistry.Unregister<Container>();
        }
    }

    private static async Task VerifyElementSlot(ReactorHost host)
    {
        var descriptor = new ControlDescriptor<SlotElement, ContentControl>().ElementSlot(new()
        {
            GetChild = element => element.Child,
            GetText = element => element.Fallback,
            GetProperty = () => ContentControl.ContentProperty
        });
        ControlRegistry.Register<SlotElement, ContentControl>(() => new DescriptorHandler<SlotElement, ContentControl>(descriptor));
        try
        {
            Action<int> update = null!;
            var childRef = TypedElementRef.Create<Button>();
            host.Mount(context =>
            {
                var (version, set) = context.UseState(0);
                update = set;
                return version == 2 ? TextBlock("removed") :
                    new SlotElement(version == 0 ? Button("child").Ref(childRef) : null, "fallback");
            });
            await host.WaitForIdleAsync();
            var parent = (ContentControl)host.Content;
            Check(parent.Content is Button button && ReferenceEquals(button, childRef.Current),
                "The element slot did not mount its child through the owning host.");
            update(1);
            await host.WaitForIdleAsync();
            Check(Equals(parent.Content, "fallback") && childRef.Current is null,
                "The slot did not release replaced content or present its fallback.");
            update(2);
            await host.WaitForIdleAsync();
            Check(parent.Content is null, "The slot retained content after its owner unmounted.");
        }
        finally
        {
            ControlRegistry.Unregister<SlotElement>();
        }
    }

    private static async Task VerifyHandler(ReactorHost host)
    {
        ControlRegistry.Register<HandlerElement, SignalControl>(() => new SignalHandler());
        try
        {
            Action<int> update = null!;
            var observations = new List<string>();
            host.Mount(context =>
            {
                var (version, set) = context.UseState(0);
                update = set;
                return version == 2 ? TextBlock("removed") : new HandlerElement(version.ToString(), observations.Add);
            });
            await host.WaitForIdleAsync();
            var signal = (SignalControl)host.Content;
            signal.Emit("!");
            update(1);
            await host.WaitForIdleAsync();
            signal.Emit("?");
            ReactorBinding.WriteSuppressed(signal, () => signal.Emit("suppressed"));
            update(2);
            await host.WaitForIdleAsync();
            signal.Emit("detached");
            Check(observations.SequenceEqual(["0!", "1?"]), "The hand-coded handler lost its current element or event lifetime.");
        }
        finally
        {
            ControlRegistry.Unregister<HandlerElement>();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
