using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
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

        Title = "WPF Gallery Reactor";
        Width = 780;
        Height = 470;
        MinWidth = 780;
        MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = palette.Window;
        FontFamily = new FontFamily("Segoe UI");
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

        Content = new ReactorHost(new GalleryRoot());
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
