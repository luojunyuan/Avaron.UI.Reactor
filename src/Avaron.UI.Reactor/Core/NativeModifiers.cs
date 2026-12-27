using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public abstract partial record Element
{
    // Preview.19 modifier state retained on the immutable element. WPF maps
    // values it supports directly and keeps the rest as attached metadata so
    // source chains remain portable.
    public Avaron.UI.Reactor.Animation.AnimationConfig? Animation { get; init; }
    public Avaron.UI.Reactor.Animation.InteractionStatesConfig? InteractionStates { get; init; }
    public Avaron.UI.Reactor.Animation.KeyframeEntry[]? KeyframeAnimations { get; init; }
    public LayoutAnimationConfig? LayoutAnimation { get; init; }
    public Avaron.UI.Reactor.Animation.ScrollAnimationConfig? ScrollAnimation { get; init; }
    public string? ConnectedAnimationKey { get; init; }
    public Avaron.UI.Reactor.Animation.StaggerConfig? StaggerConfig { get; init; }
    public AccessibilityModifiers Accessibility { get; init; } = new();
    public BackdropChoice? Backdrop { get; init; }
    public Element? AttachedFlyout { get; init; }
    public Element? ContextFlyout { get; init; }
    public ElementRef? Ref { get; init; }
    public ElementRef? ToolTipPlacementTargetRef { get; init; }
    public ElementRef? XYFocusUpRef { get; init; }
    public ElementRef? XYFocusDownRef { get; init; }
    public ElementRef? XYFocusLeftRef { get; init; }
    public ElementRef? XYFocusRightRef { get; init; }
    public ElementSoundMode? ElementSoundMode { get; init; }
    public ElementTheme? RequestedTheme { get; init; }
    public TransitionCollection? ContentTransitions { get; init; }

    internal ImmutableDictionary<object, object?> Providers { get; init; } =
        ImmutableDictionary.Create<object, object?>(ReferenceEqualityComparer.Instance);
    internal ImmutableDictionary<DependencyProperty, object?> LocalValues { get; init; } =
        ImmutableDictionary<DependencyProperty, object?>.Empty;
    internal Action<FrameworkElement>? Configure { get; init; }
    internal Action<FrameworkElement>? Mounted { get; init; }
    internal Action<FrameworkElement>? Unmounted { get; init; }
    // These lifetimes belong to a modifier, not the whole element. Reusing the
    // native control must still release a removed resource or event subscription.
    internal ImmutableDictionary<object, Action<FrameworkElement>> OnRemoved { get; init; } =
        ImmutableDictionary<object, Action<FrameworkElement>>.Empty;
    internal ElementRef? ReferenceTarget { get; init; }
    internal ImmutableDictionary<RoutedEvent, Delegate> Handlers { get; init; } =
        ImmutableDictionary<RoutedEvent, Delegate>.Empty;

    internal void BeforePatch(FrameworkElement control, Element? previous)
    {
        ModifierRuntime.BeforePatch(control, this, previous);
        if (Motion is { } motion)
            motion.Apply(control, previous?.Motion, previous is null, LocalValues.GetValueOrDefault(UIElement.OpacityProperty) is double value ? value : 1);
        else if (previous?.Motion != null)
        {
            control.BeginAnimation(UIElement.OpacityProperty, null);
            control.ClearValue(UIElement.RenderTransformProperty);
        }
        if (previous is null) return;
        foreach (var (key, remove) in previous.OnRemoved)
            if (!OnRemoved.ContainsKey(key)) remove(control);
        foreach (var (ev, handler) in previous.Handlers)
            control.RemoveHandler(ev, handler);
        foreach (var property in previous.LocalValues.Keys)
            if (!LocalValues.ContainsKey(property)) control.ClearValue(MapProperty(control, property));
        if (previous.ReferenceTarget is { } prior && !ReferenceEquals(prior, ReferenceTarget) && ReferenceEquals(prior.Current, control))
            prior.Current = null;
    }

    // WPF exposes several visual properties through distinct owners. Resolve the
    // correct dependency property on the rendered type, including custom controls.
    private static DependencyProperty MapProperty(FrameworkElement control, DependencyProperty property)
    {
        if (property == Control.BackgroundProperty)
        {
            if (control is TextBlock) return TextBlock.BackgroundProperty;
            if (control is Border) return Border.BackgroundProperty;
            if (control is Panel) return Panel.BackgroundProperty;
        }
        if (control is Border)
        {
            if (property == Control.BorderBrushProperty) return Border.BorderBrushProperty;
            if (property == Control.BorderThicknessProperty) return Border.BorderThicknessProperty;
            if (property == Control.PaddingProperty) return Border.PaddingProperty;
        }
        if (control is TextBlock && property == Control.PaddingProperty) return TextBlock.PaddingProperty;
        return property;
    }

    internal void FinishPatch(FrameworkElement control, bool first)
    {
        foreach (var (property, value) in LocalValues)
        {
            var mapped = MapProperty(control, property);
            var actual = value is ThemeRef theme ? theme.Resolve(control) : value;
            if (!Equals(control.ReadLocalValue(mapped), actual)) control.SetValue(mapped, actual);
        }
        ModifierRuntime.AfterLocalValues(control, this);
        Configure?.Invoke(control);
        foreach (var (ev, handler) in Handlers)
            control.AddHandler(ev, handler);
        if (ReferenceTarget is { } target) target.Current = control;
        if (first) Mounted?.Invoke(control);
    }

    internal void DetachNative(FrameworkElement control)
    {
        ModifierRuntime.Clear(control);
        foreach (var cleanup in OnRemoved.Values) cleanup(control);
        foreach (var (ev, handler) in Handlers)
            control.RemoveHandler(ev, handler);
        if (ReferenceTarget is { } target && ReferenceEquals(target.Current, control)) target.Current = null;
        Unmounted?.Invoke(control);
    }
}

public sealed class ElementRef
{
    private const int MaxCurrentChangedDispatchDepth = 32;

    [ThreadStatic]
    private static int s_dispatchDepth;

    private FrameworkElement? _current;
    private bool _dispatching;

    /// <summary>
    /// Raised after the mounted control changes.  The event is internal because
    /// reference builders are the supported subscription surface; keeping the
    /// event out of the public API prevents callers from retaining controls past
    /// their element lifetime.
    /// </summary>
    internal event Action<FrameworkElement?>? CurrentChanged;

    /// <summary>Number of internal reference-edge subscribers.</summary>
    internal int CurrentChangedSubscriberCount => CurrentChanged?.GetInvocationList().Length ?? 0;

    public FrameworkElement? Current
    {
        get => _current;
        internal set => SetCurrent(value);
    }

    internal void SetCurrent(FrameworkElement? value)
    {
        if (ReferenceEquals(_current, value)) return;
        _current = value;

        var handler = CurrentChanged;
        if (handler is null || _dispatching || s_dispatchDepth >= MaxCurrentChangedDispatchDepth)
            return;

        _dispatching = true;
        s_dispatchDepth++;
        try
        {
            handler(value);
        }
        finally
        {
            s_dispatchDepth--;
            _dispatching = false;
        }
    }
}

public sealed class ElementRef<T> where T : FrameworkElement
{
    internal ElementRef Inner { get; } = new();
    public T? Current => Inner.Current as T;
    public static implicit operator ElementRef(ElementRef<T> typed) => typed.Inner;
}

public static class TypedElementRef
{
    public static ElementRef<T> Create<T>() where T : FrameworkElement => new();
}

public sealed partial class RenderContext
{
    public RenderContext() : this(static action => action(), static () => { }) { }
    internal ReactorHost? Owner => _contextValues.GetValueOrDefault(ReactorHost.HostContext) as ReactorHost;
    internal RenderScope EnterRenderScope() => new(this);
    internal readonly struct RenderScope : IDisposable
    {
        private readonly RenderContext _context;
        private readonly ValidationContext? _previous;
        private readonly Localization.IntlAccessor? _priorLocale;
        private readonly object? _inherited;
        private readonly bool _provided;

        internal RenderScope(RenderContext context)
        {
            _context = context;
            _previous = ValidationRenderScope.Current;
            _priorLocale = Localization.ReactorStrings.SwapRenderScope(
                context._contextValues.GetValueOrDefault(Localization.IntlContexts.Locale) as Localization.IntlAccessor);
            _provided = context._contextValues.TryGetValue(ValidationContexts.Current, out _inherited);
            ValidationRenderScope.SetCurrent(_inherited as ValidationContext);
        }

        public void Dispose()
        {
            ValidationRenderScope.SetCurrent(_previous);
            Localization.ReactorStrings.SetRenderScope(_priorLocale);
            if (_provided) _context._contextValues[ValidationContexts.Current] = _inherited;
            else _context._contextValues.Remove(ValidationContexts.Current);
        }
    }

    private WindowPersistedScope? _standaloneScope;
    partial void DisposePlatformState() => _standaloneScope?.Dispose();
    internal WindowPersistedScope WindowScope => Owner?.WindowScope ?? (_standaloneScope ??= new());
    internal bool Inherit(RenderContext parent)
    {
        if (_contextValues.Count == parent._contextValues.Count &&
            parent._contextValues.All(p => _contextValues.TryGetValue(p.Key, out var value) && Equals(value, p.Value)))
            return false;
        _contextValues.Clear();
        CopyContextValuesFrom(parent);
        return true;
    }

    internal RenderContext WithProviders(Element element)
    {
        if (element.Providers.IsEmpty) return this;
        var scope = new RenderContext(dispatch, requestRender);
        scope.CopyContextValuesFrom(this);
        foreach (var (key, value) in element.Providers)
            scope.SetContextValue(key, value);
        return scope;
    }

    public ElementRef<T> UseElementRef<T>() where T : FrameworkElement => UseMemo(static () => new ElementRef<T>());
}

public abstract partial class Component
{
    protected ElementRef<T> UseElementRef<T>() where T : FrameworkElement => Hooks.UseElementRef<T>();
}
