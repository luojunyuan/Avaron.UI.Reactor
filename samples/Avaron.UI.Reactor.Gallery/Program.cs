using System.Windows;

namespace Avaron.UI.Reactor.Gallery;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose
        };

        application.Run(new GalleryWindow());
    }
}

internal sealed class GalleryWindow : Window
{
    public GalleryWindow()
    {
        Title = "Avaron.UI.Reactor — WPF Gallery";
        Width = 1440;
        Height = 960;
        MinWidth = 1080;
        MinHeight = 720;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = GalleryPalette.Canvas;
        Content = new ReactorHost(new GalleryRoot());
    }
}
