using System.ComponentModel;
using System.Windows;
using System.Windows.Shell;
using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Gallery;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose,
            ThemeMode = ThemeMode.System
        };
        GalleryPalette.Install(application);
        application.Run(new GalleryWindow());
    }
}

internal sealed class GalleryWindow : Window
{
    public GalleryWindow()
    {
        var palette = GalleryPalette.For(GalleryPalette.IsSystemDarkTheme);

        Title = "WPF Gallery";
        Width = 1134;
        Height = 657;
        MinWidth = 780;
        MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UpdateWindowBackground(palette);
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 50,
            CornerRadius = new CornerRadius(12),
            GlassFrameThickness = new Thickness(-1),
            ResizeBorderThickness = new Thickness(4),
            UseAeroCaptionButtons = true,
            NonClientFrameEdges = GetPreferredNonClientFrameEdges()
        });

        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;

        var host = new ReactorHost(new GalleryRoot());
        Content = host;
        StateChanged += (_, _) => UpdateMaximizedMargin(host);
        Activated += (_, _) => UpdateMaximizedMargin(host);
        Deactivated += (_, _) => UpdateMaximizedMargin(host);
        UpdateMaximizedMargin(host);
    }

    private void UpdateMaximizedMargin(ReactorHost host) =>
        host.Margin = WindowState == WindowState.Maximized ? new Thickness(8) : default;

    internal void UpdateWindowBackground(GalleryPalette palette)
    {
        if (ShouldPaintWindowBackground())
        {
            Background = palette.Window;
        }
    }

    private static bool ShouldPaintWindowBackground()
    {
        var backdropDisabled = AppContext.GetData(
            "Switch.System.Windows.Appearance.DisableFluentThemeWindowBackdrop") is { } value &&
            bool.TryParse(Convert.ToString(value), out var disabled) &&
            disabled;

        return !backdropDisabled && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (WindowChrome.GetWindowChrome(this) is { } chrome)
                {
                    chrome.NonClientFrameEdges = GetPreferredNonClientFrameEdges();
                }
            });
        }
    }

    private static NonClientFrameEdges GetPreferredNonClientFrameEdges() =>
        SystemParameters.HighContrast || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
            ? NonClientFrameEdges.None
            : NonClientFrameEdges.Right | NonClientFrameEdges.Bottom | NonClientFrameEdges.Left;
}
