using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Avaron.UI.Reactor.Hosting;

namespace Avaron.UI.Reactor.Hosting
{
    public sealed record TrayIconSpec(WindowIcon Icon, string Tooltip, WindowKey? Key = null, bool IsVisible = true);

    public sealed class ReactorTrayIcon : IDisposable
    {
        private readonly HwndSource _source;
        private readonly uint _restart = RegisterWindowMessage("TaskbarCreated");
        private const int Callback = 0x8001;
        private Popup? _flyout;
        private bool _added;
        private bool _disposed;
        public TrayIconSpec Spec { get; private set; }
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public WindowKey? Key => Spec.Key;
        public string Tooltip { get => Spec.Tooltip; set => Update(Spec with { Tooltip = value }); }
        public WindowIcon Icon { get => Spec.Icon; set => Update(Spec with { Icon = value }); }
        public bool IsVisible { get => Spec.IsVisible; set => Update(Spec with { IsVisible = value }); }
        public event EventHandler? Click;
        public event EventHandler? DoubleClick;
        public event EventHandler? RightClick;

        internal ReactorTrayIcon(TrayIconSpec spec)
        {
            Spec = spec;
            _source = new HwndSource(new HwndSourceParameters("Avaron.UI.Reactor.Tray") { WindowStyle = 0 });
            _source.AddHook(ProcessMessage);
            try { Update(spec); }
            catch { _source.Dispose(); throw; }
            if (Application.Current != null) Application.Current.Exit += Exit;
        }

        private void Exit(object sender, ExitEventArgs e) => Close();

        public void Update(TrayIconSpec next)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(next.Icon);
            ArgumentNullException.ThrowIfNull(next.Tooltip);
            if (next.Key != Key) throw new ArgumentException("A tray icon cannot change its key.");
            if (next.IsVisible)
            {
                var data = CreateData(next);
                try
                {
                    if (!Shell_NotifyIcon(_added ? 1 : 0, ref data))
                        throw new InvalidOperationException("The Windows notification area is unavailable.");
                    _added = true;
                }
                finally { DestroyIcon(data.Icon); }
            }
            else RemoveIcon();
            Spec = next;
        }

        private NotifyData CreateData(TrayIconSpec spec)
        {
            using var stream = new MemoryStream();
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create((BitmapSource)spec.Icon.Image));
            png.Save(stream);
            nint icon = CreateIconFromResourceEx(stream.ToArray(), (uint)stream.Length, true, 0x30000, 0, 0, 0);
            if (icon == 0) throw new InvalidOperationException("Cannot create an HICON from the supplied image.");
            return new NotifyData
            {
                Size = Marshal.SizeOf<NotifyData>(), Window = _source.Handle, Id = 1, Flags = 7,
                CallbackMessage = Callback, Icon = icon,
                Tip = spec.Tooltip.Length > 127 ? spec.Tooltip[..127] : spec.Tooltip
            };
        }

        private void RemoveIcon()
        {
            if (!_added) return;
            var data = new NotifyData { Size = Marshal.SizeOf<NotifyData>(), Window = _source.Handle, Id = 1 };
            Shell_NotifyIcon(2, ref data);
            _added = false;
        }

        private nint ProcessMessage(nint hwnd, int msg, nint wparam, nint lparam, ref bool handled)
        {
            if (_disposed) return 0;
            if (msg == _restart && _added)
            {
                _added = false;
                try { Update(Spec); }
                catch (InvalidOperationException) { /* Explorer can still be starting. */ }
            }
            if (msg != Callback) return 0;
            switch ((int)lparam)
            {
                case 0x202: Click?.Invoke(this, EventArgs.Empty); break;
                case 0x203: DoubleClick?.Invoke(this, EventArgs.Empty); break;
                case 0x205: RightClick?.Invoke(this, EventArgs.Empty); break;
            }
            handled = true;
            return 0;
        }

        public void ShowFlyout(Element flyoutContent)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            HideFlyout();
            var host = new ReactorHost();
            try { host.Mount(_ => flyoutContent); }
            catch { host.Dispose(); throw; }
            var popup = _flyout = new Popup { Placement = PlacementMode.MousePoint, StaysOpen = false, Child = host };
            popup.Closed += (_, _) =>
            {
                host.Dispose();
                popup.Child = null;
                if (ReferenceEquals(_flyout, popup)) _flyout = null;
            };
            popup.IsOpen = true;
        }

        public void HideFlyout() { if (_flyout is { } popup) popup.IsOpen = false; }
        public void Close() => Dispose();
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (Application.Current != null) Application.Current.Exit -= Exit;
            HideFlyout();
            RemoveIcon();
            _source.Dispose();
            ReactorApp.Remove(this);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NotifyData
        {
            public int Size;
            public nint Window;
            public int Id, Flags, CallbackMessage;
            public nint Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string? Tip;
            public int State, StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string? Info;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string? Title;
            public uint InfoFlags;
            public Guid Guid;
            public nint BalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(int message, ref NotifyData data);
        [DllImport("user32.dll")] private static extern nint CreateIconFromResourceEx(byte[] bytes, uint size, bool icon, uint version, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string message);
    }

    public static partial class ReactorApp
    {
        private static readonly List<ReactorTrayIcon> Icons = [];
        public static IReadOnlyList<ReactorTrayIcon> TrayIcons { get; } = Icons.AsReadOnly();
        public static event EventHandler<ReactorTrayIcon>? TrayIconOpened;
        public static event EventHandler<ReactorTrayIcon>? TrayIconClosed;
        public static ReactorTrayIcon? FindTrayIcon(WindowKey key) => Icons.FirstOrDefault(i => i.Key == key);
        public static ReactorTrayIcon OpenTrayIcon(TrayIconSpec spec)
        {
            UIDispatcher?.VerifyAccess();
            if (spec.Key is { } key && FindTrayIcon(key) is { } existing)
            {
                existing.Update(spec);
                return existing;
            }
            var icon = new ReactorTrayIcon(spec);
            Icons.Add(icon);
            TrayIconOpened?.Invoke(null, icon);
            return icon;
        }
        internal static void Remove(ReactorTrayIcon icon)
        {
            if (Icons.Remove(icon)) TrayIconClosed?.Invoke(null, icon);
        }
    }
}

namespace Avaron.UI.Reactor
{
    public sealed partial class RenderContext
    {
        public ReactorTrayIcon? UseTrayIcon(TrayIconSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            var icon = UseMemo(() =>
            {
                if (ReactorApp.UIDispatcher == null) return null;
                try { return ReactorApp.OpenTrayIcon(spec); }
                catch (InvalidOperationException) { return null; }
            }, spec.Key);
            UseEffect(() => () => icon?.Close(), icon);
            UseEffect(() => { if (icon != null && icon.Spec != spec) icon.Update(spec); }, icon, spec);
            return icon;
        }
    }

    public abstract partial class Component
    {
        protected ReactorTrayIcon? UseTrayIcon(TrayIconSpec spec) => Hooks.UseTrayIcon(spec);
    }
}
