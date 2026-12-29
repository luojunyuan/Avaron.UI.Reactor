using System.Windows;
using Avaron.UI.Reactor.Hosting.Persistence;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Hosting.Devtools;
using NativeState = System.Windows.WindowState;
using NativeStyle = System.Windows.WindowStyle;

namespace Avaron.UI.Reactor.Hosting;

public sealed partial class ReactorWindow : IDisposable
{
    private bool _closed;
    private bool _specApplied;
    private bool _closing;
    private bool _adjusting;
    private double? _aspect;

    internal ReactorWindow(WindowSpec spec)
    {
        spec.Validate();
        Spec = spec;
        NativeWindow = new Window();
        AppWindow = new AppWindow(this);
        NativeWindow.SourceInitialized += (_, _) => InitializePlatformWindow();
        TaskbarItem = new(NativeWindow);
        Host = new ReactorHost(NativeWindow) { OwningWindow = this };
        Update(spec);
        NativeWindow.Activated += (_, _) => Activated?.Invoke(this, EventArgs.Empty);
        NativeWindow.Deactivated += (_, _) => Deactivated?.Invoke(this, EventArgs.Empty);
        NativeWindow.LocationChanged += (_, _) => PositionChanged?.Invoke(this, new(Position));
        NativeWindow.StateChanged += (_, _) =>
        {
            if (NativeWindow.WindowState != NativeState.Minimized)
                _lastNonMinimizedState = NativeWindow.WindowState;
            StateChanged?.Invoke(this, State);
        };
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
                    var clientWidth = Spec.AspectRatioBasis == AspectRatioBasis.Client ? e.NewSize.Width - Host.ActualWidth : 0;
                    var clientHeight = Spec.AspectRatioBasis == AspectRatioBasis.Client ? e.NewSize.Height - Host.ActualHeight : 0;
                    if (e.WidthChanged) NativeWindow.Height = Math.Max(1, (e.NewSize.Width - clientWidth) / ratio + clientHeight);
                    else NativeWindow.Width = Math.Max(1, (e.NewSize.Height - clientHeight) * ratio + clientWidth);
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
            if (!e.Cancel) CapturePlacement();
        };
        NativeWindow.Closed += (_, _) =>
        {
            _closed = true;
            SaveCapturedPlacement();
            ClosePlatformWindow();
            TaskbarItem.Close();
            ReactorApp.Remove(this);
            Closed?.Invoke(this, EventArgs.Empty);
        };
    }

    public WindowSpec Spec { get; private set; }
    public Window NativeWindow { get; }
    public AppWindow AppWindow { get; }
    public ReactorHost Host { get; }
    public TaskbarItem TaskbarItem { get; }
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

    public void Activate() { if (!Spec.NoActivate) NativeWindow.Activate(); }
    public void Show()
    {
        if (!_placementInitialized) ApplyInitialPlacement();
        NativeWindow.Show();
    }

    internal void Open()
    {
        if (Spec.Embed is not { InitialVisibility: false }) Show();
        else new System.Windows.Interop.WindowInteropHelper(NativeWindow).EnsureHandle();
    }
    public void Hide() => NativeWindow.Hide();
    public void Close()
    {
        if (_closed || _closing) return;
        _closing = true;
        try { NativeWindow.Close(); }
        finally { _closing = false; }
    }
    public void Dispose() => Close();

    internal void CloseFailedOpen()
    {
        Closing = null;
        Close();
    }
    public void SetSize(double width, double height) => (NativeWindow.Width, NativeWindow.Height) = (width, height);
    public void SetPosition(double x, double y) => (NativeWindow.Left, NativeWindow.Top) = (x, y);
    public void SetOpacity(double opacity) => Update(Spec with { Opacity = opacity });
    public void SetNoActivate(bool noActivate) => Update(Spec with { NoActivate = noActivate });
    public void SetIgnorePointerInput(bool ignore) => Update(Spec with { IgnorePointerInput = ignore });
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
        if (Spec.Embed != next.Embed) throw new ArgumentException("A live window cannot change its embedding configuration.");
        NativeWindow.Dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(_closed, this);
        if (_specApplied && Spec == next) return;
        var window = NativeWindow;
        if (next.Owner?.NativeWindow != window.Owner) window.Owner = next.Owner?.NativeWindow;
        window.Title = next.Title;
        window.ShowInTaskbar = next.Embed is null && (next.ShowInTaskbarExplicit ? next.ShowInTaskbar : next.Style != WindowStyle.ToolWindow);
        window.ShowActivated = next.ActivateOnOpen && !next.NoActivate;
        window.Icon = next.Icon?.Image;
        window.Opacity = next.Opacity;
        window.IsHitTestVisible = !next.IgnorePointerInput;
        SetAspectRatio(next.AspectRatio);
        window.MinWidth = next.MinWidth ?? 0;
        window.MinHeight = next.MinHeight ?? 0;
        window.MaxWidth = next.MaxWidth ?? double.PositiveInfinity;
        window.MaxHeight = next.MaxHeight ?? double.PositiveInfinity;
        if ((!_specApplied || Spec.Width != next.Width) && next.Width is { } width) window.Width = width;
        if ((!_specApplied || Spec.Height != next.Height) && next.Height is { } height) window.Height = height;
        window.SizeToContent = (SizeToContent)next.SizeToContent;
        if (_placementInitialized && Spec.ManualPosition != next.ManualPosition && next.ManualPosition is { } p)
            SetPosition(p.X, p.Y);
        var full = next.Presenter == PresenterKind.FullScreen;
        window.Topmost = next.Level != WindowLevel.Normal || next.Presenter == PresenterKind.CompactOverlay;
        window.WindowStyle = full || next.Style == WindowStyle.None ? NativeStyle.None
            : next.Style == WindowStyle.ToolWindow ? NativeStyle.ToolWindow : NativeStyle.SingleBorderWindow;
        window.ResizeMode = full || next.ResizeMode == WindowResizeMode.NoResize ? ResizeMode.NoResize
            : next.ResizeMode == WindowResizeMode.CanMinimize ? ResizeMode.CanMinimize : ResizeMode.CanResize;
        if (full) window.WindowState = NativeState.Maximized;
        else if (Spec.Presenter == PresenterKind.FullScreen) window.WindowState = NativeState.Normal;
        _specApplied = true;
        Host.RenderErrorHandler = next.RenderErrorHandler;
        Spec = next;
        ApplyWindowChrome();
        ApplyPlatformWindow();
    }
}

public static partial class ReactorApp
{
    private static readonly List<ReactorWindow> Open = [];
    private static readonly object StoreGate = new();
    private static IWindowPersistenceStore? _windowPersistenceStore;
    private static bool _storeLocked;
    private static ReactorApplication? _ownedApplication;
    private static ReactorWindow? _primaryWindow;
    private static int _shutdownPolicy;
    private static bool _starting;

    public static IWindowPersistenceStore? WindowPersistenceStore
    {
        get { lock (StoreGate) return _windowPersistenceStore; }
        set
        {
            lock (StoreGate)
            {
                if (_storeLocked) throw new InvalidOperationException("Set the persistence store before opening the first window.");
                _windowPersistenceStore = value;
            }
        }
    }

    internal static IWindowPersistenceStore ResolveWindowPersistenceStore()
    {
        lock (StoreGate)
            return _windowPersistenceStore ??= PackagedSettingsStore.IsAvailable()
                ? new PackagedSettingsStore()
                : new JsonFileStore();
    }
    private static IReadOnlyList<ReactorWindow> _windows = Array.Empty<ReactorWindow>();
    public static IReadOnlyList<ReactorWindow> Windows => Volatile.Read(ref _windows);
    public static ReactorWindow? PrimaryWindow => _primaryWindow;
    public static DispatcherQueue? UIDispatcher => Application.Current?.Dispatcher is { } d
        ? DispatcherQueue.For(d) : null;
    public static event EventHandler<ReactorWindow>? WindowOpened;
    public static event EventHandler<ReactorWindow>? WindowClosed;
    public static ShutdownPolicy ShutdownPolicy
    {
        get => (ShutdownPolicy)Volatile.Read(ref _shutdownPolicy);
        set => Volatile.Write(ref _shutdownPolicy, (int)value);
    }
    public static ReactorWindow? FindWindow(WindowKey key) => Windows.FirstOrDefault(w => w.Key == key);
    /// <summary>True when a registered developer tools host handles startup.</summary>
    public static bool DevtoolsEnabled { get; private set; }

    public static ReactorWindow OpenWindow(WindowSpec spec, Func<Component> root, Action<ReactorHost>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        return OpenCore(spec, host => host.Mount(root()), configure);
    }
    public static ReactorWindow OpenWindow(WindowSpec spec, Func<RenderContext, Element> render, Action<ReactorHost>? configure = null) =>
        OpenCore(spec, host => host.Mount(render), configure);

    private static ReactorWindow OpenCore(WindowSpec spec, Action<ReactorHost> mount, Action<ReactorHost>? configure)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Application.Current?.Dispatcher.VerifyAccess();
        spec.Validate();
        lock (StoreGate) _storeLocked = true;
        if (spec.Key is { } key && FindWindow(key) is { } existing)
        {
            existing.Update(spec);
            existing.Open();
            if (spec.ActivateOnOpen && !spec.NoActivate) existing.Activate();
            return existing;
        }

        var window = new ReactorWindow(spec);
        Open.Add(window);
        PublishWindows();
        if (_primaryWindow is null) _primaryWindow = window;
        try
        {
            configure?.Invoke(window.Host);
            mount(window.Host);
            window.Open();
            WindowOpened?.Invoke(null, window);
            return window;
        }
        catch
        {
            Open.Remove(window);
            PublishWindows();
            if (_primaryWindow == window) _primaryWindow = null;
            window.CloseFailedOpen();
            throw;
        }
    }

    private static void PublishWindows() => Volatile.Write(ref _windows, Array.AsReadOnly(Open.ToArray()));

    internal static void Remove(ReactorWindow window)
    {
        if (!Open.Remove(window)) return;
        PublishWindows();
        var primary = _primaryWindow == window;
        if (primary) _primaryWindow = null;
        try { WindowClosed?.Invoke(null, window); }
        finally { EvaluateShutdown(primary); }
    }
    public static void Exit(int exitCode = 0)
    {
        if (Application.Current is not { } application) return;
        if (application.Dispatcher.CheckAccess()) application.Shutdown(exitCode);
        else application.Dispatcher.InvokeAsync(() => application.Shutdown(exitCode));
    }

    private static void EvaluateShutdown(bool primaryClosed = false)
    {
        if (_starting || _ownedApplication is not { } application || application.Dispatcher.HasShutdownStarted) return;
        if (ShutdownPolicy == ShutdownPolicy.OnPrimaryWindowClosed && primaryClosed ||
            ShutdownPolicy == ShutdownPolicy.OnLastSurfaceClosed && Open.Count == 0 && TrayIcons.Count == 0)
            application.Shutdown();
    }

    public static void Run<TRoot>(string title = "Reactor App", double? width = null, double? height = null,
        bool fullScreen = false, WindowIcon? icon = null, Action<ReactorHost>? configure = null)
        where TRoot : Component, new()
    {
        var spec = Spec(title, width, height, fullScreen, icon);
        if (TryRunDevtools(title, width, height, fullScreen, configure,
            typeof(TRoot), static () => new TRoot(), null)) return;
        RunCore(() => OpenWindow(spec, static () => new TRoot(), configure));
    }

    public static void Run<TRoot>(WindowSpec spec, Action<ReactorHost>? configure = null) where TRoot : Component, new()
    {
        if (TryRunDevtools(spec.Title, spec.Width, spec.Height,
            spec.Presenter == PresenterKind.FullScreen, configure,
            typeof(TRoot), static () => new TRoot(), null)) return;
        RunCore(() => OpenWindow(spec, static () => new TRoot(), configure));
    }

    public static void Run(string title, Func<RenderContext, Element> rootRender, double? width = null, double? height = null,
        bool fullScreen = false, WindowIcon? icon = null, Action<ReactorHost>? configure = null) =>
        RunCoreOrDevtools(Spec(title, width, height, fullScreen, icon), rootRender, configure);

    public static void Run(WindowSpec spec, Func<RenderContext, Element> rootRender, Action<ReactorHost>? configure = null) =>
        RunCoreOrDevtools(spec, rootRender, configure);

    private static WindowSpec Spec(string title, double? width, double? height, bool full, WindowIcon? icon) =>
        new() { Title = title, Width = width, Height = height, Icon = icon,
            Presenter = full ? PresenterKind.FullScreen : PresenterKind.Overlapped };

    private static void RunCoreOrDevtools(WindowSpec spec, Func<RenderContext, Element> rootRender,
        Action<ReactorHost>? configure)
    {
        ArgumentNullException.ThrowIfNull(rootRender);
        if (TryRunDevtools(spec.Title, spec.Width, spec.Height,
            spec.Presenter == PresenterKind.FullScreen, configure, null, null, rootRender)) return;
        RunCore(() => OpenWindow(spec, rootRender, configure));
    }

    private static void RunCore(Func<ReactorWindow> create) => Run(_ => create());

    public static void Run(Action<ReactorAppContext> startup)
    {
        ArgumentNullException.ThrowIfNull(startup);
        if (Application.Current is not null)
            throw new InvalidOperationException("Use OpenWindow in an existing WPF application.");

        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            RunApplication(startup);
            return;
        }

        System.Runtime.ExceptionServices.ExceptionDispatchInfo? startupError = null;
        var dispatcherThread = new Thread(() =>
        {
            try { RunApplication(startup); }
            catch (Exception exception)
            {
                startupError = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception);
            }
        });
        dispatcherThread.SetApartmentState(ApartmentState.STA);
        dispatcherThread.Start();
        dispatcherThread.Join();
        startupError?.Throw();
    }

    private static void RunApplication(Action<ReactorAppContext> startup)
    {
        var application = new ReactorApplication { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        _ownedApplication = application;
        void TrayClosed(object? sender, ReactorTrayIcon icon) => EvaluateShutdown();
        TrayIconClosed += TrayClosed;
        application.Startup += (_, args) =>
        {
            _starting = true;
            try { startup(new ReactorAppContext(LaunchActivation.FromCommandLine(args.Args))); }
            finally { _starting = false; }
            if (ShutdownPolicy != ShutdownPolicy.Explicit && Open.Count == 0 && TrayIcons.Count == 0)
                application.Shutdown();
        };

        try { Environment.ExitCode = application.Run(); }
        finally
        {
            _ownedApplication = null;
            TrayIconClosed -= TrayClosed;
            foreach (var icon in TrayIcons.ToArray()) icon.Dispose();
        }
    }
}
