using System.Diagnostics.Tracing;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Core.Diagnostics;
using Avaron.UI.Reactor.Diagnostics;

namespace Avaron.UI.Reactor;

public sealed partial class Reconciler
{
    private readonly List<UIElement> _mounted = [];
    private readonly List<UIElement> _modified = [];
    public IReadOnlyList<UIElement> LastMountedElements => ReactorFeatureFlags.HighlightReconcileChanges ? _mounted : [];
    public IReadOnlyList<UIElement> LastModifiedElements => ReactorFeatureFlags.HighlightReconcileChanges ? _modified : [];

    internal int Diffed { get; private set; }
    internal int Skipped { get; private set; }
    internal int Created { get; private set; }
    internal int Modified { get; private set; }
    internal RenderError? LastError { get; private set; }

    internal void BeginDiagnosticPass()
    {
        Diffed = Skipped = Created = Modified = 0;
        _mounted.Clear();
        _modified.Clear();
        LastError = null;
    }

    private void RecordDiff(FrameworkElement control, Element element, Element? previous)
    {
        Diffed++;
        if (previous is null) Created++;
        else if (!Equals(element, previous)) Modified++;
        ReactorDiagnostics.RecordElement(control, element);
        if (ReactorFeatureFlags.HighlightReconcileChanges && (previous is null || !Equals(element, previous)))
        {
            (previous is null ? _mounted : _modified).Add(control);
            ReconcileHighlight.Show(control, previous is null);
        }
        if (ReactorFeatureFlags.WarnLayoutFootguns && element is StackPanelElement &&
            System.Windows.Controls.ScrollViewer.GetVerticalScrollBarVisibility(control) == System.Windows.Controls.ScrollBarVisibility.Disabled &&
            control is System.Windows.Controls.StackPanel { Orientation: System.Windows.Controls.Orientation.Vertical } stack &&
            stack.Children.OfType<FrameworkElement>().Any(static child => child.VerticalAlignment == VerticalAlignment.Stretch &&
                !double.IsNaN(child.Height)))
            System.Diagnostics.Trace.TraceWarning("A vertical StackPanel child uses stretch alignment with a fixed height.");
    }

    private void RecordComponentError(Exception error, Component component) =>
        LastError = new(error, RenderErrorSource.ComponentRender, component.GetType().Name, false);

    private static void PublishComponent(FrameworkElement control, Component component, long renderStart)
    {
        if (ReactorTrace.TryGetComponentId(control, out var id))
            ReactorTrace.Publish(40, "ComponentRendered", EventLevel.Verbose, (EventKeywords)0x4000,
                [component.GetType().Name, id, "render", (long)System.Diagnostics.Stopwatch.GetElapsedTime(renderStart).TotalMicroseconds], ["componentName", "componentId", "reason", "elapsedMicroseconds"]);
    }
}

internal sealed class ReconcileHighlight(UIElement element, Brush stroke) : Adorner(element)
{
    internal static void Show(FrameworkElement control, bool created)
    {
        var layer = AdornerLayer.GetAdornerLayer(control);
        if (layer is null) return;
        var adorner = new ReconcileHighlight(control, created ? Brushes.ForestGreen : Brushes.Goldenrod)
            { IsHitTestVisible = false };
        layer.Add(adorner);
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => { timer.Stop(); layer.Remove(adorner); };
        timer.Start();
    }

    protected override void OnRender(DrawingContext drawingContext) =>
        drawingContext.DrawRectangle(null, new Pen(stroke, 2), new Rect(AdornedElement.RenderSize));
}
