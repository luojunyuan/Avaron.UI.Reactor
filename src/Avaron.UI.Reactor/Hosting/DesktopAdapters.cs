using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace Avaron.UI.Reactor.Hosting;

/// <summary>Queues work on the owning WPF thread without blocking the caller.</summary>
public sealed class DispatcherQueue
{
    private static readonly ConditionalWeakTable<Dispatcher, DispatcherQueue> Queues = new();
    private DispatcherQueue(Dispatcher dispatcher) => Native = dispatcher;
    internal static DispatcherQueue For(Dispatcher dispatcher) => Queues.GetValue(dispatcher, d => new(d));
    public Dispatcher Native { get; }
    public bool HasThreadAccess => Native.CheckAccess();
    public bool CheckAccess() => Native.CheckAccess();
    public void VerifyAccess() => Native.VerifyAccess();
    public DispatcherOperation InvokeAsync(Action callback) => Native.InvokeAsync(callback);
    public bool TryEnqueue(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (Native.HasShutdownStarted || Native.HasShutdownFinished) return false;
        return Native.InvokeAsync(callback).Status != DispatcherOperationStatus.Aborted;
    }
}

/// <summary>WPF window operations in physical pixels on the current monitor.</summary>
public sealed class AppWindow
{
    private readonly ReactorWindow _owner;
    internal AppWindow(ReactorWindow owner) => _owner = owner;
    public System.Windows.Window Native => _owner.NativeWindow;
    public string Title { get => Native.Title; set => Native.Title = value; }
    public bool IsVisible => _owner.IsVisible;
    public (int Width, int Height) Size => (Pixels(Native.ActualWidth), Pixels(Native.ActualHeight));
    public (int X, int Y) Position => (Pixels(Native.Left), Pixels(Native.Top));
    private int Pixels(double dip) => double.IsFinite(dip) ? checked((int)Math.Round(dip * _owner.DipScale)) : 0;
    public void Resize((int Width, int Height) size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size.Width);
        ArgumentOutOfRangeException.ThrowIfNegative(size.Height);
        _owner.SetSize(size.Width / _owner.DipScale, size.Height / _owner.DipScale);
    }
    public void Move((int X, int Y) position) =>
        _owner.SetPosition(position.X / _owner.DipScale, position.Y / _owner.DipScale);
    public void Show() => _owner.Show();
    public void Hide() => _owner.Hide();
    public void Destroy() => _owner.Close();
}
