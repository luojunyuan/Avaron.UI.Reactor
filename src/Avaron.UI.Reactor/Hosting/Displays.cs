using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Avaron.UI.Reactor.Hosting;
using Microsoft.Win32;

namespace Avaron.UI.Reactor.Hosting
{
    public sealed record DisplayInfo
    {
        public required string Id { get; init; }
        public bool IsPrimary { get; init; }
        public Rect BoundsDip { get; init; }
        public Rect WorkAreaDip { get; init; }
        public uint Dpi { get; init; }
    }

    public static class ReactorDisplay
    {
        private static IReadOnlyList<DisplayInfo>? _displays;
        public static event EventHandler? DisplayLayoutChanged;
        static ReactorDisplay()
        {
            SystemEvents.DisplaySettingsChanged += (_, _) =>
            {
                void Invalidate()
                {
                    _displays = null;
                    DisplayLayoutChanged?.Invoke(null, EventArgs.Empty);
                }
                if (ReactorApp.UIDispatcher is { } dispatcher) dispatcher.InvokeAsync(Invalidate);
                else Invalidate();
            };
        }
        public static IReadOnlyList<DisplayInfo> Displays => _displays ??= Enumerate();
        public static DisplayInfo Primary => Displays.FirstOrDefault(d => d.IsPrimary) ?? Displays[0];
        public static DisplayInfo NearestTo(double dipX, double dipY) => Displays.MinBy(d =>
        {
            var rect = d.BoundsDip;
            double dx = Math.Clamp(dipX, rect.Left, rect.Right) - dipX;
            double dy = Math.Clamp(dipY, rect.Top, rect.Bottom) - dipY;
            return dx * dx + dy * dy;
        })!;

        private static IReadOnlyList<DisplayInfo> Enumerate()
        {
            var result = new List<DisplayInfo>();
            EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
            {
                var data = new Monitor { Size = Marshal.SizeOf<Monitor>() };
                if (!GetMonitorInfo(monitor, ref data)) return true;
                uint dpi = 96;
                if (OperatingSystem.IsWindowsVersionAtLeast(6, 3) && GetDpiForMonitor(monitor, 0, out dpi, out _) != 0)
                    dpi = 96;
                result.Add(new DisplayInfo { Id = data.Name, Dpi = dpi, IsPrimary = (data.Flags & 1) != 0,
                    BoundsDip = data.Bounds.ToDip(dpi), WorkAreaDip = data.Work.ToDip(dpi) });
                return true;
            }, 0);
            if (result.Count == 0) throw new InvalidOperationException("Windows did not report any displays.");
            return result.AsReadOnly();
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Pixels
        {
            public int Left, Top, Right, Bottom;
            public readonly Rect ToDip(uint dpi) =>
                new(Left * 96d / dpi, Top * 96d / dpi, (Right - Left) * 96d / dpi, (Bottom - Top) * 96d / dpi);
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Monitor
        {
            public int Size;
            public Pixels Bounds, Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        }
        private delegate bool Callback(nint monitor, nint context, nint bounds, nint data);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint hdc, nint clip, Callback callback, nint data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref Monitor data);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    }

    public sealed class WindowZOrderChangedEventArgs(bool isCovered, bool movedToTop) : EventArgs
    {
        public bool IsCovered { get; } = isCovered;
        public bool MovedToTop { get; } = movedToTop;
    }

    public sealed partial class ReactorWindow
    {
        public event EventHandler<WindowZOrderChangedEventArgs>? ZOrderChanged;
        internal bool IsCovered { get; private set; }
        private void WatchZOrder()
        {
            var source = (HwndSource)PresentationSource.FromVisual(NativeWindow);
            source.AddHook(WindowPositionChanged);
        }
        private nint WindowPositionChanged(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
        {
            const int WmWindowPosChanged = 0x47, WmActivate = 6;
            if (message != WmWindowPosChanged && message != WmActivate) return 0;
            var higher = GetWindow(hwnd, 3); // GW_HWNDPREV
            bool covered = false;
            while (higher != 0)
            {
                if (IsWindowVisible(higher) && !IsIconic(higher)) { covered = true; break; }
                higher = GetWindow(higher, 3);
            }
            if (IsCovered == covered) return 0;
            IsCovered = covered;
            ZOrderChanged?.Invoke(this, new(covered, !covered));
            return 0;
        }
        [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, int command);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    }
}

namespace Avaron.UI.Reactor
{
    public sealed partial class RenderContext
    {
        public IReadOnlyList<DisplayInfo> UseDisplays() => UseExternalStore(notify =>
        {
            void Changed(object? sender, EventArgs args) => notify();
            ReactorDisplay.DisplayLayoutChanged += Changed;
            return () => ReactorDisplay.DisplayLayoutChanged -= Changed;
        }, () => ReactorDisplay.Displays);

        public bool UseIsCovered()
        {
            var window = Owner?.OwningWindow;
            return UseExternalStore(notify =>
            {
                if (window == null) return static () => { };
                void Changed(object? sender, WindowZOrderChangedEventArgs args) => notify();
                window.ZOrderChanged += Changed;
                return () => window.ZOrderChanged -= Changed;
            }, () => window?.IsCovered ?? false);
        }
    }

    public abstract partial class Component
    {
        protected IReadOnlyList<DisplayInfo> UseDisplays() => Hooks.UseDisplays();
        protected bool UseIsCovered() => Hooks.UseIsCovered();
    }
}
