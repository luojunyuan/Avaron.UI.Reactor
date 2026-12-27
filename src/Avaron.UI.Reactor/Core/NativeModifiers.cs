using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public abstract partial record Element
{
    public Avaron.UI.Reactor.Animation.AnimationConfig? Animation
    {
        get => AnimationConfig;
        init => AnimationConfig = value;
    }
    private static readonly AccessibilityModifiers DefaultAccessibility = new();
    public AccessibilityModifiers Accessibility
    {
        get => Modifiers.Accessibility ?? DefaultAccessibility;
        init => Modifiers = Modifiers with { Accessibility = value };
    }
    public BackdropChoice? Backdrop
    {
        get => Modifiers.Backdrop;
        init => Modifiers = Modifiers with { Backdrop = value };
    }
    public Element? AttachedFlyout
    {
        get => Modifiers.AttachedFlyout;
        init => Modifiers = Modifiers with { AttachedFlyout = value };
    }
    public Element? ContextFlyout
    {
        get => Modifiers.ContextFlyout;
        init => Modifiers = Modifiers with { ContextFlyout = value };
    }
    public ElementRef? Ref
    {
        get => Modifiers.Ref;
        init => Modifiers = Modifiers with { Ref = value };
    }
    public ElementRef? ToolTipPlacementTargetRef
    {
        get => Modifiers.ToolTipPlacementTargetRef;
        init => Modifiers = Modifiers with { ToolTipPlacementTargetRef = value };
    }
    public ElementRef? XYFocusUpRef
    {
        get => Modifiers.XYFocusUpRef;
        init => Modifiers = Modifiers with { XYFocusUpRef = value };
    }
    public ElementRef? XYFocusDownRef
    {
        get => Modifiers.XYFocusDownRef;
        init => Modifiers = Modifiers with { XYFocusDownRef = value };
    }
    public ElementRef? XYFocusLeftRef
    {
        get => Modifiers.XYFocusLeftRef;
        init => Modifiers = Modifiers with { XYFocusLeftRef = value };
    }
    public ElementRef? XYFocusRightRef
    {
        get => Modifiers.XYFocusRightRef;
        init => Modifiers = Modifiers with { XYFocusRightRef = value };
    }
    public ElementSoundMode? ElementSoundMode
    {
        get => Modifiers.ElementSoundMode;
        init => Modifiers = Modifiers with { ElementSoundMode = value };
    }
    public ElementTheme? RequestedTheme
    {
        get => Modifiers.RequestedTheme;
        init => Modifiers = Modifiers with { RequestedTheme = value };
    }
    internal Action<FrameworkElement>? Mounted
    {
        get => Modifiers.OnMountAction;
        init => Modifiers = Modifiers with { OnMountAction = value };
    }
    internal Action<FrameworkElement>? Unmounted
    {
        get => Modifiers.OnUnmountAction;
        init => Modifiers = Modifiers with { OnUnmountAction = value };
    }
    internal ElementRef? ReferenceTarget
    {
        get => Modifiers.Ref;
        init => Modifiers = Modifiers with { Ref = value };
    }
    public TransitionCollection? ContentTransitions
    {
        get => ThemeTransitions?.Children is { } transitions ? new(transitions) : null;
        init => ThemeTransitions = (ThemeTransitions ?? new()) with { Children = value?.ToArray() };
    }

    internal ImmutableDictionary<DependencyProperty, object?> LocalValues { get; init; } =
        ImmutableDictionary<DependencyProperty, object?>.Empty;
    internal Action<FrameworkElement>? Configure { get; init; }
    // These lifetimes belong to a modifier, not the whole element. Reusing the
    // native control must still release a removed resource or event subscription.
    internal ImmutableDictionary<object, Action<FrameworkElement>> OnRemoved { get; init; } =
        ImmutableDictionary<object, Action<FrameworkElement>>.Empty;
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
        if (previous.FocusMetadata is { } previousFocus &&
            !Equals(previousFocus, FocusMetadata))
        {
            previousFocus.Manager.ClearControl(previousFocus.FieldName, control);
        }
        if (FocusMetadata is { } currentFocus)
            currentFocus.Manager.SetControl(currentFocus.FieldName, control);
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
    internal static DependencyProperty MapProperty(FrameworkElement control, DependencyProperty property)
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
            var actual = value is ThemeRef theme ? theme.Resolve(control, RequestedTheme ?? ElementTheme.Default) : value;
            if (!Equals(control.ReadLocalValue(mapped), actual)) control.SetValue(mapped, actual);
        }
        ModifierRuntime.AfterLocalValues(control, this);
        Configure?.Invoke(control);
        GestureModifiers.Apply(control, Modifiers);
        foreach (var (ev, handler) in Handlers)
            control.AddHandler(ev, handler);
        if (ReferenceTarget is { } target) target.Current = control;
        if (first) Mounted?.Invoke(control);
    }

    internal void DetachNative(FrameworkElement control)
    {
        GestureModifiers.Detach(control);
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
    public override string ToString() => $"ElementRef<{typeof(T).Name}>";
    public static implicit operator ElementRef(ElementRef<T> typed) => typed.Inner;
}

public static class UseElementRefExtensions
{
    public static ElementRef<T> UseElementRef<T>(this RenderContext ctx) where T : FrameworkElement =>
        ctx.UseElementRef<T>();

    public static ElementRef<T> UseElementRef<T>(this Component component) where T : FrameworkElement =>
        component.HookContext.UseElementRef<T>();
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
        if (element.ContextValues is not { Count: > 0 } providers) return this;
        var scope = new RenderContext(dispatch, requestRender);
        scope.CopyContextValuesFrom(this);
        foreach (var (key, value) in providers)
            scope.SetContextValue(key, value);
        return scope;
    }

    public ElementRef<T> UseElementRef<T>() where T : FrameworkElement => UseMemo(static () => new ElementRef<T>());
}

public abstract partial class Component
{
    protected ElementRef<T> UseElementRef<T>() where T : FrameworkElement => Hooks.UseElementRef<T>();
}
