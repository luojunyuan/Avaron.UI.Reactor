using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NativeState = System.Windows.WindowState;
using NativeStyle = System.Windows.WindowStyle;

namespace Avaron.UI.Reactor.Hosting;

public sealed partial class ReactorWindow : IDisposable
{
    private bool _closed;
    private bool _closing;
    private bool _adjusting;
    private double? _aspect;

    internal ReactorWindow(WindowSpec spec)
    {
        spec.Validate();
        Spec = spec;
        NativeWindow = new Window();
        NativeWindow.SourceInitialized += (_, _) => WatchZOrder();
        Host = new ReactorHost(NativeWindow) { OwningWindow = this };
        Update(spec);
        NativeWindow.Activated += (_, _) => Activated?.Invoke(this, EventArgs.Empty);
        NativeWindow.Deactivated += (_, _) => Deactivated?.Invoke(this, EventArgs.Empty);
        NativeWindow.LocationChanged += (_, _) => PositionChanged?.Invoke(this, new(Position));
        NativeWindow.StateChanged += (_, _) => StateChanged?.Invoke(this, State);
        NativeWindow.DpiChanged += (_, _) => DpiChanged?.Invoke(this, Dpi);
        NativeWindow.MouseLeftButtonDown += (_, e) =>
        {
            if (Spec.IsMovableByBackground && !e.Handled) BeginDragMove();
        };
        NativeWindow.SizeChanged += (_, e) =>
        {
            if (!_adjusting && _aspect is double ratio && NativeWindow.WindowState == NativeState.Normal)
            {
                _adjusting = true;
                try
                {
                    if (e.WidthChanged) NativeWindow.Height = e.NewSize.Width / ratio;
                    else NativeWindow.Width = e.NewSize.Height * ratio;
                }
                finally { _adjusting = false; }
            }
            SizeChanged?.Invoke(this, new((e.NewSize.Width, e.NewSize.Height), e));
        };
        NativeWindow.Closing += (_, e) =>
        {
            var args = new WindowClosingEventArgs(_closing ? WindowCloseReason.AppClosed : WindowCloseReason.UserClosed);
            Closing?.Invoke(this, args);
            e.Cancel |= args.Cancel;
        };
        NativeWindow.Closed += (_, _) =>
        {
            _closed = true;
            ReactorApp.Remove(this);
            Closed?.Invoke(this, EventArgs.Empty);
        };
    }

    public WindowSpec Spec { get; private set; }
    public Window NativeWindow { get; }
    public ReactorHost Host { get; }
    public WindowKey? Key => Spec.Key;
    public WindowPersistedScope PersistedScope => Host.WindowScope;
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public (double X, double Y) Position => (NativeWindow.Left, NativeWindow.Top);
    public WindowState State => NativeWindow.WindowState switch
    {
        NativeState.Minimized => WindowState.Minimized,
        _ when Spec.Presenter == PresenterKind.FullScreen => WindowState.FullScreen,
        _ when Spec.Presenter == PresenterKind.CompactOverlay => WindowState.CompactOverlay,
        NativeState.Maximized => WindowState.Maximized,
        _ => WindowState.Normal
    };
    public bool IsActive => NativeWindow.IsActive;
    public bool IsVisible => NativeWindow.IsVisible;
    public double DipScale => VisualTreeHelper.GetDpi(NativeWindow).DpiScaleX;
    public uint Dpi => (uint)Math.Round(96 * DipScale);

    public event EventHandler? Activated;
    public event EventHandler? Deactivated;
    public event EventHandler? Closed;
    public event EventHandler<WindowClosingEventArgs>? Closing;
    public event EventHandler<WindowDipPositionChangedEventArgs>? PositionChanged;
    public event EventHandler<WindowDipSizeChangedEventArgs>? SizeChanged;
    public event EventHandler<WindowState>? StateChanged;
    public event EventHandler<uint>? DpiChanged;

    public void Activate() => NativeWindow.Activate();
    public void Show() => NativeWindow.Show();
    public void Hide() => NativeWindow.Hide();
    public void Close()
    {
        if (_closed || _closing) return;
        _closing = true;
        try { NativeWindow.Close(); }
        finally { _closing = false; }
    }
    public void Dispose() => Close();
    public void SetSize(double width, double height) => (NativeWindow.Width, NativeWindow.Height) = (width, height);
    public void SetPosition(double x, double y) => (NativeWindow.Left, NativeWindow.Top) = (x, y);
    public void SetOpacity(double opacity) => NativeWindow.Opacity = opacity;
    public void SetNoActivate(bool noActivate) => NativeWindow.ShowActivated = !noActivate;
    public void SetIgnorePointerInput(bool ignore) => NativeWindow.IsHitTestVisible = !ignore;
    public void SetAspectRatio(double? ratio)
    {
        if (ratio is double r && (!double.IsFinite(r) || r <= 0)) throw new ArgumentOutOfRangeException(nameof(ratio));
        _aspect = ratio;
    }
    public void BeginDragMove()
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed) NativeWindow.DragMove();
    }
    public void CenterOnScreen()
    {
        var area = SystemParameters.WorkArea;
        SetPosition(area.X + (area.Width - NativeWindow.ActualWidth) / 2,
            area.Y + (area.Height - NativeWindow.ActualHeight) / 2);
    }
    public void Mount(Component root) => Host.Mount(root);
    public void Mount(Func<RenderContext, Element> render) => Host.Mount(render);

    public void Update(WindowSpec next)
    {
        next.Validate();
        if (Spec.Key != next.Key) throw new ArgumentException("A live window cannot change its key.");
        var window = NativeWindow;
        if (next.Owner?.NativeWindow != window.Owner) window.Owner = next.Owner?.NativeWindow;
        window.Title = next.Title;
        window.ShowInTaskbar = next.ShowInTaskbar;
        window.ShowActivated = next.ActivateOnOpen && !next.NoActivate;
        window.Icon = next.Icon?.Image;
        window.Opacity = next.Opacity;
        SetIgnorePointerInput(next.IgnorePointerInput);
        SetAspectRatio(next.AspectRatio);
        window.MinWidth = next.MinWidth ?? 0;
        window.MinHeight = next.MinHeight ?? 0;
        window.MaxWidth = next.MaxWidth ?? double.PositiveInfinity;
        window.MaxHeight = next.MaxHeight ?? double.PositiveInfinity;
        if (next.Width.HasValue) window.Width = next.Width.Value;
        if (next.Height.HasValue) window.Height = next.Height.Value;
        window.SizeToContent = (SizeToContent)next.SizeToContent;
        window.WindowStartupLocation = next.StartPosition switch
        {
            WindowStartPosition.CenterOnCurrent or WindowStartPosition.CenterOnPrimary => WindowStartupLocation.CenterScreen,
            WindowStartPosition.CenterOnOwner => WindowStartupLocation.CenterOwner,
            _ => WindowStartupLocation.Manual
        };
        if (next.ManualPosition is { } p) SetPosition(p.X, p.Y);
        var full = next.Presenter == PresenterKind.FullScreen;
        window.Topmost = next.Level != WindowLevel.Normal || next.Presenter == PresenterKind.CompactOverlay;
        window.WindowStyle = full || next.Style == WindowStyle.None ? NativeStyle.None
            : next.Style == WindowStyle.ToolWindow ? NativeStyle.ToolWindow : NativeStyle.SingleBorderWindow;
        window.ResizeMode = full || next.ResizeMode == WindowResizeMode.NoResize ? ResizeMode.NoResize
            : next.ResizeMode == WindowResizeMode.CanMinimize ? ResizeMode.CanMinimize : ResizeMode.CanResize;
        if (full) window.WindowState = NativeState.Maximized;
        else if (Spec.Presenter == PresenterKind.FullScreen) window.WindowState = NativeState.Normal;
        Spec = next;
    }
}

public static partial class ReactorApp
{
    private static readonly List<ReactorWindow> Open = [];
    public static IReadOnlyList<ReactorWindow> Windows { get; } = Open.AsReadOnly();
    public static ReactorWindow? PrimaryWindow => Open.FirstOrDefault();
    public static Dispatcher? UIDispatcher => Application.Current?.Dispatcher;
    public static event EventHandler<ReactorWindow>? WindowOpened;
    public static event EventHandler<ReactorWindow>? WindowClosed;
    public static ShutdownPolicy ShutdownPolicy { get; set; } = ShutdownPolicy.OnLastSurfaceClosed;
    public static ReactorWindow? FindWindow(WindowKey key) => Open.FirstOrDefault(w => w.Key == key);

    public static ReactorWindow OpenWindow(WindowSpec spec, Func<Component> root, Action<ReactorHost>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        return OpenCore(spec, host => host.Mount(root()), configure);
    }
    public static ReactorWindow OpenWindow(WindowSpec spec, Func<RenderContext, Element> render, Action<ReactorHost>? configure = null) =>
        OpenCore(spec, host => host.Mount(render), configure);

    private static ReactorWindow OpenCore(WindowSpec spec, Action<ReactorHost> mount, Action<ReactorHost>? configure)
    {
        Application.Current?.Dispatcher.VerifyAccess();
        if (spec.Key is { } key && FindWindow(key) is { } existing)
        {
            existing.Update(spec);
            existing.Show();
            if (spec.ActivateOnOpen && !spec.NoActivate) existing.Activate();
            return existing;
        }

        var window = new ReactorWindow(spec);
        Open.Add(window);
        try
        {
            configure?.Invoke(window.Host);
            mount(window.Host);
            window.Show();
            WindowOpened?.Invoke(null, window);
            return window;
        }
        catch
        {
            window.Dispose();
            throw;
        }
    }

    internal static void Remove(ReactorWindow window)
    {
        if (Open.Remove(window)) WindowClosed?.Invoke(null, window);
    }
    public static void Exit(int exitCode = 0) => Application.Current?.Shutdown(exitCode);

    public static void Run<TRoot>(string title = "Reactor App", double? width = null, double? height = null,
        bool fullScreen = false, WindowIcon? icon = null, Action<ReactorHost>? configure = null)
        where TRoot : Component, new() => Run<TRoot>(Spec(title, width, height, fullScreen, icon), configure);

    public static void Run<TRoot>(WindowSpec spec, Action<ReactorHost>? configure = null) where TRoot : Component, new() =>
        RunCore(() => OpenWindow(spec, static () => new TRoot(), configure));

    public static void Run(string title, Func<RenderContext, Element> rootRender, double? width = null, double? height = null,
        bool fullScreen = false, WindowIcon? icon = null, Action<ReactorHost>? configure = null) =>
        Run(Spec(title, width, height, fullScreen, icon), rootRender, configure);

    public static void Run(WindowSpec spec, Func<RenderContext, Element> rootRender, Action<ReactorHost>? configure = null) =>
        RunCore(() => OpenWindow(spec, rootRender, configure));

    private static WindowSpec Spec(string title, double? width, double? height, bool full, WindowIcon? icon) =>
        new() { Title = title, Width = width, Height = height, Icon = icon,
            Presenter = full ? PresenterKind.FullScreen : PresenterKind.Overlapped };

    private static void RunCore(Func<ReactorWindow> create)
    {
        if (Application.Current is not null)
            throw new InvalidOperationException("Use OpenWindow in an existing WPF application.");
        var app = new Application
        {
            ShutdownMode = ShutdownPolicy switch
            {
                ShutdownPolicy.OnPrimaryWindowClosed => ShutdownMode.OnMainWindowClose,
                ShutdownPolicy.Explicit => ShutdownMode.OnExplicitShutdown,
                _ => ShutdownMode.OnLastWindowClose
            }
        };
        app.Startup += (_, _) => app.MainWindow = create().NativeWindow;
        Environment.ExitCode = app.Run();
    }
}
