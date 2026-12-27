using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using Avaron.UI.Reactor.Hosting;
using Avaron.UI.Reactor.Hosting.Persistence;
using Avaron.UI.Reactor.Navigation;
using ReactorJumpList = Avaron.UI.Reactor.Hosting.JumpList;
using ReactorWindowStyle = Avaron.UI.Reactor.Hosting.WindowStyle;

namespace Compatibility;

internal static class PlatformChecks
{
    public static async Task RunAsync(ReactorHost host)
    {
        host.Dispatcher.VerifyAccess();
        var temporary = Directory.CreateTempSubdirectory("reactor-platform-");
        try
        {
            var path = Path.Combine(temporary.FullName, "placement.json");
            ReactorApp.WindowPersistenceStore = new JsonFileStore(path);
            await VerifyWindowAsync(path);
            VerifyActivation();
            VerifyJumpListValidation();
        }
        finally { temporary.Delete(recursive: true); }
    }

    private static async Task VerifyWindowAsync(string path)
    {
        var area = SystemParameters.WorkArea;
        var spec = new WindowSpec
        {
            Title = "Platform checks",
            Width = 300,
            Height = 210,
            ShowInTaskbar = false,
            ShowInSwitcher = false,
            ActivateOnOpen = false,
            NoActivate = true,
            Opacity = 0,
            Key = WindowKey.Of("platform-check"),
            Style = ReactorWindowStyle.ToolWindow,
        }.WithPersistence(id: "platform-check", fallback: WindowStartPosition.CenterOnPrimary);

        var closed = 0;
        using (var window = ReactorApp.OpenWindow(spec, _ => TextBlock("Window content")))
        {
            await window.Host.WaitForIdleAsync();
            Check(!window.NativeWindow.ShowInTaskbar && !window.NativeWindow.ShowActivated
                && new WindowInteropHelper(window.NativeWindow).Handle != 0, "Window spec did not configure the WPF window.");
            Check(Math.Abs(window.Position.X - (area.Left + (area.Width - 300) / 2)) < 3,
                "Initial placement did not fall back to the primary work area.");

            var handled = spec with { RenderErrorHandler = _ => TextBlock("fallback") };
            window.Update(handled);
            Check(ReferenceEquals(window.Host.RenderErrorHandler, handled.RenderErrorHandler),
                "Updating WindowSpec must install the per-window render error handler.");
            window.Update(spec);
            Check(window.Host.RenderErrorHandler is null, "Removing the window handler must restore the application default.");

            var item = window.TaskbarItem;
            var native = window.NativeWindow.TaskbarItemInfo;
            var icon = WindowIcon.FromRgba(new byte[] { 255, 0, 0, 255 }, width: 1, height: 1);
            item.Description = "Preview";
            item.Progress.Value = .42;
            item.Overlay.Icon = icon;
            var clicks = 0;
            item.SetThumbnailToolbar([
                new ThumbnailToolbarButton(Id: "test", Icon: icon, Tooltip: "Perform action",
                    OnClick: () => clicks++, DismissOnClick: true)
            ]);
            Check(native.Description == "Preview" && native.Overlay is not null && native.ProgressValue == .42 &&
                native.ProgressState == TaskbarItemProgressState.Normal, "Taskbar settings did not reach WPF.");
            var button = native.ThumbButtonInfos.Single();
            Check(button.Description == "Perform action" && button.DismissWhenClicked && button.ImageSource is not null,
                "The thumbnail button did not reach WPF.");
            button.Command.Execute(null);
            Check(clicks == 1, "The native thumbnail command did not invoke its callback.");
            item.Progress.Clear();
            Check(native.ProgressState == TaskbarItemProgressState.None && native.ProgressValue == 0,
                "Clearing taskbar progress did not update WPF.");

            window.SetPosition(area.Left + 32, area.Top + 32);
            window.SetSize(340, 240);
            await window.Host.WaitForIdleAsync();
            EventHandler<WindowClosingEventArgs> cancel = (_, args) => args.Cancel = true;
            window.Closing += cancel;
            window.Close();
            Check(!File.Exists(path) && window.IsVisible, "Canceled close saved placement or hid the window.");
            window.Closing -= cancel;
            window.Closed += (_, _) => closed++;
            window.Close();
            Check(closed == 1 && (native.ThumbButtonInfos?.Count ?? 0) == 0 && native.Overlay is null,
                "Closing the window did not clear its native shell state.");
        }

        var store = new JsonFileStore(path);
        Check(store.TryRead("platform-check", out var bytes) && bytes.Length > 0,
            "Window closure did not write placement to disk.");
        using var restored = ReactorApp.OpenWindow(spec, _ => TextBlock("Restored window"));
        await restored.Host.WaitForIdleAsync();
        Check(Math.Abs(restored.Position.X - area.Left - 32) < 3 &&
            Math.Abs(restored.Position.Y - area.Top - 32) < 3 &&
            Math.Abs(restored.NativeWindow.ActualWidth - 340) < 3 &&
            Math.Abs(restored.NativeWindow.ActualHeight - 240) < 3, "Window placement did not round-trip.");
    }

    private static void VerifyActivation()
    {
        var entry = JumpListItem.ForUri(title: "Settings", uri: "/settings", groupCategory: "Tools");
        var map = new DeepLinkMap<string>().Map("/settings", _ => "settings");
        var activation = new LaunchActivation(Kind: LaunchKind.JumpList, Arguments: entry.Arguments, Files: []);
        Check(entry.Kind == JumpListItemKind.Custom && activation.TryResolve(map, out var result) &&
            result.Routes.Single() == "settings", "Jump-list activation did not resolve its deep link.");
        Check(JumpListItem.EncodeArguments(["", "a b", "plain"]) == "\"\" \"a b\" plain",
            "Jump-list command-line arguments were not quoted.");
    }

    private static void VerifyJumpListValidation()
    {
        try
        {
            ReactorJumpList.UpdateAsync([new JumpListItem(Title: "", Arguments: "bad")]).GetAwaiter().GetResult();
        }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Jump-list validation accepted a task with no title.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
