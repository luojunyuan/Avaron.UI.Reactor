using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Hooks;

namespace Compatibility;

internal static class FocusValidationChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        CheckFocusRevalidation();
        CheckErrorStylingAttached();

        FocusRerenderCase.Reset();
        host.Mount(new FocusRerenderCase());
        await Settle();
        var manager = FocusRerenderCase.Manager ?? throw new Exception("Focus manager was not created.");
        if (!manager.Fields.SequenceEqual(new[] { "first" }, StringComparer.Ordinal))
            throw new Exception("Initial focus registration was not rendered.");

        FocusRerenderCase.SwitchField!();
        await Settle();
        if (!manager.Fields.Contains("second", StringComparer.Ordinal))
            throw new Exception("Focus registration did not survive a same-control rerender.");

        FocusRerenderCase.RemoveValidation!();
        await Settle();
        var context = FocusRerenderCase.Context ?? throw new Exception("Validation context was not created.");
        if (context.HasError("name"))
            throw new Exception("Validation verdict survived removal from a rerendered element.");

        var pending = new PendingCase();
        host.Mount(pending);
        await Settle();
        if (host.Content is not Panel pendingRoot ||
            Find<TextBlock>(pendingRoot).All(static item => item.Text != "loading"))
            throw new Exception("PendingFactory did not show its fallback while loading.");
        pending.Complete();
        // Dispatcher yields alone can finish before the resource continuation
        // gets a thread. Wait for the actual data commit, then inspect the tree.
        await pending.DataCommitted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Settle();
        if (!Find<TextBlock>((DependencyObject)host.Content!).Any(static item => item.Text == "ready"))
            throw new Exception("PendingFactory did not reveal its child after loading.");
    }

    private static void CheckFocusRevalidation()
    {
        using var cache = new QueryCache();
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        cache.UtcNow = () => now;
        cache.Set("stale", 1, TimeSpan.Zero, TimeSpan.FromMinutes(5));
        var service = new FocusRevalidationService(cache)
        {
            UtcNow = () => now,
            ThrottleWindow = TimeSpan.FromMinutes(1),
        };
        service.Enroll("stale");
        if (!service.OnWindowActivated(WindowActivationState.CodeActivated).SequenceEqual(new[] { "stale" }) ||
            cache.TryGet<int>("stale", out _))
            throw new Exception("Focus revalidation did not invalidate its stale enrollment.");
        if (service.OnWindowActivated(WindowActivationState.Deactivated).Count != 0)
            throw new Exception("Window deactivation unexpectedly swept the cache.");
        service.Unenroll("stale");
        if (service.EnrolledCount != 0)
            throw new Exception("Focus revalidation did not remove an enrollment.");
    }

    private static void CheckErrorStylingAttached()
    {
        var context = new ValidationContext();
        ValidationReconciler.ValidateField(context, "name", "", Validate.Required());
        context.MarkTouched("name");
        var styled = Factories.TextBox("")
            .OnError(static element => element.BorderThickness(4))
            .WithErrorStyling(context, "name", ShowWhen.WhenTouched);
        if (styled.Modifiers.BorderThickness != new Thickness(4))
            throw new Exception("ErrorStylingAttached did not apply its error transform.");
    }

    private static async Task Settle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    private static IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T match)
        {
            yield return match;
            yield break;
        }
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            foreach (var child in Find<T>(VisualTreeHelper.GetChild(node, index)))
                yield return child;
    }

    private sealed class FocusRerenderCase : Component
    {
        internal static global::Avaron.UI.Reactor.FocusManager? Manager;
        internal static ValidationContext? Context;
        internal static Action? SwitchField;
        internal static Action? RemoveValidation;

        internal static void Reset()
        {
            Manager = null;
            Context = null;
            SwitchField = null;
            RemoveValidation = null;
        }

        public override Element Render()
        {
            var manager = UseFocus();
            var context = UseValidationContext();
            var (field, setField) = UseState("first");
            var (validate, setValidate) = UseState(true);
            Manager = manager;
            Context = context;
            SwitchField = () => setField("second");
            RemoveValidation = () => setValidate(false);
            var input = Factories.TextBox("").Focus(manager, field);
            if (validate)
                input = input.Validate("name", "", Validate.Required());
            return Factories.VStack(input);
        }
    }

    private sealed class PendingCase : Component
    {
        internal void Complete() => Completion.TrySetResult("ready");
        internal readonly TaskCompletionSource DataCommitted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<string> Completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override Element Render()
        {
            var resource = UseResource(_ => Completion.Task, new ResourceOptions(CacheKey: "compat/pending"));
            UseEffect(() =>
            {
                if (resource is AsyncValue<string>.Data) DataCommitted.TrySetResult();
            }, [resource]);
            var child = resource is AsyncValue<string>.Data data
                ? Factories.TextBlock(data.Value)
                : Factories.TextBlock("child");
            return PendingFactory.Pending(Factories.TextBlock("loading"), child);
        }
    }
}
