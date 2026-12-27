using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows;
using Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

namespace Compatibility;

internal static class ReferenceChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task RunAsync(ReactorHost host)
    {
        await VerifyForwardReplacementAndUnmount(host);
        await VerifyDescriptorReferences(host);
    }

    private static async Task VerifyForwardReplacementAndUnmount(ReactorHost host)
    {
        var anchorRef = TypedElementRef.Create<Button>();
        var targetRef = TypedElementRef.Create<Button>();
        Action<int> setGeneration = null!;
        host.Mount(ctx =>
        {
            var (generation, set) = ctx.UseState(0);
            setGeneration = set;
            return HStack(
                Button("anchor").Ref(anchorRef).XYFocusRight(targetRef)
                    .LabeledBy(targetRef).DescribedBy(targetRef).FlowsTo(targetRef),
                Button($"target-{generation}").WithKey($"target-{generation}").Ref(targetRef));
        });
        await host.WaitForIdleAsync();
        var anchor = anchorRef.Current ?? throw new InvalidOperationException("Reference target did not mount.");
        var firstTarget = targetRef.Current ?? throw new InvalidOperationException("Forward reference did not resolve.");
        Check(ReferenceEquals(AutomationProperties.GetLabeledBy(anchor), firstTarget),
            "Forward accessibility reference did not resolve.");
        Check(ReferenceEquals(XYFocus.GetRight(anchor), firstTarget),
            "A reference edge did not resolve when the target mounted after its referrer.");

        setGeneration(1);
        await host.WaitForIdleAsync();
        anchor = anchorRef.Current ?? throw new InvalidOperationException("Referrer was not retained during update.");
        var replacement = targetRef.Current ?? throw new InvalidOperationException("Replacement target did not mount.");
        Check(ReferenceEquals(AutomationProperties.GetLabeledBy(anchor), replacement) &&
              anchor.GetValue(WpfModifierProperties.DescribedByProperty) is FrameworkElement[] descriptions &&
              descriptions.Length == 1 && ReferenceEquals(descriptions[0], replacement),
            "Replacing a label left stale accessibility targets.");
        Check(!ReferenceEquals(firstTarget, replacement) && ReferenceEquals(XYFocus.GetRight(anchor), replacement),
            "A replaced target did not update its reference edge.");

        host.Mount(_ => TextBlock("unmounted"));
        await host.WaitForIdleAsync();
        Check(XYFocus.GetRight(anchor) is null && anchorRef.Current is null && targetRef.Current is null,
            "Unmount left a stale reference target or ref cell.");
        Check(AutomationProperties.GetLabeledBy(anchor) is null &&
              anchor.GetValue(WpfModifierProperties.FlowsToProperty) is null,
            "Unmount left stale accessibility targets.");
    }

    private sealed record ScalarElement(ElementRef<Button> Target) : Element;

    private sealed record ListElement(IReadOnlyList<ElementRef<Button>> Targets) : Element;

    private sealed class ScalarSink : FrameworkElement
    {
        public FrameworkElement? Target { get; set; }
    }

    private sealed class ListSink : FrameworkElement
    {
        public List<FrameworkElement> Targets { get; } = [];
    }

    private static async Task VerifyDescriptorReferences(ReactorHost host)
    {
        var target = TypedElementRef.Create<Button>();
        var scalar = new ControlDescriptor<ScalarElement, ScalarSink>()
            .Reference(element => element.Target, (control, value) => control.Target = value);
        var scalarControl = scalar.Mount(new ScalarElement(target));
        Check(scalarControl.Target is null, "A descriptor reference should start unresolved.");

        host.Mount(_ => Button("descriptor-target").Ref(target));
        await host.WaitForIdleAsync();
        Check(scalarControl.Target is Button, "Descriptor scalar reference did not follow a mounted target.");

        host.Mount(_ => TextBlock("descriptor-target-unmounted"));
        await host.WaitForIdleAsync();
        Check(scalarControl.Target is null, "Descriptor scalar reference was not cleared on target unmount.");
        scalar.Unmount(scalarControl);
        host.Mount(_ => Button("after-scalar-unmount").Ref(target));
        await host.WaitForIdleAsync();
        Check(scalarControl.Target is null, "Descriptor scalar edge remained subscribed after unmount.");

        var first = TypedElementRef.Create<Button>();
        var second = TypedElementRef.Create<Button>();
        var list = new ControlDescriptor<ListElement, ListSink>()
            .ReferenceList(element => element.Targets,
                (panel, values) =>
                {
                    panel.Targets.Clear();
                    panel.Targets.AddRange(values);
                });
        var listControl = list.Mount(new ListElement([first, second]));
        Check(listControl.Targets.Count == 0, "A descriptor list reference should start empty.");

        host.Mount(_ => HStack(Button("first").Ref(first), Button("second").Ref(second)));
        await host.WaitForIdleAsync();
        Check(listControl.Targets.Count == 2 && listControl.Targets[0] is Button { Content: "first" } &&
            listControl.Targets[1] is Button { Content: "second" },
            "Descriptor list reference did not preserve resolved declaration order.");

        host.Mount(_ => Button("only-first").Ref(first));
        await host.WaitForIdleAsync();
        Check(listControl.Targets.Count == 1 && listControl.Targets[0] is Button { Content: "only-first" },
            "Descriptor list reference did not remove an unmounted target.");

        list.Unmount(listControl);
        host.Mount(_ => Button("after-unmount").Ref(first));
        await host.WaitForIdleAsync();
        Check(listControl.Targets.Count == 0, "Descriptor list edge remained subscribed after unmount.");
    }
}
