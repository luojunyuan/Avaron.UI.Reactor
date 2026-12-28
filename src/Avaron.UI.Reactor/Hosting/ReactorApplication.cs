using System.Windows;

namespace Avaron.UI.Reactor.Hosting;

public partial class ReactorApplication : Application
{
    public static Func<Exception, bool>? OnUnhandledException { get; set; }

    public ReactorApplication()
    {
        InitializeComponent();
        DispatcherUnhandledException += (_, args) =>
        {
            if (OnUnhandledException?.Invoke(args.Exception) == true) args.Handled = true;
        };
    }
}
