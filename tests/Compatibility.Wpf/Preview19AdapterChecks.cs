using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Input;
using Avaron.UI.Reactor.Hosting;
using Avaron.UI.Reactor.Navigation;
using Avaron.UI.Reactor.Animation;
using Adapters = Avaron.UI.Reactor.WpfAdapters;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

internal static class Preview19AdapterChecks
{
    private sealed class Single(Element element) : Component
    {
        public override Element Render() => element;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var items = new[] { "one", "two" };
        static string Key(string item) => item;
        static Element Render(string item, int index) => TextBlock(item);
        var tag = new object();
        async Task Check(Element element)
        {
            host.Mount(new Single(element));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Require(host.Content is FrameworkElement control && ReferenceEquals(control.Tag, tag),
                $"{element.GetType().Name}.Set did not change the mounted root.");
            tag = new object();
        }

        await Check(AnnotatedScrollBar().Set((Adapters.AnnotatedScrollBar x) => x.Tag = tag));
        await Check(AutoSuggestBox().Set((Adapters.AutoSuggestBox x) => x.Tag = tag));
        await Check(CalendarDatePicker().Set((Adapters.CalendarDatePicker x) => x.Tag = tag));
        await Check(CalendarView().Set((Adapters.CalendarView x) => x.Tag = tag));
        await Check(ColorPicker().Set((Adapters.ColorPicker x) => x.Tag = tag));
        await Check(CommandBar().Set((Adapters.CommandBar x) => x.Tag = tag));
        await Check(CommandBarFlyout(Button("open")).Set((Adapters.CommandBarFlyout x) => x.Tag = tag));
        await Check(DropDownButton("open").Set((Adapters.DropDownButton x) => x.Tag = tag));
        await Check(FlipView(TextBlock("page")).Set((Adapters.FlipView x) => x.Tag = tag));
        await Check(Flyout(Button("anchor"), TextBlock("content")).Set((Adapters.Flyout x) => x.Tag = tag));
        await Check(GridView(TextBlock("item")).Set((Adapters.GridView x) => x.Tag = tag));
        await Check(HyperlinkButton("link").Set((Adapters.HyperlinkButton x) => x.Tag = tag));
        await Check(Icon("Accept").Set((Adapters.IconElement x) => x.Tag = tag));
        await Check(InfoBadge(8).Set((Adapters.InfoBadge x) => x.Tag = tag));
        await Check(InfoBar("title").Set((Adapters.InfoBar x) => x.Tag = tag));
        await Check(ItemContainer(TextBlock("item")).Set((Adapters.ItemContainer x) => x.Tag = tag));
        await Check(ItemsView(items, Key, (item, index) => ItemContainer(Render(item, index))).Set((Adapters.ItemsView x) => x.Tag = tag));
        await Check(MediaPlayerElement().Set((Adapters.MediaPlayerElement x) => x.Tag = tag));
        await Check(MenuBar().Set((Adapters.MenuBar x) => x.Tag = tag));
        await Check(MenuFlyout(Button("open")).Set((Adapters.MenuFlyout x) => x.Tag = tag));
        await Check(NumberBox().Set((Adapters.NumberBox x) => x.Tag = tag));
        await Check(PersonPicture().Set((Adapters.PersonPicture x) => x.Tag = tag));
        await Check(Pivot().Set((Adapters.Pivot x) => x.Tag = tag));
        await Check(ProgressRing().Set((Adapters.ProgressRing x) => x.Tag = tag));
        await Check(RadioButtons(["a", "b"]).Set((Adapters.RadioButtons x) => x.Tag = tag));
        await Check(RatingControl().Set((Adapters.RatingControl x) => x.Tag = tag));
        await Check(RichEditBox().Set((Adapters.RichEditBox x) => x.Tag = tag));
        await Check(RichTextBlock("text").Set((Adapters.RichTextBlock x) => x.Tag = tag));
        await Check(SplitButton("split").Set((Adapters.SplitButton x) => x.Tag = tag));
        await Check(TabView().Set((Adapters.TabView x) => x.Tag = tag));
        await Check(FlipView(items, Key, Render).Set((Adapters.FlipView x) => x.Tag = tag));
        await Check(GridView(items, Key, Render).Set((Adapters.GridView x) => x.Tag = tag));
        await Check(TimePicker().Set((Adapters.TimePicker x) => x.Tag = tag));
        await Check(ToggleSplitButton("switch").Set((Adapters.ToggleSplitButton x) => x.Tag = tag));
        await Check(ToggleSwitch().Set((Adapters.ToggleSwitch x) => x.Tag = tag));
        await Check(WrapGrid(TextBlock("wrap")).Set((Adapters.VariableSizedWrapGrid x) => x.Tag = tag));
        await Check(LazyHStack(items, Key, Render).Set(x => x.Tag = tag));
        await Check(LazyVStack(items, Key, Render).Set(x => x.Tag = tag));
        await Check(ListView(items, Key, Render).Set(x => x.Tag = tag));
        await Check(TreeView(items, Key, _ => null, item => TextBlock(item)).Set(x => x.Tag = tag));

        host.Mount(new Single(ToggleSwitch().Set(x => x.IsOn = true)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(host.Content is ToggleButton { IsChecked: true }, "IsOn failed to update the native toggle.");
        host.Mount(new Single(NumberBox().Set(x => x.Value = 42)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(host.Content is TextBox { Text: "42" }, "Value failed to update the native text.");
        host.Mount(new Single(ColorPicker().Set(x => x.Color = Colors.Red)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(host.Content is TextBox { Text: "#FF0000" }, "Color failed to update the native hex field.");
        Adapters.ToggleSplitButton? split = null;
        host.Mount(new Single(ToggleSplitButton("toggle").Set((Adapters.ToggleSplitButton x) => split = x)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        split!.IsChecked = true;
        Require(split.PrimaryButton.IsChecked == true, "The toggle split adapter missed its primary button.");
        Adapters.Flyout? flyout = null;
        host.Mount(new Single(Flyout(Button("anchor"), TextBlock("child"))
            .Set((Adapters.Flyout x) => flyout = x)));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(flyout?.Content is TextBlock { Text: "child" }, "Flyout.Set saw the wrong content.");
        host.Mount(new Single(TextBlock("done")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(flyout!.Popup.Child is null && !flyout.IsOpen, "Unmount retained flyout content.");
        await CheckDrag();
        await CheckHost(host);
    }

    private sealed class Slides : Component
    {
        public NavigationHandle<string>? Handle;
        public override Element Render()
        {
            Handle = UseNavigation("first");
            return NavigationHost(Handle, route => TextBlock(route)) with
            {
                Transition = NavigationTransition.Slide(duration: TimeSpan.FromSeconds(10))
            };
        }
    }

    private static async Task CheckHost(ReactorHost host)
    {
        var queue = ReactorApp.UIDispatcher ?? throw new Exception("Missing application dispatcher.");
        var executed = false;
        Require(queue.HasThreadAccess && queue.TryEnqueue(() => executed = queue.CheckAccess()), "Enqueue failed.");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(executed, "Dispatcher did not execute on the UI thread.");

        var compositor = CompositorProvider.EnsureCompositor(host);
        var spline = compositor.CreateCubicBezierEasingFunction(new(0.25, 0.1), new(0.25, 1));
        Require(ReferenceEquals(compositor, CompositorProvider.Current) &&
            Math.Abs(compositor.CreateLinearEasingFunction().Ease(0.25) - 0.25) < 1e-6 &&
            spline.Ease(0.5) > 0.5, "Invalid easing on the WPF compositor.");

        var metadata = new XamlMetaDataProvider(typeof(Button).Assembly);
        Require(metadata.GetXamlType(typeof(Button))?.ActivateInstance() is Button &&
            metadata.GetXamlType(typeof(Button).FullName!)?.UnderlyingType == typeof(Button) &&
            metadata.GetXamlType(typeof(string)) is null && !ReactorApp.TryRegisterControlAssembly(typeof(string).Assembly),
            "XAML metadata must resolve constructible controls in the selected assembly.");
        var decoration = Avaron.UI.Reactor.Typography.TextDecorations.Underline |
            Avaron.UI.Reactor.Typography.TextDecorations.Strikethrough;
        Require(decoration.Native?.Count == 2 && System.Windows.TextDecorations.Underline.Count == 1,
            "Text decoration union changed the shared collection.");

        var root = new Slides();
        host.Mount(root);
        var surface = (Border)host.Content;
        var original = surface.RenderTransform;
        foreach (var route in new[] { "second", "third" })
        {
            Require(root.Handle!.Navigate(route), "Could not navigate.");
            await host.WaitForIdleAsync();
            if (SystemParameters.ClientAreaAnimation)
                Require(surface.RenderTransform is TransformGroup transform && transform.Children.Count == 2 &&
                    ReferenceEquals(transform.Children[0], original), "Repeated slides stacked transforms.");
        }
        host.Mount(new Single(TextBlock("done")));
        Require(ReferenceEquals(original, surface.RenderTransform), "Unmount retained the slide transform.");
    }

    private static async Task CheckDrag()
    {
        var filename = typeof(DragData).Assembly.Location;
        var local = new StorageItem(filename);
        var files = new DragData().WithFiles([local, new StorageItem(@"\\server\share\file"), new StorageItem("//server/share/file")]);
        Require(files.TryGetSafeLocalFiles(out var safe) && safe.Count == 1 && ReferenceEquals(safe[0], local),
            "Safe local filtering lost the storage item or admitted a remote path.");
        int count = 0;
        var lazy = new DragData().WithFiles(() => { count++; return new IStorageItem[] { local }; });
        Require(count == 0 && lazy.TryGetFiles(out var rows) && rows.Single().Path == filename && count == 1,
            "Storage item provider did not resolve lazily.");

        var pixels = new byte[] { 0, 0, 255, 255 };
        var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 4);
        var reference = RandomAccessStreamReference.CreateFromBitmap(bitmap);
        using var stream = await reference.OpenReadAsync();
        stream.Position = 2;
        var clone = RandomAccessStreamReference.CreateFromStream(stream);
        using var second = await clone.OpenReadAsync();
        Require(stream.Position == 2 && second.Position == 0 && second.Length == stream.Length,
            "Stream readers must be independent and the snapshot must preserve position.");
        var deferred = new DragData().WithBitmap(() => clone);
        Require(deferred.TryGetBitmap(out var snapshot) && ReferenceEquals(snapshot, clone), "Deferred bitmap changed.");
        using var source = new CancellationTokenSource();
        var asyncData = new DragData()
            .WithFiles(ct => Task.FromResult<IEnumerable<IStorageItem>>([local]))
            .WithBitmap(ct => ct.IsCancellationRequested ? Task.FromCanceled<RandomAccessStreamReference>(ct) : Task.FromResult(reference));
        Require(!asyncData.TryGetFiles(out _) && !asyncData.TryGetBitmap(out _), "Async drag providers blocked sync access.");
        Require(ReferenceEquals((await asyncData.GetFilesAsync()).Single(), local) && await asyncData.GetBitmapAsync() == reference,
            "Async drag provider lost data.");
        source.Cancel();
        try
        {
            await asyncData.GetBitmapAsync(source.Token);
            throw new InvalidOperationException("Bitmap provider did not receive cancellation.");
        }
        catch (OperationCanceledException e) when (e.CancellationToken == source.Token) { }

        var transfer = new DragData().WithFiles([local]).WithBitmap(reference);
        var native = new DataObject();
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic;
        typeof(DragData).GetMethod("PopulateDataObject", flags | System.Reflection.BindingFlags.Instance)!
            .Invoke(transfer, [native]);
        var import = typeof(DragData).GetMethod("FromDataObject", flags | System.Reflection.BindingFlags.Static)!
            .CreateDelegate<Func<IDataObject, int, DragData>>();
        var received = import(native, 4096);
        Require((await received.GetFilePathsAsync()).Single() == filename &&
                received.TryGetFiles(out var restored) && restored.Single().Path == filename,
            "File paths failed the WPF data object round trip.");
        var decoded = await received.GetBitmapSourceAsync() ?? throw new Exception("Missing bitmap.");
        var actual = new byte[4];
        decoded.CopyPixels(actual, 4, 0);
        Require(actual.SequenceEqual(pixels) && (await received.GetBitmapAsync())?.ToBitmapSource().PixelWidth == 1,
            "Bitmap pixels failed the WPF data object round trip.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
