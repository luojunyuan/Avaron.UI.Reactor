using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Hosting;
using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor;

public enum ColorScheme { Light, Dark, HighContrast }
public enum FocusState { Unfocused, Pointer, Keyboard, Programmatic }

public sealed record AnimatedValueOptions
{
    public static AnimatedValueOptions Default { get; } = new();
    public TimeSpan TimeConstant { get; init; } = TimeSpan.FromMilliseconds(70);
    public double Tolerance { get; init; } = 0.5;
    public bool RespectReducedMotion { get; init; } = true;
}

public sealed partial class RenderContext
{
    public bool UseBreakpoint(double minWidth) => UseWindowSize().Width >= minWidth;
    public bool UseBreakpoint(Window window, double minWidth) => UseWindowSize(window).Width >= minWidth;
    public uint UseDpi()
    {
        var window = UseWindow();
        return UseExternalStore(notify =>
        {
            void Changed(object? sender, uint dpi) => notify();
            window.DpiChanged += Changed;
            return () => window.DpiChanged -= Changed;
        }, () => window.Dpi);
    }
    public ColorScheme UseColorScheme()
    {
        var high = UseHighContrast();
        var dark = UseIsDarkTheme();
        return high ? ColorScheme.HighContrast : dark ? ColorScheme.Dark : ColorScheme.Light;
    }
    public void UseClosingGuard(Func<bool> canClose)
    {
        var window = UseWindow();
        UseEffect(() =>
        {
            void Guard(object? sender, WindowClosingEventArgs e) => e.Cancel |= !canClose();
            window.Closing += Guard;
            return () => window.Closing -= Guard;
        }, window, canClose);
    }
    public ReactorWindow UseOpenWindow(WindowKey key, WindowSpec spec, Func<Component> factory)
    {
        var window = UseMemo(() => ReactorApp.OpenWindow(spec with { Key = key }, factory), key);
        UseEffect(() => () => window.Close(), window);
        UseEffect(() => window.Update(spec with { Key = key }), spec, window);
        return window;
    }
    public void UseSystemBackButton<TRoute>(NavigationHandle<TRoute> nav, Window window) where TRoute : notnull
    {
        UseEffect(() =>
        {
            void Key(object sender, KeyEventArgs e)
            {
                var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
                if (key == System.Windows.Input.Key.BrowserBack ||
                    (key == System.Windows.Input.Key.Left && Keyboard.Modifiers == ModifierKeys.Alt))
                    e.Handled = nav.GoBack();
            }
            void Mouse(object sender, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.XButton1) e.Handled = nav.GoBack();
            }
            window.PreviewKeyDown += Key;
            window.PreviewMouseDown += Mouse;
            return () =>
            {
                window.PreviewKeyDown -= Key;
                window.PreviewMouseDown -= Mouse;
            };
        }, nav, window);
    }

    public (ElementRef Ref, Action RequestFocus) UseElementFocus(FocusState state = FocusState.Programmatic)
    {
        var target = UseMemo(() => new ElementRef());
        return (target, UseCallback(() =>
        {
            if (target.Current is { } node)
                node.Dispatcher.InvokeAsync(() =>
                {
                    if (!ReferenceEquals(node, target.Current)) return;
                    if (state == FocusState.Unfocused) Keyboard.ClearFocus();
                    else node.Focus();
                }, DispatcherPriority.Input);
        }, state));
    }

    public double UseAnimatedValue(double target, AnimatedValueOptions? options = null)
    {
        var config = options ?? AnimatedValueOptions.Default;
        var (value, set) = UseState(target);
        var latest = UseRef(target);
        var immediate = config.TimeConstant <= TimeSpan.Zero || !double.IsFinite(target) || !double.IsFinite(value) ||
            config.RespectReducedMotion && !SystemParameters.ClientAreaAnimation;
        UseEffect(() =>
        {
            if (immediate)
            {
                latest.Current = target;
                set(target);
                return null;
            }
            if (latest.Current.Equals(target)) return null;
            var tolerance = double.IsFinite(config.Tolerance) && config.Tolerance > 0 ? config.Tolerance : 0.5;
            var tau = Math.Min(config.TimeConstant.TotalSeconds, 10);
            var last = Stopwatch.GetTimestamp();
            void Frame(object? sender, EventArgs args)
            {
                var now = Stopwatch.GetTimestamp();
                var next = target + (latest.Current - target) * Math.Exp(-Stopwatch.GetElapsedTime(last, now).TotalSeconds / tau);
                last = now;
                if (Math.Abs(target - next) <= tolerance)
                {
                    next = target;
                    CompositionTarget.Rendering -= Frame;
                }
                latest.Current = next;
                set(next);
            }
            CompositionTarget.Rendering += Frame;
            return () => CompositionTarget.Rendering -= Frame;
        }, target, config, immediate);
        return immediate ? target : value;
    }
}

public abstract partial class Component
{
    protected bool UseBreakpoint(double minWidth) => Hooks.UseBreakpoint(minWidth);
    protected bool UseBreakpoint(Window window, double minWidth) => Hooks.UseBreakpoint(window, minWidth);
    protected uint UseDpi() => Hooks.UseDpi();
    protected ColorScheme UseColorScheme() => Hooks.UseColorScheme();
    protected void UseClosingGuard(Func<bool> canClose) => Hooks.UseClosingGuard(canClose);
    protected ReactorWindow UseOpenWindow(WindowKey key, WindowSpec spec, Func<Component> factory) =>
        Hooks.UseOpenWindow(key, spec, factory);
    protected void UseSystemBackButton<TRoute>(NavigationHandle<TRoute> nav, Window window) where TRoute : notnull =>
        Hooks.UseSystemBackButton(nav, window);
    protected (ElementRef Ref, Action RequestFocus) UseElementFocus(FocusState state = FocusState.Programmatic) =>
        Hooks.UseElementFocus(state);
    protected double UseAnimatedValue(double target, AnimatedValueOptions? options = null) =>
        Hooks.UseAnimatedValue(target, options);
}
