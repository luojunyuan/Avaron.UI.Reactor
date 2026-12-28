using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Avaron.UI.Reactor.Hosting;

public sealed partial class ReactorWindow
{
    private Process? _embedProcess;

    private void InitializePlatformWindow()
    {
        WatchZOrder();
        ApplyPlatformWindow();
        if (Spec.Embed is not { } embed) return;

        var process = Process.GetProcessById(embed.HostPid);
        _embedProcess = process;
        process.Exited += OnEmbedHostExited;
        process.EnableRaisingEvents = true;
        var parent = process.MainWindowHandle;
        if (parent == 0) return;

        var handle = new WindowInteropHelper(NativeWindow).Handle;
        if (embed.Style == WindowEmbedStyle.Owner)
        {
            new WindowInteropHelper(NativeWindow).Owner = parent;
            return;
        }

        const int styleIndex = -16;
        const int child = 0x40000000;
        const int popup = unchecked((int)0x80000000);
        SetStyle(handle, styleIndex, GetStyle(handle, styleIndex) & ~popup | child);
        Marshal.SetLastPInvokeError(0);
        if (SetParent(handle, parent) == 0 && Marshal.GetLastPInvokeError() is int error && error != 0)
            throw new System.ComponentModel.Win32Exception(error, "Could not attach the Reactor window to the host.");
    }

    private void OnEmbedHostExited(object? sender, EventArgs args) => NativeWindow.Dispatcher.InvokeAsync(Close);

    private void ClosePlatformWindow()
    {
        if (_embedProcess is not { } process) return;
        process.Exited -= OnEmbedHostExited;
        process.Dispose();
        _embedProcess = null;
    }

    private void ApplyWindowChrome()
    {
        if (Spec.ExtendsContentIntoTitleBar != true && Spec.TitleBarHeight is null)
        {
            WindowChrome.SetWindowChrome(NativeWindow, null);
            return;
        }

        WindowChrome.SetWindowChrome(NativeWindow, new WindowChrome
        {
            CaptionHeight = Spec.TitleBarHeight switch
            {
                WindowTitleBarHeight.Tall => 48,
                WindowTitleBarHeight.Collapsed => 0,
                _ => 32
            },
            GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = true,
            CornerRadius = new CornerRadius(0),
            ResizeBorderThickness = SystemParameters.WindowResizeBorderThickness
        });
    }

    private void ApplyPlatformWindow()
    {
        var handle = new WindowInteropHelper(NativeWindow).Handle;
        if (handle == 0) return;

        const int standardStyleIndex = -16;
        const int extendedStyleIndex = -20;
        const int minimizeBox = 0x20000;
        const int maximizeBox = 0x10000;
        const int noActivate = 0x8000000;
        const int toolWindow = 0x80;
        const int appWindow = 0x40000;
        const int transparent = 0x20;
        var standard = GetStyle(handle, standardStyleIndex);
        standard = SetFlag(standard, minimizeBox, Spec.Presenter == PresenterKind.Overlapped &&
            Spec.ResizeMode != WindowResizeMode.NoResize && Spec.IsMinimizable);
        standard = SetFlag(standard, maximizeBox, Spec.Presenter == PresenterKind.Overlapped &&
            Spec.ResizeMode == WindowResizeMode.CanResize && Spec.IsMaximizable);
        SetStyle(handle, standardStyleIndex, standard);

        var extended = GetStyle(handle, extendedStyleIndex);
        extended = SetFlag(extended, noActivate, Spec.NoActivate);
        extended = SetFlag(extended, toolWindow, !Spec.ShowInSwitcher || Spec.Embed is not null || Spec.Style == WindowStyle.ToolWindow);
        extended = SetFlag(extended, appWindow, NativeWindow.ShowInTaskbar && Spec.ShowInSwitcher && Spec.Embed is null);
        extended = SetFlag(extended, transparent, Spec.IgnorePointerInput);
        SetStyle(handle, extendedStyleIndex, extended);
        SetWindowPos(handle, 0, 0, 0, 0, 0, 0x37); // No move, size, z-order, activation; refresh non-client frame.

        SetDwmAttribute(handle, 33, (int)Spec.CornerStyle);
        SetDwmAttribute(handle, 20, Spec.TitleBarTheme == WindowTitleBarTheme.Dark ? 1 : 0);
        SetDwmAttribute(handle, 38, Spec.Backdrop?.Kind switch
        {
            BackdropKind.None or BackdropKind.Transparent => 1,
            BackdropKind.Mica => 2,
            BackdropKind.MicaAlt => 4,
            BackdropKind.AcrylicThin or BackdropKind.DesktopAcrylic => 3,
            _ => 0
        });
    }

    private static int SetFlag(int flags, int flag, bool set) => set ? flags | flag : flags & ~flag;

    private static DisplayInfo CurrentDisplay()
    {
        if (!GetCursorPos(out var cursor)) return ReactorDisplay.Primary;
        foreach (var display in ReactorDisplay.Displays)
            if (display.BoundsDip.Contains(cursor.X * 96d / display.Dpi, cursor.Y * 96d / display.Dpi)) return display;
        return ReactorDisplay.Primary;
    }

    private static void SetDwmAttribute(nint handle, int attribute, int value)
    {
        _ = DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorPoint { public int X, Y; }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out CursorPoint point);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetStyle(nint handle, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetStyle(nint handle, int index, int style);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetParent(nint window, nint parent);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
