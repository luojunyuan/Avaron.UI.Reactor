using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using Avaron.UI.Reactor.Diagnostics;
using Avaron.UI.Reactor.Hosting;

namespace Avaron.UI.Reactor.Core.Diagnostics;

public enum KeyedListDiagnosticKind { NullKey, DuplicateKey }

public sealed record KeyedListDiagnostic(
    DateTime TimestampUtc, string? ControlContext, KeyedListDiagnosticKind Kind,
    IReadOnlyList<string> SampleKeys, int Count)
{
    public string? ComponentName { get; init; }
    public SourceLocation? CallSite { get; init; }
}

public sealed record ComponentSnapshot(string Name, string Kind, bool IsRoot,
    IReadOnlyList<DiagnosticValue> Props, IReadOnlyList<DiagnosticValue> State,
    IReadOnlyList<DiagnosticValue> Contexts);

public sealed record DiagnosticValue(int Index, string Name, string Kind, string Type,
    string Value, bool Editable, bool MigratedByHotReload);

public sealed record AppliedProperty(string Modifier, string Property, string Value);

public sealed record ReferenceEdgeSnapshot(string Property, bool IsList, int Index,
    string? TargetAutomationId, string? ExpectedTargetTypeName, bool IsResolved, UIElement? Target);

public enum ReactorHostKind { WindowHost, HostControl }

public sealed class ReactorHostInfo
{
    internal ReactorHostInfo(ReactorHost host)
    {
        HostControl = host as ReactorHostControl;
        Kind = HostControl is null ? ReactorHostKind.WindowHost : ReactorHostKind.HostControl;
        Host = HostControl is null ? host : null;
        ReactorWindow = host.OwningWindow;
        Window = host.DiagnosticWindow;
        HostElement = host;
        RootControl = host.Content as UIElement;
        RootComponentName = host.RenderFunctionName is null ? host.RootComponent?.GetType().Name : null;
        RootRenderFunctionName = host.RenderFunctionName;
        MountSite = host.MountSite;
    }

    public ReactorHostKind Kind { get; }
    public ReactorHost? Host { get; }
    public ReactorHostControl? HostControl { get; }
    public ReactorWindow? ReactorWindow { get; }
    public Window? Window { get; }
    public FrameworkElement? HostElement { get; }
    public UIElement? RootControl { get; }
    public string? RootComponentName { get; }
    public string? RootRenderFunctionName { get; }
    public SourceLocation? MountSite { get; }
}

public static class ReactorDiagnostics
{
    public const int MaxRecentEntries = 64;
    public const int MaxSampleKeys = 8;
    private static readonly object Gate = new();
    private static readonly List<WeakReference<ReactorHost>> Hosts = [];
    private static readonly List<(WeakReference<FrameworkElement> Control, KeyedListDiagnostic Warning)> Warnings = [];
    private static readonly ConditionalWeakTable<UIElement, MountedDiagnostic> Nodes = new();

    internal sealed class MountedDiagnostic
    {
        internal Element? Element;
        internal RenderContext? Context;
        internal Component? Component;
        internal object? Props;
        internal bool IsRoot;
    }

    public static DependencyProperty SourceProperty { get; } = DependencyProperty.RegisterAttached(
        "ReactorSource", typeof(string), typeof(ReactorDiagnostics), new PropertyMetadata(null));

    public static bool IsSourcePublishingEnabled => ReactorSourceMap.Enabled;

    public static string? GetSource(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(SourceProperty) as string;
    }

    public static IReadOnlyList<ReactorHostInfo> GetHosts()
    {
        lock (Gate)
        {
            Hosts.RemoveAll(static reference => !reference.TryGetTarget(out _));
            return Hosts.Select(static reference => reference.TryGetTarget(out var host) ? host : null)
                .OfType<ReactorHost>().Where(static host => host.Dispatcher.CheckAccess())
                .Select(static host => new ReactorHostInfo(host)).ToArray();
        }
    }

    internal static void NotifyResourcesChanged()
    {
        ReactorHost[] snapshot;
        lock (Gate)
        {
            Hosts.RemoveAll(static reference => !reference.TryGetTarget(out _));
            snapshot = Hosts.Select(static reference => reference.TryGetTarget(out var host) ? host : null)
                .OfType<ReactorHost>().ToArray();
        }
        foreach (var host in snapshot) host.RefreshThemeResources();
    }

    internal static void RegisterHost(ReactorHost host)
    {
        lock (Gate)
        {
            Hosts.RemoveAll(reference => !reference.TryGetTarget(out var existing) || ReferenceEquals(existing, host));
            Hosts.Add(new(host));
        }
    }

    internal static void UnregisterHost(ReactorHost host)
    {
        lock (Gate)
            Hosts.RemoveAll(reference => !reference.TryGetTarget(out var existing) || ReferenceEquals(existing, host));
    }

    public static IReadOnlyList<KeyedListDiagnostic> RecentKeyedListWarnings
    {
        get { lock (Gate) return Warnings.Select(static entry => entry.Warning).Reverse().ToArray(); }
    }

    public static void ClearRecentKeyedListWarnings()
    {
        lock (Gate) Warnings.Clear();
    }

    internal static void Record(FrameworkElement control, Element element, KeyedListDiagnosticKind kind,
        IReadOnlyList<string> keys, int count)
    {
        var sample = keys.Take(MaxSampleKeys).ToArray();
        lock (Gate)
        {
            var prior = Warnings.FindIndex(entry => entry.Control.TryGetTarget(out var target) &&
                ReferenceEquals(target, control) && entry.Warning.Kind == kind && entry.Warning.SampleKeys.SequenceEqual(sample));
            if (prior >= 0) return;
            if (Warnings.Count == MaxRecentEntries) Warnings.RemoveAt(0);
            Warnings.Add((new(control), new(DateTime.UtcNow, control.GetType().Name, kind, sample, count)
                { CallSite = element.CallSite }));
        }
    }

    internal static void RecordElement(FrameworkElement control, Element element)
    {
        Nodes.GetOrCreateValue(control).Element = element;
        var source = IsSourcePublishingEnabled ? element.CallSite : null;
        if (source is { } location)
            control.SetValue(SourceProperty, location.ToString());
        else if (control.ReadLocalValue(SourceProperty) != DependencyProperty.UnsetValue)
            control.ClearValue(SourceProperty);
    }

    internal static void RecordComponent(UIElement control, Component component, RenderContext context,
        bool isRoot, object? props = null)
    {
        var node = Nodes.GetOrCreateValue(control);
        if (isRoot && node.Context is not null && !node.IsRoot) return;
        node.Context = context;
        node.Component = component;
        node.Props = props;
        node.IsRoot = isRoot;
        ReactorTrace.Register(control, context);
    }

    internal static void Release(FrameworkElement control)
    {
        Nodes.Remove(control);
        control.ClearValue(SourceProperty);
        ReactorTrace.Unregister(control);
    }

    private static MountedDiagnostic? Find(UIElement control)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.Dispatcher.VerifyAccess();
        return Nodes.TryGetValue(control, out var entry) ? entry : null;
    }

    internal static Element? GetElement(UIElement control) => Find(control)?.Element;

    public static ComponentSnapshot? DescribeComponent(UIElement element)
    {
        var node = Find(element);
        return node?.Component is { } component && node.Context is { } context
            ? context.Describe(component.GetType().Name, node.IsRoot, node.Props)
            : null;
    }

    public static bool TrySetState(UIElement element, int hookIndex, string text, out string? error)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Find(element)?.Context is { } context)
            return context.TrySetDiagnosticState(hookIndex, text, out error);
        error = "no Reactor component is hosted at this element";
        return false;
    }

    public static bool Rerender(UIElement element) => Find(element)?.Context?.RequestDiagnosticRender() == true;

    public static IReadOnlyList<AppliedProperty> GetAppliedProperties(UIElement control)
    {
        if (Find(control)?.Element is null) return [];
        var properties = new List<AppliedProperty>();
        var locals = control.GetLocalValueEnumerator();
        while (locals.MoveNext())
        {
            var (property, value) = (locals.Current.Property, locals.Current.Value);
            if (property != SourceProperty)
                properties.Add(new(property.OwnerType.Name, property.Name, RenderContext.DiagnosticText(value)));
        }
        return properties;
    }

    public static IReadOnlyList<ReferenceEdgeSnapshot> GetReferenceEdges(UIElement control)
    {
        var element = Find(control)?.Element;
        if (element is null) return [];
        var result = control is FrameworkElement framework
            ? V1Protocol.ReferenceEdgeWiring.Describe(framework)
            : [];
        var id = element.Accessibility.LabeledBy;
        if (id is not null && !result.Any(static edge => edge.Property == "LabeledBy"))
        {
            var target = AutomationProperties.GetLabeledBy(control);
            result.Add(new("LabeledBy", false, 0, id, nameof(UIElement), target is not null, target));
        }
        return result;
    }
}
