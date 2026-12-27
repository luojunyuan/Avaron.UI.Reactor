using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;
using NativeCanvas = System.Windows.Controls.Canvas;

namespace Compatibility;

internal static class ElementStateChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task RunAsync(ReactorHost host)
    {
        CheckStandalone();
        await CheckControlledInput(host);
        var source = Button("copy");
        var first = source.Grid(1, 2, 3, 4).Flex(grow: 2).WrapGridRowSpan(3);
        var second = first.WrapGridColumnSpan(4).Grid(3).Width(60).Opacity(.5);
        Check(source.Attached == null && first.GridColumn == 2 && first.RowSpan == 3 && second.GridRow == 3 &&
              second.Attached![typeof(GridAttached)] is GridAttached(3, 0, 1, 1) &&
              second.Attached[typeof(FlexAttached)] is FlexAttached { Grow: 2 } &&
              first.Attached![typeof(WrapGridAttached)] is WrapGridAttached(3, 1) &&
              second.Attached[typeof(WrapGridAttached)] is WrapGridAttached(3, 4) &&
              second.Modifiers is { Layout.Width: 60, Visual.Opacity: .5 },
            "Copying a descriptor lost attached values or modified an earlier version.");
        Check((source with { CanvasLeft = 42 }) is { CanvasTop: null, CanvasLeft: 42 } &&
              ((source with { CanvasTop = 42 }) with { CanvasTop = null }) is { CanvasTop: null, CanvasLeft: null },
            "The WPF single-axis Canvas aliases must keep the other axis unset.");
        Check(new ButtonElement("pad", Padding: new Thickness(4)).Modifiers.Padding == new Thickness(4),
            "The native constructor must retain padding in the layout group.");

        var previous = new ElementModifiers
        {
            Layout = new() { Width = 40, Height = 20, IsVisible = false, Padding = new Thickness(2) },
            Visual = new() { Background = Brushes.CadetBlue, Opacity = .2 },
            AutomationName = "persistent"
        };
        var merged = previous.Merge(new() { IsVisible = true, Opacity = .75, TabIndex = 7 });
        Check(merged is { Width: 40, Height: 20, IsVisible: true, Opacity: .75, AutomationName: "persistent" }
             && previous is { IsVisible: false, Opacity: .2, TabIndex: null },
            "Merge must be field-wise, immutable and honor explicit false/zero values.");

        int mounted = 0, unmounted = 0, focusEvents = 0;
        var reference = new ElementRef();
        Action<int> advance = null!;
        host.Mount(ctx =>
        {
            var (stage, set) = ctx.UseState(0);
            advance = set;
            var modifiers = (stage < 2 ? merged : new ElementModifiers { Width = 30, Height = 16 }) with
            {
                Ref = reference,
                OnMountAction = _ => mounted++,
                OnUnmountAction = _ => unmounted++,
                OnGotFocus = stage < 2 ? (_, _) => focusEvents += stage + 1 : null
            };
            var node = Button("moving").WithKey("a") with { Modifiers = modifiers };
            var peer = TextBlock("peer").WithKey("b");
            return stage switch
            {
                0 => Canvas(node.Canvas(80, 60, .25, .5), peer),
                1 => Canvas(peer, node.CenterAt(90, 70).Width(60)),
                2 => Canvas(peer, node),
                3 => Canvas(node.CenterAt(30, 30)),
                _ => Canvas(peer)
            };
        });
        await host.WaitForIdleAsync();
        host.UpdateLayout();
        var button = (Button)reference.Current!;
        Check(mounted == 1 && button.Opacity == .75 && button.Background == Brushes.CadetBlue &&
              button.Padding == new Thickness(2) && button.TabIndex == 7 &&
              AutomationProperties.GetName(button) == "persistent",
            "Direct modifier initialization did not reach the mounted control.");
        Check(NativeCanvas.GetLeft(button) == 70 && NativeCanvas.GetTop(button) == 50,
            "The Canvas anchor should use the arranged child size.");
        button.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));

        async Task Step(int stage)
        {
            advance(stage);
            await host.WaitForIdleAsync();
            host.UpdateLayout();
        }
        await Step(1);
        Check(ReferenceEquals(reference.Current, button) && mounted == 1 && NativeCanvas.GetLeft(button) == 60 &&
              NativeCanvas.GetTop(button) == 60, "Keyed movement or CenterAt used stale coordinates.");
        button.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));
        Check(focusEvents == 3, "A stale or duplicate handler survived an update.");
        button.Width = 50;
        host.UpdateLayout();
        Check(NativeCanvas.GetLeft(button) == 65, "The resize callback did not use the latest anchor.");

        await Step(2);
        button.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent));
        button.Width = 38;
        host.UpdateLayout();
        Check(focusEvents == 3 && double.IsNaN(NativeCanvas.GetLeft(button)) && double.IsNaN(NativeCanvas.GetTop(button)) &&
              button.Opacity == 1 && button.Background != Brushes.CadetBlue && AutomationProperties.GetName(button) == "",
            "Removed positioning, brush, automation name, opacity or events survived the patch.");
        await Step(3);
        await Step(4);
        var detachedLeft = NativeCanvas.GetLeft(button);
        button.Width = 80;
        button.Measure(new Size(80, 40));
        button.Arrange(new Rect(0, 0, 80, 40));
        Check(unmounted == 1 && reference.Current == null && NativeCanvas.GetLeft(button).Equals(detachedLeft),
            "A detached canvas child retained its reference, lifecycle, or SizeChanged handler.");
    }

    private static async Task CheckControlledInput(ReactorHost host)
    {
        var edits = new List<string>();
        Action<bool> patch = null!;
        host.Mount(ctx =>
        {
            var (first, set) = ctx.UseState(true);
            patch = set;
            return first ? TextBox("abcdef", placeholderText: "hint") with
            {
                SelectionStart = 2, SelectionLength = 2, MaxLength = 8, Description = "description",
                OnSelectionChanged = (text, start, length) => edits.Add($"{text}:{start}:{length}")
            } : TextBox("abcd", placeholderText: "hint") with { SelectionStart = 50, SelectionLength = 30 };
        });
        await host.WaitForIdleAsync();
        var box = (TextBox)host.Content;
        Check(box.SelectedText == "cd" && edits.Count == 0 && box.MaxLength == 8 &&
              AutomationProperties.GetHelpText(box) == "description", $"Selection = {box.SelectedText} at {box.SelectionStart}, events = {string.Join(',', edits)}, max = {box.MaxLength}, help = {AutomationProperties.GetHelpText(box)}");
        box.Select(1, 3);
        Check(edits.SequenceEqual(["bcd:1:3"]), "A native selection must report the text, start and length once.");
        patch(false);
        await host.WaitForIdleAsync();
        box.Select(0, 1);
        Check(ReferenceEquals(box, host.Content) && edits.Count == 1 && box.MaxLength == 0 &&
              AutomationProperties.GetHelpText(box) == "hint", "Clearing input options retained an event or stale help text.");
    }

    private sealed record StandaloneLabel(string Label, bool Replace = false) : Element;

    private static void CheckStandalone()
    {
        var initialFlag = Avaron.UI.Reactor.Core.ReactorFeatureFlags.HighlightReconcileChanges;
        Avaron.UI.Reactor.Core.ReactorFeatureFlags.HighlightReconcileChanges = true;
        try
        {
            var released = new List<string>();
            using var engine = new Reconciler();
            engine.RegisterType<StandaloneLabel, TextBlock>(
                (_, el, _) => new TextBlock { Text = el.Label },
                (_, _, next, native, _) =>
                {
                    if (next.Replace) return new TextBlock { Text = next.Label };
                    native.Text = next.Label;
                    return native;
                },
                (_, native) => released.Add(native.Text));
            var first = new StandaloneLabel("a");
            var second = new StandaloneLabel("b").Width(28);
            var third = new StandaloneLabel("c", true).Width(32);
            var control = (TextBlock)engine.Mount(first, () => { })!;
            Check(engine.LastMountedElements.Contains(control) && ReferenceEquals(Reconciler.GetElementTag(control), first),
                "A standalone mount did not publish the controlled native element.");
            var update = engine.UpdateChild(first, second, control, () => { });
            Check(update is null && control.Text == "b" && control.Width == 28 &&
                  engine.LastModifiedElements.Contains(control) && released.Count == 0,
                "Same-control updates must not report replacement or release the old node.");
            var replacement = (TextBlock)engine.UpdateChild(second, third, control, () => { })!;
            Check(replacement is { Text: "c", Width: 32 } && Reconciler.GetElementTag(control) == null &&
                ReferenceEquals(Reconciler.GetElementTag(replacement), third) && released.SequenceEqual(["b"]),
                "A handler replacement lost the updated record or failed to release the old control.");
            engine.UnmountChild(replacement);
            engine.UnmountChild(replacement);
            Check(released.SequenceEqual(["b", "c"]) && Reconciler.GetElementTag(replacement) is null,
                "An explicit unmount must be idempotent.");
            Reconciler.ApplyDefaultAutomationName(control, "caption");
            Reconciler.UpdateDefaultAutomationName(control, "caption", "changed");
            Check(AutomationProperties.GetName(control) == "changed", "A default accessible name did not follow its caption.");
            AutomationProperties.SetName(control, "author");
            Reconciler.UpdateDefaultAutomationName(control, "changed", "updated");
            Check(AutomationProperties.GetName(control) == "author", "A caption overwrote a manually supplied name.");
        }
        finally { Avaron.UI.Reactor.Core.ReactorFeatureFlags.HighlightReconcileChanges = initialFlag; }
    }
}
