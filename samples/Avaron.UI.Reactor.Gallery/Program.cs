using System.Windows;
using System.Windows.Media;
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
            ThemeMode = ThemeMode.System,
        };
        GalleryPalette.Install(application);
        application.Run(new GalleryWindow());
    }
}

internal sealed class GalleryWindow : Window
{
    public GalleryWindow()
    {
        Title = "Avaron.UI.Reactor Gallery";
        Width = 1280;
        Height = 860;
        MinWidth = 980;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = GalleryPalette.Light.Window;
        FontFamily = new FontFamily("Segoe UI");
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        Content = new ReactorHost(new GalleryRoot());
    }
}
