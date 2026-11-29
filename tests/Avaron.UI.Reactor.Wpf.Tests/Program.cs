using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using WPFGallery.Navigation;
using WPFGallery.ViewModels;
using WPFGallery.Views;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var application = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        try
        {
            InstallGalleryTheme(application);
            FirstMountAppliesNativeControlProperties();
            NativeControlPropertiesSurviveStateUpdates(application);
            FirstMountAppliesGeneratedFactoryProperties();
            GalleryControlContentUsesBodyTextSize();
            FrameHostsPageWithinAvailableWidth();
            ActualGalleryPageWrapsWithinFrameViewport();
            ActualGalleryWindowWrapsBasicInput();
            Console.WriteLine("All WPF renderer regression tests passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            application.Shutdown();
        }
    }

    private static void FirstMountAppliesNativeControlProperties()
    {
        using var host = new ReactorHost(new ElementComponent(
            WpfNativeControlBuilder.Create<TextBlock>(properties:
            [
                WpfNativeControlBuilder.Set(nameof(TextBlock.Text), "builder-first-mount"),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.Width), 231d),
                WpfNativeControlBuilder.Set(nameof(Control.FontSize), 23d)
            ])));

        var textBlock = host.Content as TextBlock ?? throw new InvalidOperationException("Builder did not mount a TextBlock.");
        Require(textBlock.Text == "builder-first-mount", "native-builder TextBlock text is applied on first mount");
        Require(Math.Abs(textBlock.Width - 231d) < 0.01, "native-builder Width is applied on first mount");
        Require(Math.Abs(textBlock.FontSize - 23d) < 0.01, "native-builder FontSize is applied on first mount");
    }

    private static void NativeControlPropertiesSurviveStateUpdates(Application application)
    {
        const string dynamicResourceKey = "ReactorRegression.DynamicWidth";
        const string staticResourceKey = "ReactorRegression.StaticHeight";
        const double dynamicWidth = 317;
        const double staticHeight = 59;
        const double boundMaxHeight = 83;

        application.Resources[dynamicResourceKey] = dynamicWidth;
        application.Resources[staticResourceKey] = staticHeight;
        try
        {
            var component = new StatefulNativeControlComponent(dynamicResourceKey, staticResourceKey, boundMaxHeight);
            using var host = new ReactorHost(component);
            var border = host.Content as Border ?? throw new InvalidOperationException("Stateful native control did not mount a Border.");

            component.Update();
            PumpUntil(() => border.Tag is int state && state == 1, TimeSpan.FromSeconds(5));

            Require(Math.Abs(border.MinHeight - 42d) < 0.01,
                "unchanged raw dependency-property values are restored after a component state update");
            Require(ReferenceEquals(border.ReadLocalValue(FrameworkElement.MinWidthProperty), DependencyProperty.UnsetValue),
                "dependency-property clear assignments are restored after a component state update");
            Require(Math.Abs(border.Width - dynamicWidth) < 0.01 &&
                DependencyPropertyHelper.GetValueSource(border, FrameworkElement.WidthProperty).IsExpression,
                "dynamic resource assignments are restored after a component state update");
            Require(Math.Abs(border.Height - staticHeight) < 0.01,
                "static resource assignments are restored after a component state update");
            Require(BindingOperations.GetBindingBase(border, FrameworkElement.MaxHeightProperty) is Binding &&
                Math.Abs(border.MaxHeight - boundMaxHeight) < 0.01,
                "binding assignments are restored after a component state update");
        }
        finally
        {
            application.Resources.Remove(dynamicResourceKey);
            application.Resources.Remove(staticResourceKey);
        }
    }

    private static void FirstMountAppliesGeneratedFactoryProperties()
    {
        using var host = new ReactorHost(new ElementComponent(
            GeneratedWpfFactories.WpfTextBlock(text: "generated-first-mount", fontSize: 21d)));

        var textBlock = host.Content as TextBlock ?? throw new InvalidOperationException("Generated factory did not mount a TextBlock.");
        Require(textBlock.Text == "generated-first-mount", "generated-factory TextBlock text is applied on first mount");
        Require(Math.Abs(textBlock.FontSize - 21d) < 0.01, "generated-factory FontSize is applied on first mount");
    }

    private static void GalleryControlContentUsesBodyTextSize()
    {
        var galleryAssembly = typeof(RadioButtonPage).Assembly;
        var storeType = galleryAssembly.GetType("Avaron.UI.Reactor.Gallery.GalleryPageViewModelStore") ??
            throw new InvalidOperationException("GalleryPageViewModelStore was not found.");
        var store = Activator.CreateInstance(storeType, nonPublic: true) ??
            throw new InvalidOperationException("GalleryPageViewModelStore could not be created.");
        var catalogType = galleryAssembly.GetType("Avaron.UI.Reactor.Gallery.GalleryCatalog") ??
            throw new InvalidOperationException("GalleryCatalog was not found.");
        var entry = catalogType.GetMethod("FindByPageName", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, ["RadioButtonPage"]) ??
            throw new InvalidOperationException("RadioButtonPage catalog entry was not found.");
        var pagesType = galleryAssembly.GetType("Avaron.UI.Reactor.Gallery.GalleryPages") ??
            throw new InvalidOperationException("GalleryPages was not found.");
        var pageContent = pagesType.GetMethod("Build", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, [entry, store]) as Element ??
            throw new InvalidOperationException("Gallery RadioButton page could not be built.");
        var frameHost = new ReactorHost(new ElementComponent(
            WpfNativeControlBuilder.Create<Frame>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(Frame.NavigationUIVisibility), System.Windows.Navigation.NavigationUIVisibility.Hidden)
                ],
                children: [pageContent])));
        var window = new Window
        {
            Width = 780,
            Height = 470,
            Content = frameHost,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000
        };

        try
        {
            window.Show();
            window.UpdateLayout();
            var frame = frameHost.Content as Frame ?? throw new InvalidOperationException("WPF builder did not mount the Gallery Frame.");
            PumpUntil(() => frame.Content is RadioButtonPage page && page.IsLoaded &&
                FindVisualChildren<RadioButton>(page).Any() && FindVisualChildren<CheckBox>(page).Any(), TimeSpan.FromSeconds(5));
            window.UpdateLayout();

            var radioButtonPage = (RadioButtonPage)frame.Content;
            var radioButton = FindVisualChildren<RadioButton>(radioButtonPage).First();
            var checkBox = FindVisualChildren<CheckBox>(radioButtonPage).First();
            Require(Math.Abs(radioButtonPage.FontSize - 14d) < 0.01,
                $"The Gallery RadioButton Page sets a 14-DIP inheritable body size (actual {radioButtonPage.FontSize:0.0})");
            Require(Math.Abs(radioButton.FontSize - 14d) < 0.01,
                $"RadioButton text uses the Gallery's 14-DIP body size (actual {radioButton.FontSize:0.0})");
            Require(Math.Abs(checkBox.FontSize - 14d) < 0.01,
                $"CheckBox text uses the Gallery's 14-DIP body size (actual {checkBox.FontSize:0.0})");
        }
        finally
        {
            window.Close();
            frameHost.Dispose();
        }
    }
    private static void FrameHostsPageWithinAvailableWidth()
    {
        const double windowWidth = 780;
        var itemsControl = new ItemsControl
        {
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)))
        };
        itemsControl.Items.Add(CreateCard("first"));
        itemsControl.Items.Add(CreateCard("second"));
        var page = new Page
        {
            Content = new Grid
            {
                Children = { itemsControl }
            }
        };

        var frameHost = new ReactorHost(new ElementComponent(
            WpfNativeControlBuilder.Create<Frame>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(Frame.NavigationUIVisibility), System.Windows.Navigation.NavigationUIVisibility.Hidden)
                ],
                children: [new WpfNativeInstanceElement(page)])));
        var shell = new Grid();
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var contentBorder = new Border
        {
            Padding = new Thickness(24),
            Child = frameHost
        };
        Grid.SetColumn(contentBorder, 1);
        shell.Children.Add(contentBorder);

        var window = new Window
        {
            Width = windowWidth,
            Height = 470,
            Content = shell,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000
        };

        try
        {
            window.Show();
            window.UpdateLayout();
            PumpUntil(() => page.IsLoaded && page.ActualWidth > 0 &&
                FindVisualChild<WrapPanel>(page) is { ActualWidth: > 0 }, TimeSpan.FromSeconds(5));
            window.UpdateLayout();

            var frame = frameHost.Content as Frame ?? throw new InvalidOperationException("Reactor did not mount a Frame.");
            var renderedWrapPanel = FindVisualChild<WrapPanel>(page) ??
                throw new InvalidOperationException("The Page's WrapPanel was not created.");
            var presenters = GetVisualChildren(renderedWrapPanel).OfType<UIElement>().ToArray();
            Require(presenters.Length == 2, $"expected two wrapped cards, found {presenters.Length}");

            var first = presenters[0].TranslatePoint(new Point(0, 0), renderedWrapPanel);
            var second = presenters[1].TranslatePoint(new Point(0, 0), renderedWrapPanel);
            Require(page.ActualWidth <= frame.ActualWidth + 1,
                $"a Page child should be constrained to Frame width (Page {page.ActualWidth:0.0}, Frame {frame.ActualWidth:0.0})");
            Require(second.Y > first.Y + 1,
                "items in a Page's WrapPanel should wrap vertically at the available content width");
        }
        finally
        {
            window.Close();
            frameHost.Dispose();
        }
    }

    private static void InstallGalleryTheme(Application application)
    {
        var installer = typeof(BasicInputPage).Assembly.GetType("Avaron.UI.Reactor.Gallery.GalleryTheme") ??
            throw new InvalidOperationException("GalleryTheme was not found.");
        var install = installer.GetMethod("Install", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) ??
            throw new InvalidOperationException("GalleryTheme.Install was not found.");
        install.Invoke(null, [application]);
    }

    private static void ActualGalleryPageWrapsWithinFrameViewport()
    {
        const double windowWidth = 780;
        var page = new BasicInputPage(new BasicInputPageViewModel(new StubNavigationService()));
        var frameHost = new ReactorHost(new ElementComponent(
            WpfNativeControlBuilder.Create<Frame>(
                properties:
                [
                    WpfNativeControlBuilder.Set(nameof(Frame.NavigationUIVisibility), System.Windows.Navigation.NavigationUIVisibility.Hidden)
                ],
                children: [new WpfNativeInstanceElement(page)])));
        var shell = new Grid();
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var contentBorder = new Border
        {
            Padding = new Thickness(24),
            Child = frameHost
        };
        Grid.SetColumn(contentBorder, 1);
        shell.Children.Add(contentBorder);

        var window = new Window
        {
            Width = windowWidth,
            Height = 470,
            Content = shell,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000
        };

        try
        {
            window.Show();
            window.UpdateLayout();
            PumpUntil(() => page.IsLoaded && FindVisualChild<WrapPanel>(page) is { ActualWidth: > 0 }, TimeSpan.FromSeconds(5));
            window.UpdateLayout();

            var frame = frameHost.Content as Frame ?? throw new InvalidOperationException("Reactor did not mount the actual Gallery Frame.");
            var itemsControl = FindVisualChild<ItemsControl>(page) ??
                throw new InvalidOperationException("The Basic Input ItemsControl was not created.");
            var wrapPanel = FindVisualChild<WrapPanel>(itemsControl) ??
                throw new InvalidOperationException("The Basic Input WrapPanel was not created.");
            var cards = wrapPanel.Children.Cast<UIElement>().ToArray();
            Require(cards.Length >= 2, $"expected at least two Basic Input cards, found {cards.Length}");
            var first = cards[0].TranslatePoint(new Point(0, 0), wrapPanel);
            var second = cards[1].TranslatePoint(new Point(0, 0), wrapPanel);
            Require(page.ActualWidth <= frame.ActualWidth + 1,
                $"the real Basic Input Page should be constrained to Frame width (Page {page.ActualWidth:0.0}, Frame {frame.ActualWidth:0.0})");
            Require(second.Y > first.Y + 1,
                "the real Basic Input cards should wrap vertically at Gallery's available width");
        }
        finally
        {
            window.Close();
            frameHost.Dispose();
        }
    }

    private static void ActualGalleryWindowWrapsBasicInput()
    {
        var assembly = typeof(BasicInputPage).Assembly;
        var windowType = assembly.GetType("Avaron.UI.Reactor.Gallery.GalleryWindow") ??
            throw new InvalidOperationException("GalleryWindow was not found.");
        var window = Activator.CreateInstance(windowType, nonPublic: true) as Window ??
            throw new InvalidOperationException("GalleryWindow could not be constructed.");
        window.Width = 780;
        window.Height = 470;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -10000;
        window.Top = -10000;
        window.ShowInTaskbar = false;

        try
        {
            window.Show();
            PumpUntil(() => window.IsLoaded && FindVisualChild<TreeView>(window) is not null, TimeSpan.FromSeconds(5));
            window.UpdateLayout();

            var tree = FindVisualChild<TreeView>(window) ??
                throw new InvalidOperationException("Gallery navigation TreeView was not created.");
            var basicInputItem = FindVisualChildren<TreeViewItem>(tree)
                .SingleOrDefault(item => StringComparer.Ordinal.Equals(item.Tag as string, "Basic Input")) ??
                throw new InvalidOperationException("Basic Input navigation item was not created.");
            basicInputItem.IsSelected = true;

            PumpUntil(() => FindVisualChildren<Frame>(window).Any(frame => frame.Content is BasicInputPage page &&
                page.IsLoaded && FindVisualChild<WrapPanel>(page) is { ActualWidth: > 0 }), TimeSpan.FromSeconds(5));
            window.UpdateLayout();

            var frame = FindVisualChildren<Frame>(window).Single(frame => frame.Content is BasicInputPage);
            var page = (BasicInputPage)frame.Content;
            var itemsControl = FindVisualChild<ItemsControl>(page) ??
                throw new InvalidOperationException("The actual Gallery Basic Input ItemsControl was not created.");
            var wrapPanel = FindVisualChild<WrapPanel>(itemsControl) ??
                throw new InvalidOperationException("The actual Gallery Basic Input WrapPanel was not created.");
            var cards = wrapPanel.Children.Cast<UIElement>().ToArray();
            Require(cards.Length >= 2, $"expected at least two cards in the actual Gallery window, found {cards.Length}");
            var first = cards[0].TranslatePoint(new Point(0, 0), wrapPanel);
            var second = cards[1].TranslatePoint(new Point(0, 0), wrapPanel);
            Require(page.ActualWidth <= frame.ActualWidth + 1,
                $"the actual Gallery Page should be constrained to Frame width (Page {page.ActualWidth:0.0}, Frame {frame.ActualWidth:0.0})");
            Require(second.Y > first.Y + 1,
                "Basic Input cards should wrap vertically in the actual Gallery window");

            var rootItems = tree.Items.OfType<TreeViewItem>().ToArray();
            Require(rootItems.Length >= 6, $"expected visible root navigation items, found {rootItems.Length}");
            var visibleRootItems = rootItems.Where(item => item.IsVisible && item.ActualHeight > 0).Take(6).ToArray();
            Require(visibleRootItems.Length == 6, "at least six root navigation rows should be laid out");
            var navigationRowMetrics = string.Join("; ", visibleRootItems.Select(item =>
                $"{item.Tag}: min={item.MinHeight:0.0}, actual={item.ActualHeight:0.0}, desired={item.DesiredSize.Height:0.0}"));
            Require(visibleRootItems.All(item => Math.Abs(item.ActualHeight - 42d) < 1),
                $"Gallery root navigation rows should match the original 42-DIP row height ({navigationRowMetrics})");
            foreach (var item in visibleRootItems)
            {
                var tag = item.Tag as string ?? "<no tag>";
                var header = item.Header as FrameworkElement ??
                    throw new InvalidOperationException($"{tag} navigation item does not expose its header element.");
                var label = FindVisualChildren<TextBlock>(item)
                    .Single(textBlock => StringComparer.Ordinal.Equals(textBlock.Text, tag));
                var icon = FindVisualChildren<TextBlock>(item)
                    .Single(textBlock => StringComparer.Ordinal.Equals(AutomationProperties.GetName(textBlock), tag + " Page"));
                var rowCenter = item.ActualHeight / 2;
                var headerCenter = header.TranslatePoint(new Point(0, header.ActualHeight / 2), item).Y;
                var labelCenter = label.TranslatePoint(new Point(0, label.ActualHeight / 2), item).Y;
                var iconCenter = icon.TranslatePoint(new Point(0, icon.ActualHeight / 2), item).Y;
                Require(Math.Abs(headerCenter - rowCenter) < 0.5,
                    $"{tag} navigation header should be vertically centered in its {item.ActualHeight:0.0}-DIP row (delta {headerCenter - rowCenter:0.00}).");
                Require(Math.Abs(labelCenter - rowCenter) < 0.5,
                    $"{tag} navigation label should be vertically centered in its row (delta {labelCenter - rowCenter:0.00}).");
                Require(Math.Abs(iconCenter - rowCenter) < 0.5,
                    $"{tag} navigation icon should be vertically centered in its row (delta {iconCenter - rowCenter:0.00}).");
            }

            var titlebarTitle = FindVisualChildren<TextBlock>(window).Single(textBlock =>
                StringComparer.Ordinal.Equals(textBlock.Text, "WPF Gallery Reactor") && textBlock.FontSize < 24);
            var titlebarIcon = FindVisualChildren<Image>(window).Single(image =>
                Math.Abs(image.ActualWidth - 20d) < 0.5 &&
                image.TranslatePoint(new Point(0, 0), window).Y < 44d);
            var titlebarIconRight = titlebarIcon.TranslatePoint(new Point(0, 0), window).X + titlebarIcon.ActualWidth;
            var titlebarTitleLeft = titlebarTitle.TranslatePoint(new Point(0, 0), window).X;
            var titlebarGap = titlebarTitleLeft - titlebarIconRight;
            Require(Math.Abs(titlebarGap - 16d) < 0.5,
                $"The title icon and title should retain a 16-DIP gap (actual {titlebarGap:0.00}).");

            var basicInputLabel = FindVisualChildren<TextBlock>(basicInputItem)
                .Single(textBlock => StringComparer.Ordinal.Equals(textBlock.Text, "Basic Input"));
            Require(Math.Abs(basicInputLabel.FontSize - 14d) < 0.01,
                "Gallery navigation labels should use the original 14-DIP text size");
            var backButton = FindVisualChildren<Button>(window).Single(button =>
                StringComparer.Ordinal.Equals(AutomationProperties.GetName(button), "Back"));
            var backGlyph = backButton.Content as TextBlock ??
                throw new InvalidOperationException("Back button should host its glyph in a TextBlock.");
            Require(backButton.IsEnabled, "Back is enabled after navigating away from Home");
            Require(backGlyph.Text == "\uE72B" && backGlyph.FontFamily.Source == "Segoe Fluent Icons",
                "Back button exposes a rendered Fluent glyph TextBlock");

            void RaiseNavigationMouseUp()
            {
                var item = FindVisualChildren<TreeViewItem>(tree)
                    .Single(candidate => StringComparer.Ordinal.Equals(candidate.Tag as string, "Basic Input"));
                item.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                {
                    RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent
                });
            }

            RaiseNavigationMouseUp();
            PumpUntil(() => FindVisualChildren<TreeViewItem>(tree)
                .Single(item => StringComparer.Ordinal.Equals(item.Tag as string, "Basic Input")).IsExpanded,
                TimeSpan.FromSeconds(5));
            Require(true, "clicking a selected navigation category expands its child pages");
            RaiseNavigationMouseUp();
            PumpUntil(() => !FindVisualChildren<TreeViewItem>(tree)
                .Single(item => StringComparer.Ordinal.Equals(item.Tag as string, "Basic Input")).IsExpanded,
                TimeSpan.FromSeconds(5));
            Require(true, "clicking an expanded navigation category collapses its child pages");

            backButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            PumpUntil(() => frame.Content is DashboardPage, TimeSpan.FromSeconds(5));
            window.UpdateLayout();
            Require(!FindVisualChildren<Button>(window).Single(button =>
                    StringComparer.Ordinal.Equals(AutomationProperties.GetName(button), "Back")).IsEnabled,
                "Back returns to Home and becomes disabled when history is empty");
            var homeItem = FindVisualChildren<TreeViewItem>(tree)
                .Single(item => StringComparer.Ordinal.Equals(item.Tag as string, "Home"));
            var homeOrigin = homeItem.TranslatePoint(new Point(0, 0), tree);
            Require(homeItem.IsSelected, "Back restores the Home navigation item selection");
            Require(homeItem.ActualHeight > 0 && homeOrigin.Y >= -1 &&
                homeOrigin.Y + homeItem.ActualHeight <= tree.ActualHeight + 1,
                $"Home remains visible in the navigation pane after returning (y={homeOrigin.Y:0.0}, height={homeItem.ActualHeight:0.0}, pane={tree.ActualHeight:0.0})");
            var homePage = frame.Content as DashboardPage ??
                throw new InvalidOperationException("Back navigation did not restore the Home page.");
            var homeTexts = FindVisualChildren<TextBlock>(homePage).Select(textBlock => textBlock.Text).ToArray();
            Require(homeTexts.Contains("WPF Gallery Reactor", StringComparer.Ordinal),
                "The Home page title identifies the Reactor Gallery");
            Require(homeTexts.Contains(".NET 11", StringComparer.Ordinal),
                "The Home page advertises .NET 11");
        }
        finally
        {
            window.Close();
        }
    }
    private sealed class StubNavigationService : INavigationService
    {
        public event EventHandler<NavigatingEventArgs>? Navigating
        {
            add { }
            remove { }
        }

        public void Navigate(Type type, bool adjustFocus = true) { }
        public void NavigateTo(Type type) { }
        public void SetFrame(Frame frame) { }
        public void NavigateBack() { }
        public void NavigateForward() { }
        public bool IsBackHistoryNonEmpty() => false;
    }
    private static Border CreateCard(string label) => new()
    {
        Width = 360,
        Height = 90,
        Margin = new Thickness(0, 0, 16, 12),
        Child = new TextBlock { Text = label }
    };

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
            {
                return match;
            }

            if (FindVisualChild<T>(child) is { } descendant)
            {
                return descendant;
            }
        }

        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in FindVisualChildren<T>(child))
            {
                yield return descendant;
            }
        }
    }
    private static IEnumerable<DependencyObject> GetVisualChildren(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            yield return VisualTreeHelper.GetChild(parent, index);
        }
    }

    private static void PumpUntil(Func<bool> condition, TimeSpan timeout)
    {
        if (condition())
        {
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(15)
        };
        timer.Tick += (_, _) =>
        {
            if (condition() || stopwatch.Elapsed >= timeout)
            {
                timer.Stop();
                frame.Continue = false;
            }
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();

        if (!condition())
        {
            throw new TimeoutException($"WPF layout did not complete within {timeout}.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Failed: " + message);
        }

        Console.WriteLine("PASS " + message);
    }

    private sealed class StatefulNativeControlComponent(
        string dynamicResourceKey,
        string staticResourceKey,
        double maxHeight) : Component
    {
        private Action<int>? _setState;

        public void Update() => (_setState ?? throw new InvalidOperationException("Component has not rendered yet."))(1);

        public override Element Render()
        {
            var (state, setState) = UseState(0);
            _setState = setState;
            return WpfNativeControlBuilder.Create<Border>(properties:
            [
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.DataContext), new BindingSource(maxHeight)),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.MinHeight), 42d),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.MinWidth), DependencyProperty.UnsetValue),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.Width), new WpfResourceValue(dynamicResourceKey, IsDynamic: true)),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.Height), new WpfResourceValue(staticResourceKey)),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.MaxHeight), new WpfBindingValue(nameof(BindingSource.MaxHeight), Mode: BindingMode.OneWay)),
                WpfNativeControlBuilder.Set(nameof(FrameworkElement.Tag), state)
            ]);
        }
    }

    private sealed class BindingSource(double maxHeight)
    {
        public double MaxHeight { get; } = maxHeight;
    }

    private sealed class ElementComponent(Element element) : Component
    {
        public override Element Render() => element;
    }
}
