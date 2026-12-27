using System.Windows;
using Avaron.UI.Reactor.Hosting;
using WindowState = Avaron.UI.Reactor.Hosting.WindowState;

namespace Avaron.UI.Reactor;

public sealed partial class RenderContext
{
    public ReactorWindow UseWindow() => Owner?.OwningWindow ??
        throw new InvalidOperationException("UseWindow requires a ReactorApp window. Use UseWindowSize(window) in embedded WPF content.");

    public (double Width, double Height) UseWindowSize() => UseWindowSize(UseWindow().NativeWindow);
    public (double Width, double Height) UseWindowSize(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return UseExternalStore<(double, double)>(notify =>
        {
            void Resize(object sender, SizeChangedEventArgs args) => notify();
            window.SizeChanged += Resize;
            return () => window.SizeChanged -= Resize;
        }, () => (window.ActualWidth, window.ActualHeight));
    }

    public (double X, double Y) UseWindowPosition()
    {
        var window = UseWindow();
        return UseExternalStore<(double, double)>(notify =>
        {
            void Move(object? sender, WindowDipPositionChangedEventArgs args) => notify();
            window.PositionChanged += Move;
            return () => window.PositionChanged -= Move;
        }, () => window.Position);
    }
    public WindowState UseWindowState()
    {
        var window = UseWindow();
        return UseExternalStore(notify =>
        {
            void Update(object? sender, WindowState args) => notify();
            window.StateChanged += Update;
            return () => window.StateChanged -= Update;
        }, () => window.State);
    }
    public bool UseIsActive()
    {
        var window = UseWindow();
        return UseExternalStore(notify =>
        {
            void Update(object? sender, EventArgs args) => notify();
            window.Activated += Update;
            window.Deactivated += Update;
            return () =>
            {
                window.Activated -= Update;
                window.Deactivated -= Update;
            };
        }, () => window.IsActive);
    }

    public void UseWindowAspectRatio(double? widthOverHeight)
    {
        var window = UseWindow();
        UseEffect(() =>
        {
            window.SetAspectRatio(widthOverHeight);
            return () => window.SetAspectRatio(window.Spec.AspectRatio);
        }, window, widthOverHeight);
    }
    public Action UseWindowDragMove() => UseWindow().BeginDragMove;
    public bool UseHighContrast() => UseSystemSetting(() => SystemParameters.HighContrast);
    public bool UseReducedMotion() => UseSystemSetting(() => !SystemParameters.ClientAreaAnimation);
    public bool UseIsDarkTheme() => UseSystemSetting(() => ThemeSettings.IsDark);
    public string UseHighContrastScheme() => UseSystemSetting(() => SystemParameters.HighContrast
        ? Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Accessibility\HighContrast",
            "High Contrast Scheme", "") as string ?? "" : "");
    private T UseSystemSetting<T>(Func<T> read) => UseExternalStore(notify =>
    {
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs args) => notify();
        SystemParameters.StaticPropertyChanged += Changed;
        return () => SystemParameters.StaticPropertyChanged -= Changed;
    }, read);
}

public abstract partial class Component
{
    protected ReactorWindow UseWindow() => Hooks.UseWindow();
    protected (double Width, double Height) UseWindowSize() => Hooks.UseWindowSize();
    protected (double Width, double Height) UseWindowSize(Window window) => Hooks.UseWindowSize(window);
    protected (double X, double Y) UseWindowPosition() => Hooks.UseWindowPosition();
    protected WindowState UseWindowState() => Hooks.UseWindowState();
    protected bool UseIsActive() => Hooks.UseIsActive();
    protected void UseWindowAspectRatio(double? widthOverHeight) => Hooks.UseWindowAspectRatio(widthOverHeight);
    protected Action UseWindowDragMove() => Hooks.UseWindowDragMove();
    protected bool UseHighContrast() => Hooks.UseHighContrast();
    protected bool UseReducedMotion() => Hooks.UseReducedMotion();
    protected bool UseIsDarkTheme() => Hooks.UseIsDarkTheme();
    protected string UseHighContrastScheme() => Hooks.UseHighContrastScheme();
}
