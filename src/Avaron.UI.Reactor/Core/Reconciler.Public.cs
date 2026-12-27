using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Avaron.UI.Reactor.Core.V1Protocol;
using Avaron.UI.Reactor.Elements;
using Microsoft.Extensions.Logging;

namespace Avaron.UI.Reactor;

/// <summary>Owns standalone trees in addition to the component host's root.</summary>
public sealed partial class Reconciler : IDisposable
{
    private static volatile bool _enableBitmaskDiff;

    /// <summary>Compare text descriptors directly to avoid reading unchanged native properties.</summary>
    public static bool EnableBitmaskDiff
    {
        get => _enableBitmaskDiff;
        set => _enableBitmaskDiff = value;
    }

    private readonly Dictionary<UIElement, StandaloneRoot> _standalone = new(ReferenceEqualityComparer.Instance);
    private readonly ILogger? _logger;
    private bool _disposed;
    private int _standaloneDepth;

    private sealed class StandaloneRoot(Action request)
    {
        internal Action Request = request;
        internal MountedNode? Node;
        internal void Invalidate() => Request();
    }

    public Reconciler(ILogger? logger = null)
    {
        _logger = logger;
        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatch = work =>
        {
            if (dispatcher.CheckAccess()) work();
            else dispatcher.BeginInvoke(work);
        };
        scheduleComponentRender = () => dispatcher.BeginInvoke(() =>
        {
            if (!_disposed && _root is not null)
            {
                ReconcileDirty();
                CommitEffects();
            }
        });
    }

    public UIElement? Mount(Element element, Action requestRerender) =>
        Reconcile(null, element ?? throw new ArgumentNullException(nameof(element)), null, requestRerender);

    public UIElement? Reconcile(Element? oldElement, Element? newElement, UIElement? existingControl, Action requestRerender)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(requestRerender);
        var outer = _standaloneDepth == 0;
        if (outer)
        {
            BeginDiagnosticPass();
            _contextsRenderedThisPass.Clear();
        }
        var previousSchedule = scheduleComponentRender;
        _standaloneDepth++;
        try
        {
            if (newElement is null)
            {
                if (existingControl is not null) UnmountChild(existingControl);
                return null;
            }
            var root = existingControl is not null && _standalone.TryGetValue(existingControl, out var mounted)
                ? mounted : new StandaloneRoot(requestRerender);
            root.Request = requestRerender;
            scheduleComponentRender = root.Invalidate;
            var node = ReconcileNode(root.Node, newElement, null);
            if (existingControl is not null) _standalone.Remove(existingControl);
            root.Node = node;
            _standalone[node.Control] = root;
            ApplyElementNameBindings(node);
            if (outer) CommitEffects();
            return node.Control;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Reconciliation failed for {ElementType}", newElement?.GetType().Name);
            throw;
        }
        finally
        {
            scheduleComponentRender = previousSchedule;
            _standaloneDepth--;
        }
    }

    public UIElement? UpdateChild(Element oldEl, Element newEl, UIElement control, Action requestRerender)
    {
        var result = Reconcile(oldEl, newEl, control, requestRerender);
        return ReferenceEquals(control, result) ? null : result;
    }

    public void UnmountChild(UIElement control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (_standalone.Remove(control, out var root) && root.Node is not null)
            Release(root.Node);
    }

    public static void SetElementTag(FrameworkElement control, Element? element) =>
        ProtocolState.Get(control).Current = element;

    public static Element? GetElementTag(UIElement control) =>
        ProtocolState.TryGet(control, out var state) ? state!.Current : null;

    public static Element? GetElementTag(FrameworkElement fe) => GetElementTag((UIElement)fe);

    public static void DetachReactorState(FrameworkElement fe)
    {
        ProtocolState.Detach(fe);
        ReferenceEdgeWiring.TeardownReferenceEdges(fe);
    }

    public void RegisterType<TElement, TControl>(
        Func<Reconciler, TElement, Action, TControl> mount,
        Func<Reconciler, TElement, TElement, TControl, Action, UIElement?> update,
        Action<Reconciler, TControl>? unmount = null)
        where TElement : Element where TControl : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(mount);
        ArgumentNullException.ThrowIfNull(update);
        if (!_handlers.TryAdd(typeof(TElement), new Callbacks<TElement, TControl>(mount, update, unmount)))
            throw new InvalidOperationException($"A handler is already registered for {typeof(TElement).FullName}.");
    }

    private sealed class Callbacks<TElement, TControl>(
        Func<Reconciler, TElement, Action, TControl> mount,
        Func<Reconciler, TElement, TElement, TControl, Action, UIElement?> update,
        Action<Reconciler, TControl>? unmount) : IHandlerEntry
        where TElement : Element where TControl : FrameworkElement
    {
        public bool HandlesChildren => false;
        public FrameworkElement Mount(MountContext ctx, Element element) =>
            mount(ctx.Reconciler, (TElement)element, ctx.RequestRerender);
        public FrameworkElement Update(UpdateContext ctx, Element oldEl, Element newEl, FrameworkElement control)
        {
            var result = update(ctx.Reconciler, (TElement)oldEl, (TElement)newEl, (TControl)control, ctx.RequestRerender);
            if (result is null || ReferenceEquals(result, control)) return control;
            if (result is not TControl replacement)
                throw new InvalidOperationException($"The replacement must be a {typeof(TControl).FullName}.");
            unmount?.Invoke(ctx.Reconciler, (TControl)control);
            return replacement;
        }
        public void Unmount(UnmountContext ctx, Element element, FrameworkElement control) =>
            unmount?.Invoke(ctx.Reconciler, (TControl)control);
        // RegisterType has no child or after-mount callback. The reconciler owns child traversal.
        public void ReconcileChildren(MountContext ctx, Element? oldEl, Element newEl, FrameworkElement control) =>
            throw new InvalidOperationException("Child traversal belongs to the reconciler.");
        public void AfterChildrenMount(MountContext ctx, Element element, FrameworkElement control) { }
    }

    public static void ApplyResourceOverrides(FrameworkElement fe, ResourceOverrides? oldOverrides, ResourceOverrides? newOverrides)
        => ApplyResourceOverrides(fe, oldOverrides, newOverrides, ElementTheme.Default);

    public static void ApplyResourceOverrides(FrameworkElement fe, ResourceOverrides? oldOverrides,
        ResourceOverrides? newOverrides, ElementTheme effectiveTheme)
    {
        if (newOverrides is null) ElementExtensions.ClearResources(fe);
        else ElementExtensions.ApplyResources(fe, newOverrides, effectiveTheme);
    }

    public static void ApplyThemeBindings(FrameworkElement fe, IReadOnlyDictionary<string, ThemeRef> bindings)
    {
        foreach (var (name, theme) in bindings)
        {
            var property = name switch
            {
                nameof(Control.Background) => Control.BackgroundProperty,
                nameof(Control.Foreground) => TextElement.ForegroundProperty,
                nameof(Control.BorderBrush) => Control.BorderBrushProperty,
                _ => null
            };
            if (property is not null) fe.SetValue(Element.MapProperty(fe, property), theme.Resolve(fe));
        }
    }

    private static string? CaptionName(string? caption)
    {
        if (string.IsNullOrWhiteSpace(caption)) return null;
        var starts = StringInfo.ParseCombiningCharacters(caption);
        return starts.Length > 100 ? caption[..starts[100]] : caption;
    }

    public static void ApplyDefaultAutomationName(FrameworkElement fe, string? caption)
    {
        if (CaptionName(caption) is { } name && string.IsNullOrEmpty(AutomationProperties.GetName(fe)))
            AutomationProperties.SetName(fe, name);
    }

    public static void UpdateDefaultAutomationName(FrameworkElement fe, string? oldCaption, string? newCaption)
    {
        var current = AutomationProperties.GetName(fe);
        if (!string.IsNullOrEmpty(current) && current != CaptionName(oldCaption)) return;
        if (CaptionName(newCaption) is { } name) AutomationProperties.SetName(fe, name);
        else fe.ClearValue(AutomationProperties.NameProperty);
    }

    internal void InvalidateThemeConsumers()
    {
        if (_root is not null) Visit(_root);

        static void Visit(MountedNode node)
        {
            if (node.Component is not null) node.Dirty = true;
            foreach (var child in node.Children) Visit(child);
            foreach (var child in node.ProtocolChildren.Nodes) Visit(child);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Reset();
        foreach (var control in _standalone.Keys.ToArray()) UnmountChild(control);
        _mounted.Clear();
        _modified.Clear();
        _poolReturns.Clear();
        Pool.Dispose();
    }
}
