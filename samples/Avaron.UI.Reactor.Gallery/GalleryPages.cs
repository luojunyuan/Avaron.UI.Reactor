using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Avaron.UI.Reactor;
using Microsoft.Win32;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Gallery;

internal static class GalleryPages
{
    public static Element Build(
        GalleryEntry? entry,
        string activeId,
        string searchText,
        Action<string> setSearchText,
        GalleryPalette palette,
        bool isDarkTheme,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo,
        Action<string> navigate,
        Action<bool> setIsDarkTheme,
        Action resetDemo)
    {
        if (StringComparer.Ordinal.Equals(activeId, "Settings") || entry is null)
        {
            return SettingsPage(palette, isDarkTheme, setIsDarkTheme, resetDemo);
        }

        if (StringComparer.Ordinal.Equals(activeId, "Home") ||
            StringComparer.Ordinal.Equals(entry.PageName, "DashboardPage"))
        {
            return HomePage(palette, navigate);
        }

        if (StringComparer.Ordinal.Equals(entry.PageName, "AllSamplesPage"))
        {
            return AllControlsPage(palette, searchText, setSearchText, navigate);
        }

        if (StringComparer.Ordinal.Equals(entry.PageName, "UserDashboardPage"))
        {
            return UserDashboardPage(palette, demoState, changeDemo);
        }

        if (StringComparer.Ordinal.Equals(entry.PageName, "ColorsPage") ||
            StringComparer.Ordinal.Equals(entry.PageName, "SpacingPage") ||
            StringComparer.Ordinal.Equals(entry.PageName, "IconsPage"))
        {
            return DesignGuidePage(entry, palette);
        }

        var samples = GalleryCodeSampleCatalog.ForPage(entry.PageName);
        if (samples.Count > 0)
        {
            return SamplePage(entry, samples, palette, demoState, changeDemo);
        }

        return entry.Items.Count > 0
            ? CategoryPage(entry, palette, navigate)
            : DesignGuidePage(entry, palette);
    }

    private static Element HomePage(GalleryPalette palette, Action<string> navigate)
    {
        var wallpaper = LoadImage("Assets/win11-dashboard.light.png");
        Brush wallpaperBrush = wallpaper is null
            ? palette.Surface
            : new ImageBrush(wallpaper) { Stretch = Stretch.UniformToFill };
        if (wallpaperBrush.CanFreeze)
        {
            wallpaperBrush.Freeze();
        }

        var fadeMask = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        fadeMask.GradientStops.Add(new GradientStop(Colors.Black, 0.6));
        fadeMask.GradientStops.Add(new GradientStop(Colors.Transparent, 0.9));
        fadeMask.Freeze();

        var hero = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(220)],
            WpfNativeControlBuilder.Create<Border>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.Border.Background), wallpaperBrush),
                        Set(nameof(UIElement.OpacityMask), fadeMask),
                        Set(nameof(System.Windows.Controls.Border.CornerRadius), new CornerRadius(8, 0, 0, 0))
                    ])
                .GridCell(0, 0),
            VStack(0,
                    Text(".NET 11", 20, FontWeights.SemiBold, Brushes.Black, TextWrapping.NoWrap)
                        .Margin(new Thickness(0, 0, 0, 2)),
                    Text("WPF Gallery Reactor", 36, FontWeights.SemiBold, Brushes.Black, TextWrapping.NoWrap)
                        .Margin(new Thickness(0, 0, 0, 8)),
                    Text("A collection of controls, guidelines and samples to build great WPF applications",
                            14,
                            FontWeights.SemiBold,
                            Brushes.Black)
                        .Width(300))
                .Margin(new Thickness(36, 48, 24, 0))
                .HorizontalAlignment(HorizontalAlignment.Left)
                .VerticalAlignment(VerticalAlignment.Top)
                .GridCell(0, 0));

        var tiles = WpfNativeControlBuilder.Create<ScrollViewer>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ScrollViewer.HorizontalScrollBarVisibility), ScrollBarVisibility.Hidden),
                    Set(nameof(System.Windows.Controls.ScrollViewer.VerticalScrollBarVisibility), ScrollBarVisibility.Disabled),
                    Set(nameof(System.Windows.Controls.ScrollViewer.CanContentScroll), false)
                ],
                children:
                [
                    HStack(0,
                        HomeTile(
                            "Getting started",
                            "An overview of app development options, tools, and samples.",
                            GalleryImage("Assets/AppIcons/WPFGallery_48px.png"),
                            palette,
                            new Thickness(24, 0, 6, 0),
                            NavigateToPage("SamplesPage", navigate)),
                        HomeTile(
                            "Windows design",
                            "Design guidelines and toolkits for creating native app experiences.",
                            GalleryImage("Assets/HomeHeaderTiles/Header-WindowsDesign.png"),
                            palette,
                            new Thickness(6, 0, 6, 0),
                            NavigateToPage("DesignGuidancePage", navigate)),
                        HomeTile(
                            "WPF GitHub",
                            "A robust UI framework for your desktop applications.",
                            Glyph("\uE943", palette.Text, 48).Width(52).Height(52),
                            palette,
                            new Thickness(6, 0, 6, 0),
                            NavigateToPage("AllSamplesPage", navigate)),
                        HomeTile(
                            "Code samples",
                            "Find WPF samples that demonstrate specific tasks, features, and APIs.",
                            Glyph("\uE943", palette.Text, 48).Width(52).Height(52),
                            palette,
                            new Thickness(6, 0, 6, 0),
                            NavigateToPage("AllSamplesPage", navigate)),
                        HomeTile(
                            "Partner Center",
                            "Upload your app to the Store.",
                            GalleryImage("Assets/HomeHeaderTiles/Header-Store.dark.png"),
                            palette,
                            new Thickness(6, 0, 6, 0),
                            NavigateToPage("SettingsPage", navigate)))
                ])
            .Height(220);

        var overviewEntries = GalleryCatalog.Entries
            .Where(static entry => entry.IsGroup && entry.Items.Count > 0)
            .ToArray();
        var overview = VStack(14,
                Text("Overview", 16, FontWeights.SemiBold, palette.Text),
                CatalogTiles(overviewEntries, palette, navigate))
            .Margin(new Thickness(32, 24, 24, 0));

        var recentlyUpdated = GalleryCatalog.Pages
            .Where(static entry => entry.IsNew || entry.IsUpdated)
            .Take(8)
            .ToArray();
        Element? recentSection = recentlyUpdated.Length == 0
            ? null
            : VStack(14,
                    Text("Recently added and updated", 16, FontWeights.SemiBold, palette.Text),
                    CatalogTiles(recentlyUpdated, palette, navigate))
                .Margin(new Thickness(32, 24, 24, 0));

        return VStack(0, hero, tiles, overview, recentSection)
            .Margin(new Thickness(-24, -16, -24, 12));
    }

    private static Element HomeTile(
        string title,
        string description,
        Element icon,
        GalleryPalette palette,
        Thickness margin,
        Action onClick)
    {
        var content = Grid(
            [new GridLength(1, GridUnitType.Star)],
            [new GridLength(56), new GridLength(1, GridUnitType.Star)],
            icon.GridCell(0, 0),
            VStack(6,
                    Text(title, 18, foreground: palette.Text, wrapping: TextWrapping.NoWrap),
                    Text(description, 12, foreground: palette.Text))
                .GridCell(1, 0));

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Control.Background), AcrylicTileBackground(palette)),
                    Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                    Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(1)),
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(24)),
                    Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Stretch),
                    Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Stretch),
                    Set("AutomationProperties.Name", title + ". " + description)
                ],
                children: [content],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())
                ])
            .Width(198)
            .Height(220)
            .Margin(margin);
    }

    private static Element GalleryImage(string relativePath) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Image.Source), LoadImage(relativePath)),
                    Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform)
                ])
            .Width(52)
            .Height(52);

    private static Action NavigateToPage(string pageName, Action<string> navigate)
    {
        var entry = GalleryCatalog.Pages.FirstOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.PageName, pageName));
        return entry is null ? static () => { } : () => navigate(entry.UniqueId);
    }

    private static Brush AcrylicTileBackground(GalleryPalette palette)
    {
        var fallback = palette.SurfaceAlt is SolidColorBrush fallbackBrush
            ? fallbackBrush.Color
            : Colors.DimGray;
        var resource = Application.Current?.TryFindResource("AcrylicBackgroundFillColorDefault");
        var color = resource switch
        {
            Color resourceColor => resourceColor,
            SolidColorBrush resourceBrush => resourceBrush.Color,
            _ => fallback
        };
        var brush = new SolidColorBrush(color) { Opacity = 0.86 };
        brush.Freeze();
        return brush;
    }
    private static Element SettingsPage(
        GalleryPalette palette,
        bool isDarkTheme,
        Action<bool> setIsDarkTheme,
        Action resetDemo)
    {
        return VStack(20,
            PageHeading("Settings", "Adjust the Gallery shell. These options are also implemented with Reactor controls.", palette),
            Border(
                VStack(16,
                    Text("Appearance", 18, FontWeights.SemiBold, palette.Text),
                    new CheckBoxElement("Use dark theme", isDarkTheme, value => setIsDarkTheme(value == true)),
                    Text("Theme changes update the Gallery palette and all currently rendered pages.", 13, foreground: palette.Muted)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(20)),
            Border(
                VStack(14,
                    Text("Demo state", 18, FontWeights.SemiBold, palette.Text),
                    Text("Reset values changed in the live control previews.", 13, foreground: palette.Muted),
                    ActionButton("Reset all previews", resetDemo, palette)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(20)),
            Border(
                VStack(8,
                    Text("About this Gallery", 18, FontWeights.SemiBold, palette.Text),
                    Text("Avaron.UI.Reactor · .NET 11 · WPF", 14, foreground: palette.Accent),
                    Text("Gallery pages, examples, and interactions are all rendered as C# Reactor components.", 13, foreground: palette.Muted)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(20)));
    }

    private static Element AllControlsPage(
        GalleryPalette palette,
        string searchText,
        Action<string> setSearchText,
        Action<string> navigate)
    {
        var groups = string.IsNullOrWhiteSpace(searchText)
            ? GalleryCatalog.Entries
                .Where(static entry => entry.IsGroup && entry.Items.Count > 0)
                .ToArray()
            : GalleryCatalog.Filter(searchText)
                .Where(static entry => entry.IsGroup)
                .ToArray();
        var search = Border(
                HStack(8,
                    Glyph("\uE721", palette.Muted, 14),
                    new TextBoxElement(searchText, setSearchText, Background: palette.SurfaceAlt, Foreground: palette.Text, Padding: new Thickness(0))
                        .WithKey("gallery-search")
                        .Height(30)
                        .VerticalAlignment(VerticalAlignment.Center)),
                background: palette.SurfaceAlt,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(6),
                padding: new Thickness(10, 0, 8, 0))
            .Width(320)
            .Height(38);

        return VStack(20,
            PageHeading("All Controls", "Browse every control category. Open a control to see its live preview and Reactor C# source.", palette),
            search,
            CatalogTiles(groups, palette, navigate));
    }

    private static Element CategoryPage(GalleryEntry entry, GalleryPalette palette, Action<string> navigate) =>
        VStack(20,
            PageHeading(entry.Title, string.IsNullOrWhiteSpace(entry.Description)
                ? "Explore the controls and examples in this section."
                : entry.Description,
                palette),
            CatalogTiles(entry.Items, palette, navigate));

    private static Element CatalogTiles(IReadOnlyList<GalleryEntry> entries, GalleryPalette palette, Action<string> navigate)
    {
        if (entries.Count == 0)
        {
            return EmptyState("No matching controls", "Try another search term or choose a category from the navigation.", palette);
        }

        var rows = Enumerable.Repeat(GridLength.Auto, (entries.Count + 1) / 2).ToArray();
        var tiles = entries.Select((entry, index) => CategoryTile(entry, palette, () => navigate(entry.UniqueId))
            .GridCell(index / 2, index % 2)
            .Margin(new Thickness(index % 2 == 0 ? 0 : 8, 0, index % 2 == 0 ? 8 : 0, 16)))
            .Cast<Element?>().ToArray();
        return Grid([new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)], rows, tiles);
    }

    private static Element CategoryTile(GalleryEntry entry, GalleryPalette palette, Action onClick)
    {
        var sampleCount = GalleryCodeSampleCatalog.ForPage(entry.PageName).Count;
        var description = string.IsNullOrWhiteSpace(entry.Description)
            ? "Open this page to explore its Reactor-rendered example."
            : entry.Description;
        return Border(
            VStack(13,
                HStack(12,
                    Border(Glyph(string.IsNullOrWhiteSpace(entry.IconGlyph) ? "\uE8A5" : entry.IconGlyph, palette.Accent, 19),
                        background: palette.AccentSoft,
                        cornerRadius: new CornerRadius(10),
                        padding: new Thickness(11)),
                    VStack(3,
                        Text(entry.Title, 16, FontWeights.SemiBold, palette.Text),
                        Text(sampleCount == 0 ? "Section" : $"{sampleCount} C# sample{(sampleCount == 1 ? "" : "s")}", 12, foreground: palette.Muted))),
                Text(description, 13, foreground: palette.Muted),
                ActionButton(sampleCount == 0 ? "Open section" : "View examples", onClick, palette)),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(16));
    }

    private static Element DesignGuidePage(GalleryEntry entry, GalleryPalette palette)
    {
        var title = entry.Title;
        Element content = StringComparer.Ordinal.Equals(entry.PageName, "ColorsPage")
            ? ColorGuide(palette)
            : StringComparer.Ordinal.Equals(entry.PageName, "SpacingPage")
                ? SpacingGuide(palette)
                : StringComparer.Ordinal.Equals(entry.PageName, "IconsPage")
                    ? IconGuide(palette)
                    : GenericGuide(entry, palette);
        return VStack(20,
            PageHeading(title, string.IsNullOrWhiteSpace(entry.Description)
                ? "A design guide composed with Reactor elements."
                : entry.Description, palette),
            content);
    }

    private static Element SamplePage(
        GalleryEntry entry,
        IReadOnlyList<GalleryCodeSample> samples,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var cards = samples.Select((sample, index) => SampleCard(entry, sample, index, palette, demoState, changeDemo))
            .Cast<Element?>().ToArray();
        return VStack(20,
            [
                PageHeading(entry.Title,
                    string.IsNullOrWhiteSpace(entry.Description)
                        ? "Try the live control, then inspect or copy the C# built with Avaron.UI.Reactor."
                        : entry.Description,
                    palette),
                .. cards
            ]);
    }

    private static Element SampleCard(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var codeLines = sample.Code.Count(static character => character == '\n') + 1;
        var codeHeight = Math.Clamp(48 + codeLines * 15, 112, 280);
        var copyKey = $"copy:{index}";
        var wasCopied = demoState.Get(entry.PageName, copyKey, false);
        var copyButton = ActionButton(wasCopied ? "Copied" : "Copy C#", () =>
        {
            try
            {
                Clipboard.SetText(sample.Code);
                changeDemo(entry.PageName, copyKey, true);
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                changeDemo(entry.PageName, copyKey, false);
            }
        }, palette);
        var codeView = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBox.Text), sample.Code.TrimEnd()),
                Set(nameof(System.Windows.Controls.TextBox.IsReadOnly), true),
                Set(nameof(System.Windows.Controls.TextBox.AcceptsReturn), true),
                Set(nameof(System.Windows.Controls.TextBox.AcceptsTab), true),
                Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.NoWrap),
                Set(nameof(System.Windows.Controls.TextBox.FontFamily), new FontFamily("Cascadia Code")),
                Set(nameof(System.Windows.Controls.TextBox.FontSize), 12d),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.CodeText),
                Set(nameof(System.Windows.Controls.Control.Background), palette.CodeBackground),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.CodeBackground),
                Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(0)),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(14)),
                Set(nameof(System.Windows.Controls.Primitives.TextBoxBase.VerticalScrollBarVisibility), ScrollBarVisibility.Auto),
                Set(nameof(System.Windows.Controls.Primitives.TextBoxBase.HorizontalScrollBarVisibility), ScrollBarVisibility.Auto)
            ])
            .Height(codeHeight);

        return Border(
            VStack(14,
                HStack(10,
                    Text(sample.Header, 17, FontWeights.SemiBold, palette.Text)
                        .HorizontalAlignment(HorizontalAlignment.Stretch),
                    Badge("C# · Reactor", palette.AccentSoft, palette.Accent),
                    copyButton),
                Border(BuildPreview(entry, sample, index, palette, demoState, changeDemo),
                    background: palette.SurfaceAlt,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(10),
                    padding: new Thickness(18)),
                codeView),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(14),
            padding: new Thickness(18));
    }
    private static Element BuildPreview(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        return entry.PageName switch
        {
            "ButtonPage" => ButtonPreview(entry, sample, index, palette, state, changeDemo),
            "CheckBoxPage" => CheckBoxPreview(entry, sample, index, palette, state, changeDemo),
            "ComboBoxPage" => ComboBoxPreview(entry, index, palette, state, changeDemo),
            "RadioButtonPage" => RadioPreview(entry, index, palette, state, changeDemo),
            "SliderPage" => SliderPreview(entry, index, palette, state, changeDemo),
            "DataGridPage" => DataGridPreview(palette),
            "ListBoxPage" => ListPreview(entry, index, palette, state, changeDemo, listView: false),
            "ListViewPage" => ListPreview(entry, index, palette, state, changeDemo, listView: true),
            "TreeViewPage" => TreeViewPreview(palette),
            "CalendarPage" => CalendarPreview(palette),
            "DatePickerPage" => DatePickerPreview(entry, index, palette, state, changeDemo),
            "ExpanderPage" => ExpanderPreview(index, palette, state, changeDemo),
            "GridPage" => GridPreview(index, palette),
            "CanvasPage" => CanvasPreview(palette),
            "ResizeGripPage" => ResizeGripPreview(palette),
            "GridSplitterPage" => GridSplitterPreview(palette),
            "GroupBoxPage" => GroupBoxPreview(palette),
            "StackPanelPage" => StackPanelPreview(index, palette),
            "BorderPage" => BorderPreview(index, palette),
            "MenuPage" => MenuPreview(palette),
            "FramePage" => FramePreview(palette),
            "NavigationWindowPage" => NavigationWindowPreview(palette),
            "TabControlPage" => TabControlPreview(palette),
            "ProgressBarPage" => ProgressPreview(entry, index, palette, state, changeDemo),
            "ToolTipPage" => ToolTipPreview(palette),
            "ClipboardPage" => ClipboardPreview(entry, index, palette, state, changeDemo),
            "FileAndFolderDialogsPage" => FileDialogPreview(entry, index, palette, state, changeDemo),
            "MessageBoxPage" => MessageBoxPreview(entry, index, palette, state, changeDemo),
            "HyperlinkPage" => HyperlinkPreview(palette),
            "LabelPage" => LabelPreview(index, palette, state, changeDemo, entry),
            "PasswordBoxPage" => PasswordPreview(palette),
            "RichTextEditPage" => RichTextPreview(palette),
            "TextBlockPage" or "TypographyPage" => TypographyPreview(entry.PageName, index, palette),
            "TextBoxPage" => TextBoxPreview(entry, index, palette, state, changeDemo),
            "ImagePage" => ImagePreview(palette),
            "GeometryPage" => GeometryPreview(palette),
            "WhatsNewPage" => WhatsNewPreview(index, palette),
            _ => GenericPreview(entry, sample, palette)
        };
    }

    private static Element GenericPreview(GalleryEntry entry, GalleryCodeSample sample, GalleryPalette palette) =>
        Border(
            VStack(8,
                Text(entry.Title, 16, FontWeights.SemiBold, palette.Text),
                Text(sample.Header, 13, foreground: palette.Accent),
                Text("This sample is composed with Avaron.UI.Reactor and native WPF controls.", 12, foreground: palette.Muted)),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8),
            padding: new Thickness(16));
    private static Element ButtonPreview(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "clicks");
        var clicks = state.Get(entry.PageName, key, 0);
        var label = sample.Header.Contains("Accent", StringComparison.OrdinalIgnoreCase)
            ? "Accent action"
            : "Click me";
        return VStack(12,
            ActionButton(label, () => changeDemo(entry.PageName, key, clicks + 1), palette, primary: sample.Header.Contains("Accent", StringComparison.OrdinalIgnoreCase)),
            Text(clicks == 0 ? "The button is ready." : $"Clicked {clicks} time{(clicks == 1 ? "" : "s")}.", 13, foreground: palette.Muted));
    }

    private static Element CheckBoxPreview(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "checked");
        var isThreeState = sample.Header.Contains("3-state", StringComparison.OrdinalIgnoreCase);
        if (isThreeState)
        {
            var value = state.Get<bool?>(entry.PageName, key, false);
            return VStack(10,
                WpfNativeControlBuilder.Create<System.Windows.Controls.CheckBox>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "Allow mixed state"),
                        Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsThreeState), true),
                        Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), value),
                        Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                        Set(nameof(System.Windows.Controls.Control.FontSize), 14d)
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.CheckBox, RoutedEventArgs>("Click", (control, _) =>
                            changeDemo(entry.PageName, key, control.IsChecked))
                    ]),
                Text(value is null ? "Current value: indeterminate" : $"Current value: {value.Value}", 12, foreground: palette.Muted));
        }

        var isChecked = state.Get(entry.PageName, key, index == 0);
        return VStack(10,
            new CheckBoxElement("Enable this option", isChecked, value => changeDemo(entry.PageName, key, value == true)),
            Text(isChecked ? "The option is enabled." : "The option is disabled.", 12, foreground: palette.Muted));
    }

    private static Element ComboBoxPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "selected");
        var options = new[] { "Avaron.UI.Reactor", "WPF", ".NET 11", "C#" };
        var selected = state.Get(entry.PageName, key, Math.Min(index, options.Length - 1));
        var isEditable = index == 2;
        var items = options.Select(option => WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBoxItem>(
            properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), option)])).Cast<Element?>().ToArray();
        return VStack(10,
            WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selected),
                    Set(nameof(System.Windows.Controls.ComboBox.IsEditable), isEditable),
                    Set(nameof(System.Windows.Controls.Control.MinWidth), 230d),
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8, 5, 8, 5)),
                    Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                    Set(nameof(System.Windows.Controls.Control.Background), palette.Surface)
                ],
                children: items,
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                        changeDemo(entry.PageName, key, control.SelectedIndex))
                ]),
            Text($"Selected: {options[Math.Clamp(selected, 0, options.Length - 1)]}", 12, foreground: palette.Muted));
    }

    private static Element RadioPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "choice");
        var selected = state.Get(entry.PageName, key, 0);
        var options = new[] { "Reactor", "Native WPF" };
        var rightToLeft = index == 1;
        return VStack(10,
            WpfNativeControlBuilder.Create<StackPanel>(
                properties:
                [
                    Set(nameof(StackPanel.Orientation), Orientation.Horizontal),
                    Set(nameof(FrameworkElement.FlowDirection), rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight)
                ],
                children:
                [
                    RadioOption(entry, key, 0, options[0], selected, palette, changeDemo, rightToLeft),
                    RadioOption(entry, key, 1, options[1], selected, palette, changeDemo, rightToLeft)
                ]),
            Text("Choose one option.", 12, foreground: palette.Muted));
    }

    private static Element RadioOption(
        GalleryEntry entry,
        string key,
        int value,
        string label,
        int selected,
        GalleryPalette palette,
        Action<string, string, object?> changeDemo,
        bool rightToLeft) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.RadioButton>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), label),
                Set(nameof(System.Windows.Controls.Primitives.ToggleButton.IsChecked), selected == value),
                Set(nameof(System.Windows.Controls.RadioButton.GroupName), "gallery-radio-" + key),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.FrameworkElement.FlowDirection), rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight)
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.RadioButton, RoutedEventArgs>("Checked", (_, _) =>
                    changeDemo(entry.PageName, key, value))
            ]);

    private static Element SliderPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "value");
        var value = state.Get(entry.PageName, key, 38d + index * 12);
        var minimum = index == 1 ? -20 : 0;
        var maximum = index == 1 ? 80 : 100;
        var slider = new SliderElement(value, minimum, maximum, next => changeDemo(entry.PageName, key, next))
            .Width(index == 3 ? 190 : 320)
            .Height(index == 3 ? 180 : 30);
        if (index == 3)
        {
            return HStack(20,
                slider,
                Text($"{value:0}", 13, FontWeights.SemiBold, palette.Text).VerticalAlignment(VerticalAlignment.Center));
        }

        return VStack(8,
            slider,
            Text($"Value: {value:0.0}", 12, foreground: palette.Muted));
    }

    private static Element DataGridPreview(GalleryPalette palette)
    {
        var rows = new[]
        {
            new { Name = "ReactorHost", Kind = "Component host", Status = "Ready" },
            new { Name = "GalleryRoot", Kind = "Reactor component", Status = "Active" },
            new { Name = "CodeSample", Kind = "C# source", Status = "Copied" }
        };
        return WpfNativeControlBuilder.Create<System.Windows.Controls.DataGrid>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), rows),
                Set(nameof(System.Windows.Controls.DataGrid.AutoGenerateColumns), true),
                Set(nameof(System.Windows.Controls.DataGrid.IsReadOnly), true),
                Set(nameof(System.Windows.Controls.DataGrid.CanUserAddRows), false),
                Set(nameof(System.Windows.Controls.DataGrid.HeadersVisibility), DataGridHeadersVisibility.Column),
                Set(nameof(System.Windows.Controls.DataGrid.GridLinesVisibility), DataGridGridLinesVisibility.Horizontal),
                Set(nameof(System.Windows.Controls.DataGrid.RowBackground), palette.Surface),
                Set(nameof(System.Windows.Controls.DataGrid.AlternatingRowBackground), palette.SurfaceAlt),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                Set(nameof(System.Windows.FrameworkElement.Height), 170d)
            ]);
    }

    private static Element ListPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo,
        bool listView)
    {
        var key = Key(index, "selected");
        var selected = state.Get(entry.PageName, key, 1);
        var names = new[] { "Getting started", "Reactor components", "WPF integration", "API reference" };
        var type = listView ? typeof(System.Windows.Controls.ListView) : typeof(System.Windows.Controls.ListBox);
        var items = names.Select(name => WpfNativeControlBuilder.Create<System.Windows.Controls.ListBoxItem>(
            properties: [Set(nameof(System.Windows.Controls.ContentControl.Content), Text(name, 13, foreground: palette.Text))])).Cast<Element?>().ToArray();
        var control = WpfNativeControlBuilder.Create(
            type,
            properties:
            [
                WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selected),
                WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                WpfNativeControlBuilder.Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                WpfNativeControlBuilder.Set(nameof(System.Windows.FrameworkElement.Height), 145d),
                WpfNativeControlBuilder.Set(nameof(System.Windows.FrameworkElement.MinWidth), 260d)
            ],
            children: items,
            events:
            [
                WpfNativeControlBuilder.On(type, "SelectionChanged", (control, _) =>
                {
                    var selector = (System.Windows.Controls.Primitives.Selector)control;
                    changeDemo(entry.PageName, key, selector.SelectedIndex);
                })
            ]);
        return VStack(8,
            control,
            Text(selected >= 0 && selected < names.Length ? $"Selected: {names[selected]}" : "No selection", 12, foreground: palette.Muted));
    }
    private static Element TreeViewPreview(GalleryPalette palette)
    {
        var files = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            header: Text("Files", 13, foreground: palette.Text),
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(header: Text("Gallery.cs", 12, foreground: palette.Text)),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(header: Text("GalleryPages.cs", 12, foreground: palette.Text))
            ]);
        var source = WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(
            header: Text("Source", 13, foreground: palette.Text),
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(header: Text("Components", 12, foreground: palette.Text)),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TreeViewItem>(header: Text("Elements", 12, foreground: palette.Text))
            ]);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.TreeView>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                Set(nameof(System.Windows.FrameworkElement.Height), 160d),
                Set(nameof(System.Windows.FrameworkElement.MinWidth), 280d)
            ],
            children: [files, source]);
    }

    private static Element CalendarPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Calendar>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Calendar.DisplayDate), DateTime.Today),
                Set(nameof(System.Windows.Controls.Calendar.SelectedDate), DateTime.Today),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                Set(nameof(System.Windows.FrameworkElement.MinWidth), 290d)
            ]);

    private static Element DatePickerPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var date = state.Get(entry.PageName, Key(index, "date"), DateTime.Today.Date);
        return VStack(10,
            WpfNativeControlBuilder.Create<System.Windows.Controls.DatePicker>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.DatePicker.SelectedDate), date),
                    Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                    Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                    Set(nameof(System.Windows.FrameworkElement.MinWidth), 230d)
                ],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.DatePicker, SelectionChangedEventArgs>("SelectedDateChanged", (control, _) =>
                    {
                        if (control.SelectedDate is DateTime selectedDate)
                        {
                            changeDemo(entry.PageName, Key(index, "date"), selectedDate.Date);
                        }
                    })
                ]),
            Text($"Selected: {date:d}", 12, foreground: palette.Muted));
    }

    private static Element ExpanderPreview(
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "expanded");
        var expanded = state.Get("ExpanderPage", key, true);
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Expander>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Expander.IsExpanded), expanded),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(1)),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(10))
            ],
            header: Text("Reactor details", 14, FontWeights.SemiBold, palette.Text),
            children: [Text("This content is part of the Reactor element tree.", 13, foreground: palette.Muted)],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Expander, RoutedEventArgs>("Expanded", (_, _) =>
                    changeDemo("ExpanderPage", key, true)),
                WpfNativeControlBuilder.On<System.Windows.Controls.Expander, RoutedEventArgs>("Collapsed", (_, _) =>
                    changeDemo("ExpanderPage", key, false))
            ]);
    }

    private static Element GridPreview(int index, GalleryPalette palette)
    {
        var columns = index == 1
            ? new[] { new GridLength(1, GridUnitType.Star), new GridLength(92), new GridLength(2, GridUnitType.Star) }
            : new[] { new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star) };
        var rows = index == 1
            ? new[] { new GridLength(42), new GridLength(58) }
            : new[] { new GridLength(42), new GridLength(42), new GridLength(42) };
        var names = new[] { "Row 0 · Col 0", "Row 0 · Col 1", "Row 0 · Col 2", "Row 1 · Col 0", "Row 1 · Col 1", "Row 1 · Col 2", "Row 2 · Col 0", "Row 2 · Col 1", "Row 2 · Col 2" };
        var cells = names.Select((name, cellIndex) => Border(
                Text(name, 11, FontWeights.SemiBold, palette.Text, TextWrapping.Wrap, TextAlignment.Center)
                    .VerticalAlignment(VerticalAlignment.Center),
                background: cellIndex % 2 == 0 ? palette.AccentSoft : palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                padding: new Thickness(5))
            .GridCell(cellIndex / 3, cellIndex % 3, rowSpan: index == 2 && cellIndex == 2 ? 2 : 1))
            .Cast<Element?>().ToArray();
        return Grid(columns, rows, cells).Width(480).Height(126);
    }

    private static Element CanvasPreview(GalleryPalette palette)
    {
        var canvas = WpfNativeControlBuilder.Create<System.Windows.Controls.Canvas>(
            properties:
            [
                Set(nameof(System.Windows.FrameworkElement.Width), 420d),
                Set(nameof(System.Windows.FrameworkElement.Height), 150d),
                Set(nameof(System.Windows.Controls.Panel.Background), palette.Surface),
                Set(nameof(System.Windows.FrameworkElement.ClipToBounds), true)
            ],
            children:
            [
                WpfNativeControlBuilder.Create<Ellipse>(properties:
                [
                    Set(nameof(FrameworkElement.Width), 76d), Set(nameof(FrameworkElement.Height), 76d),
                    Set(nameof(Shape.Fill), palette.Accent), Set("Canvas.Left", 24d), Set("Canvas.Top", 32d)
                ]),
                WpfNativeControlBuilder.Create<Rectangle>(properties:
                [
                    Set(nameof(FrameworkElement.Width), 108d), Set(nameof(FrameworkElement.Height), 54d),
                    Set(nameof(Shape.Fill), palette.AccentSoft), Set("Canvas.Left", 128d), Set("Canvas.Top", 20d)
                ]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.Text), "Canvas.Left / Canvas.Top"),
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                    Set(nameof(FrameworkElement.Width), 170d),
                    Set("Canvas.Left", 242d), Set("Canvas.Top", 65d)
                ])
            ]);
        return Border(canvas,
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8),
            padding: new Thickness(5));
    }

    private static Element ResizeGripPreview(GalleryPalette palette) =>
        Border(
            Grid([new GridLength(1, GridUnitType.Star)], [new GridLength(1, GridUnitType.Star)],
                Text("Resize the host window from the corner grip.", 13, foreground: palette.Muted)
                    .Margin(new Thickness(14))
                    .GridCell(0, 0),
                WpfNativeControlBuilder.Create<ResizeGrip>(properties:
                [
                    Set(nameof(FrameworkElement.Width), 18d),
                    Set(nameof(FrameworkElement.Height), 18d),
                    Set(nameof(FrameworkElement.HorizontalAlignment), HorizontalAlignment.Right),
                    Set(nameof(FrameworkElement.VerticalAlignment), VerticalAlignment.Bottom)
                ]).GridCell(0, 0)),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(8))
            .Width(340)
            .Height(120);

    private static Element GridSplitterPreview(GalleryPalette palette)
    {
        var grid = WpfNativeControlBuilder.Create<System.Windows.Controls.Grid>(
            properties: [Set(nameof(FrameworkElement.Width), 420d), Set(nameof(FrameworkElement.Height), 108d)],
            gridColumns: [new GridLength(1, GridUnitType.Star), new GridLength(6), new GridLength(1, GridUnitType.Star)],
            gridRows: [new GridLength(1, GridUnitType.Star)],
            children:
            [
                Border(Text("Left pane", 13, FontWeights.SemiBold, palette.Text, alignment: TextAlignment.Center).VerticalAlignment(VerticalAlignment.Center),
                    background: palette.AccentSoft, padding: new Thickness(8)).GridCell(0, 0),
                WpfNativeControlBuilder.Create<GridSplitter>(properties:
                [
                    Set("Grid.Column", 1),
                    Set(nameof(GridSplitter.Width), 6d),
                    Set(nameof(GridSplitter.HorizontalAlignment), HorizontalAlignment.Stretch),
                    Set(nameof(GridSplitter.VerticalAlignment), VerticalAlignment.Stretch),
                    Set(nameof(GridSplitter.ResizeDirection), GridResizeDirection.Columns),
                    Set(nameof(GridSplitter.Background), palette.Border)
                ]),
                Border(Text("Right pane", 13, FontWeights.SemiBold, palette.Text, alignment: TextAlignment.Center).VerticalAlignment(VerticalAlignment.Center),
                    background: palette.SurfaceAlt, padding: new Thickness(8)).GridCell(0, 2)
            ]);
        return grid;
    }

    private static Element GroupBoxPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.GroupBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(12)),
                Set(nameof(System.Windows.FrameworkElement.MinWidth), 300d)
            ],
            header: Text("Reactor options", 14, FontWeights.SemiBold, palette.Text),
            children:
            [
                VStack(8,
                    new CheckBoxElement("Enable state updates", true),
                    new CheckBoxElement("Use keyed children", true))
            ]);

    private static Element StackPanelPreview(int index, GalleryPalette palette)
    {
        var blocks = new Element[]
        {
            Badge("First", palette.AccentSoft, palette.Accent),
            Badge("Second", palette.SurfaceAlt, palette.Text),
            Badge("Third", palette.SurfaceAlt, palette.Text)
        };
        return index == 1
            ? HStack(12, blocks).VerticalAlignment(VerticalAlignment.Center)
            : VStack(8, blocks);
    }

    private static Element BorderPreview(int index, GalleryPalette palette)
    {
        var corner = index == 1 ? new CornerRadius(18) : new CornerRadius(3);
        var thickness = index == 2 ? new Thickness(2, 5, 2, 5) : new Thickness(2);
        return Border(
            Text("Border contains a Reactor-rendered child.", 14, FontWeights.Medium, palette.Text)
                .Margin(new Thickness(8)),
            background: palette.AccentSoft,
            borderBrush: palette.Accent,
            borderThickness: thickness,
            cornerRadius: corner,
            padding: new Thickness(12));
    }

    private static Element MenuPreview(GalleryPalette palette)
    {
        var menu = WpfNativeControlBuilder.Create<System.Windows.Controls.Menu>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text)
            ],
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(
                    header: Text("File", 13, foreground: palette.Text),
                    children:
                    [
                        WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(properties: [Set(nameof(System.Windows.Controls.HeaderedContentControl.Header), "New")]),
                        WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(properties: [Set(nameof(System.Windows.Controls.HeaderedContentControl.Header), "Open")])
                    ]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.MenuItem>(header: Text("Help", 13, foreground: palette.Text))
            ]);
        return VStack(8, menu, Text("Open the File menu to see child items.", 12, foreground: palette.Muted));
    }

    private static Element FramePreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<Frame>(
            properties:
            [
                Set(nameof(Frame.NavigationUIVisibility), NavigationUIVisibility.Hidden),
                Set(nameof(System.Windows.FrameworkElement.Width), 390d),
                Set(nameof(System.Windows.FrameworkElement.Height), 110d),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(1))
            ],
            children:
            [
                Border(
                    VStack(7,
                        Text("Reactor content in a Frame", 15, FontWeights.SemiBold, palette.Text),
                        Text("This view is composed from C# Avaron.UI.Reactor elements.", 12, foreground: palette.Muted)),
                    background: palette.SurfaceAlt,
                    padding: new Thickness(16))
            ]);

    private static Element NavigationWindowPreview(GalleryPalette palette) =>
        VStack(10,
            ActionButton("Open Reactor navigation window", () =>
            {
                var window = new NavigationWindow
                {
                    Title = "Reactor navigation sample",
                    Width = 540,
                    Height = 330,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };
                window.Content = new ReactorHost(new PreviewWindowComponent(palette));
                window.Show();
            }, palette, primary: true),
            Text("The new window hosts a separate Avaron.UI.Reactor component.", 12, foreground: palette.Muted));

    private static Element TabControlPreview(GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TabControl>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                Set(nameof(System.Windows.FrameworkElement.Width), 390d),
                Set(nameof(System.Windows.FrameworkElement.Height), 150d)
            ],
            children:
            [
                WpfNativeControlBuilder.Create<System.Windows.Controls.TabItem>(
                    header: Text("Overview", 12, foreground: palette.Text),
                    children: [Text("Avaron.UI.Reactor", 14, FontWeights.SemiBold, palette.Text).Margin(new Thickness(12))]),
                WpfNativeControlBuilder.Create<System.Windows.Controls.TabItem>(
                    header: Text("Details", 12, foreground: palette.Text),
                    children: [Text("Built from immutable C# elements.", 13, foreground: palette.Muted).Margin(new Thickness(12))])
            ]);
    private static Element ProgressPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var indeterminate = index == 1;
        var key = Key(index, "value");
        var value = state.Get(entry.PageName, key, 62d);
        return VStack(10,
            new ProgressBarElement(value, 0, 100, indeterminate).Width(360).Height(18),
            indeterminate
                ? Text("Working…", 12, foreground: palette.Muted)
                : HStack(10,
                    ActionButton("−", () => changeDemo(entry.PageName, key, Math.Max(0, value - 10)), palette),
                    Text($"{value:0}%", 13, FontWeights.SemiBold, palette.Text).VerticalAlignment(VerticalAlignment.Center),
                    ActionButton("+", () => changeDemo(entry.PageName, key, Math.Min(100, value + 10)), palette)));
    }

    private static Element ToolTipPreview(GalleryPalette palette) =>
        VStack(8,
            WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.ContentControl.Content), "Hover for a hint"),
                    Set(nameof(System.Windows.FrameworkElement.ToolTip), "This ToolTip is assigned from C#."),
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(12, 7, 12, 7)),
                    Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                    Set(nameof(System.Windows.Controls.Control.Background), palette.Surface)
                ]),
            Text("Move the pointer over the button.", 12, foreground: palette.Muted));

    private static Element ClipboardPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "clipboard");
        var message = state.Get(entry.PageName, key, "Try the clipboard action.");
        var action = index switch
        {
            0 => "Copy text",
            1 => "Paste text",
            2 => "Clear clipboard",
            3 => "Check formats",
            4 => "Copy image",
            _ => "Paste image"
        };
        void Run()
        {
            try
            {
                var result = index switch
                {
                    0 => CopyClipboardText(),
                    1 => Clipboard.ContainsText() ? "Pasted: " + Clipboard.GetText() : "No text is available.",
                    2 => ClearClipboard(),
                    3 => "Text: " + Clipboard.ContainsText() + " · Image: " + Clipboard.ContainsImage(),
                    4 => CopyClipboardImage(),
                    _ => Clipboard.ContainsImage() ? "Image data is available." : "No image is available."
                };
                changeDemo(entry.PageName, key, result);
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                changeDemo(entry.PageName, key, "Clipboard is currently unavailable.");
            }
        }

        return VStack(10,
            ActionButton(action, Run, palette, primary: true),
            Text(message, 12, foreground: palette.Muted, wrapping: TextWrapping.Wrap));

        string CopyClipboardText()
        {
            const string sampleText = "Avaron.UI.Reactor · C# · .NET 11";
            Clipboard.SetText(sampleText);
            return "Copied: " + sampleText;
        }

        string ClearClipboard()
        {
            Clipboard.Clear();
            return "Clipboard cleared.";
        }

        string CopyClipboardImage()
        {
            var image = LoadImage("Assets/win11-dashboard.light.png");
            if (image is null)
            {
                return "The sample image could not be loaded.";
            }

            Clipboard.SetImage(image);
            return "Sample image copied to the clipboard.";
        }
    }

    private static Element FileDialogPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "dialog");
        var message = state.Get(entry.PageName, key, "No dialog has been opened.");
        void OpenDialog()
        {
            try
            {
                string? selected = index switch
                {
                    0 => OpenSingleFile(),
                    1 => OpenMultipleFiles(),
                    2 => SaveFile(),
                    _ => OpenFolder()
                };
                changeDemo(entry.PageName, key, selected ?? "Dialog cancelled.");
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                changeDemo(entry.PageName, key, "The dialog could not be opened.");
            }
        }

        var action = index switch
        {
            0 => "Choose a file…",
            1 => "Choose files…",
            2 => "Save as…",
            _ => "Choose a folder…"
        };
        return VStack(10,
            ActionButton(action, OpenDialog, palette, primary: true),
            Text(message, 12, foreground: palette.Muted, wrapping: TextWrapping.Wrap));

        static string? OpenSingleFile()
        {
            var dialog = new OpenFileDialog { Title = "Pick a file" };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        static string? OpenMultipleFiles()
        {
            var dialog = new OpenFileDialog { Title = "Pick files", Multiselect = true };
            return dialog.ShowDialog() == true ? string.Join(Environment.NewLine, dialog.FileNames) : null;
        }

        static string? SaveFile()
        {
            var dialog = new SaveFileDialog { Title = "Save a file", FileName = "reactor-sample.txt" };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        static string? OpenFolder()
        {
            var dialog = new OpenFolderDialog { Title = "Pick a folder", Multiselect = false };
            return dialog.ShowDialog() == true ? dialog.FolderName : null;
        }
    }

    private static Element MessageBoxPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "messagebox");
        var result = state.Get(entry.PageName, key, "Choose an example to open a native MessageBox.");
        var label = index switch
        {
            0 => "Show simple message",
            1 => "Show custom title",
            2 => "Show default choice",
            3 => "Show Yes / No",
            4 => "Show icon variants",
            _ => "Show status messages"
        };
        void Show()
        {
            var icon = index switch
            {
                4 => MessageBoxImage.Question,
                5 => MessageBoxImage.Warning,
                _ => MessageBoxImage.Information
            };
            var buttons = index switch
            {
                2 or 3 => MessageBoxButton.YesNo,
                4 => MessageBoxButton.YesNoCancel,
                _ => MessageBoxButton.OK
            };
            var response = MessageBox.Show(
                index == 1 ? "This is a C# Reactor sample." : "The Gallery is running with Reactor-rendered pages.",
                index == 1 ? "Avaron.UI.Reactor" : "MessageBox sample",
                buttons,
                icon,
                index == 2 ? MessageBoxResult.No : MessageBoxResult.OK);
            changeDemo(entry.PageName, key, "Result: " + response);
        }

        return VStack(10,
            ActionButton(label, Show, palette, primary: true),
            Text(result, 12, foreground: palette.Muted, wrapping: TextWrapping.Wrap));
    }
    private static Element HyperlinkPreview(GalleryPalette palette)
    {
        var link = new Uri("https://github.com/");
        var hyperlink = new WpfInlineSpec(
            typeof(Hyperlink),
            Properties:
            [
                Set(nameof(Hyperlink.NavigateUri), link),
                Set(nameof(Hyperlink.Foreground), palette.Accent),
                Set(nameof(Hyperlink.TextDecorations), TextDecorations.Underline)
            ],
            Children: [new WpfInlineSpec(typeof(Run), "Open the project website")],
            Events:
            [
                new WpfInlineEventHandler(nameof(Hyperlink.RequestNavigate), (_, args) =>
                {
                    if (args is RequestNavigateEventArgs request)
                    {
                        request.Handled = true;
                        Process.Start(new ProcessStartInfo(request.Uri.AbsoluteUri) { UseShellExecute = true });
                    }
                })
            ]);
        return VStack(8,
            WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.TextBlock.FontSize), 15d),
                    Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text)
                ],
                inlines: [new WpfInlineSpec(typeof(Run), "A Reactor-rendered "), hyperlink]),
            Text("The link's RequestNavigate handler is attached from C#.", 12, foreground: palette.Muted));
    }

    private static Element LabelPreview(
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo,
        GalleryEntry entry)
    {
        if (index == 1)
        {
            var key = Key(index, "text");
            var value = state.Get(entry.PageName, key, "hello@reactor.dev");
            return VStack(8,
                WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.ContentControl.Content), "Email address"),
                        Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                        Set(nameof(System.Windows.Controls.Control.FontWeight), FontWeights.SemiBold)
                    ]),
                new TextBoxElement(value, next => changeDemo(entry.PageName, key, next), Background: palette.Surface, Foreground: palette.Text, Padding: new Thickness(8))
                    .Width(300));
        }

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
            properties:
            [
                Set(nameof(System.Windows.Controls.ContentControl.Content), "A label rendered by a Reactor node."),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8))
            ]);
    }

    private static Element PasswordPreview(GalleryPalette palette) =>
        VStack(8,
            WpfNativeControlBuilder.Create<System.Windows.Controls.PasswordBox>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.PasswordBox.Password), "reactor-demo"),
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8)),
                    Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                    Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                    Set(nameof(System.Windows.FrameworkElement.MinWidth), 250d)
                ]),
            Text("The password is masked by the native PasswordBox.", 12, foreground: palette.Muted));

    private static Element RichTextPreview(GalleryPalette palette)
    {
        var document = new FlowDocument(
            new Paragraph(
                new Run("RichTextBox document created in C# ")
                {
                    Foreground = palette.Text,
                    FontSize = 14
                })
            {
                Margin = new Thickness(4)
            });
        return WpfNativeControlBuilder.Create<System.Windows.Controls.RichTextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.RichTextBox.Document), document),
                Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.Control.BorderBrush), palette.Border),
                Set(nameof(System.Windows.FrameworkElement.Width), 420d),
                Set(nameof(System.Windows.FrameworkElement.Height), 120d)
            ]);
    }
    private static Element TypographyPreview(string pageName, int index, GalleryPalette palette)
    {
        if (StringComparer.Ordinal.Equals(pageName, "TypographyPage"))
        {
            return VStack(5,
                Text("Display · Avaron", 31, FontWeights.SemiBold, palette.Text),
                Text("Title · Reactor components", 23, FontWeights.SemiBold, palette.Text),
                Text("Subtitle · Declarative WPF", 18, FontWeights.Medium, palette.Text),
                Text("Body · Compose immutable element trees in C#.", 14, foreground: palette.Text),
                Text("Caption · Avaron.UI.Reactor", 12, foreground: palette.Muted));
        }

        return index switch
        {
            1 => Text("This TextBlock uses the Gallery's C#-defined typography resources.", 18, FontWeights.SemiBold, palette.Text),
            2 => HStack(0,
                Text("Inline ", 15, foreground: palette.Text),
                Text("Reactor ", 15, FontWeights.Bold, palette.Accent),
                Text("text", 15, foreground: palette.Text)),
            3 => Text("Text wrapping is part of the immutable Reactor element configuration. This sentence is intentionally long enough to wrap inside the preview area.", 14, foreground: palette.Text, wrapping: TextWrapping.Wrap),
            _ => Text("Avaron.UI.Reactor creates this TextBlock from C#.", 15, foreground: palette.Text)
        };
    }

    private static Element TextBoxPreview(
        GalleryEntry entry,
        int index,
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = Key(index, "text");
        var value = state.Get(entry.PageName, key, index == 1 ? "reactor@example.com" : "Edit this Reactor-rendered text.");
        if (index == 2)
        {
            return VStack(8,
                WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
                    properties:
                    [
                        Set(nameof(System.Windows.Controls.TextBox.Text), value),
                        Set(nameof(System.Windows.Controls.TextBox.AcceptsReturn), true),
                        Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.Wrap),
                        Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8)),
                        Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                        Set(nameof(System.Windows.Controls.Control.Background), palette.Surface),
                        Set(nameof(System.Windows.FrameworkElement.Width), 360d),
                        Set(nameof(System.Windows.FrameworkElement.Height), 100d)
                    ],
                    events:
                    [
                        WpfNativeControlBuilder.On<System.Windows.Controls.TextBox, TextChangedEventArgs>("TextChanged", (control, _) =>
                            changeDemo(entry.PageName, key, control.Text))
                    ]),
                Text("Multi-line input updates the component state.", 12, foreground: palette.Muted));
        }

        return VStack(8,
            new TextBoxElement(value, next => changeDemo(entry.PageName, key, next), Background: palette.Surface, Foreground: palette.Text, Padding: new Thickness(9))
                .Width(340),
            Text("Current value: " + value, 12, foreground: palette.Muted, wrapping: TextWrapping.Wrap));
    }

    private static Element ImagePreview(GalleryPalette palette)
    {
        var image = LoadImage("Assets/win11-dashboard.light.png");
        return image is null
            ? GenericGuide(new GalleryEntry { Title = "Image", Description = "The local sample image could not be loaded." }, palette)
            : WpfNativeControlBuilder.Create<System.Windows.Controls.Image>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Image.Source), image),
                    Set(nameof(System.Windows.Controls.Image.Stretch), Stretch.Uniform),
                    Set(nameof(System.Windows.FrameworkElement.Width), 520d),
                    Set(nameof(System.Windows.FrameworkElement.Height), 220d),
                    Set(nameof(System.Windows.FrameworkElement.SnapsToDevicePixels), true)
                ]);
    }

    private static Element GeometryPreview(GalleryPalette palette) =>
        HStack(14,
            GeometryTile("2", new CornerRadius(2), palette),
            GeometryTile("8", new CornerRadius(8), palette),
            GeometryTile("16", new CornerRadius(16), palette),
            GeometryTile("Pill", new CornerRadius(30), palette));

    private static Element GeometryTile(string label, CornerRadius radius, GalleryPalette palette) =>
        Border(Text(label, 14, FontWeights.SemiBold, palette.Accent, alignment: TextAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center),
            background: palette.AccentSoft,
            borderBrush: palette.Accent,
            borderThickness: new Thickness(1),
            cornerRadius: radius,
            padding: new Thickness(22, 14, 22, 14));

    private static Element WhatsNewPreview(int index, GalleryPalette palette)
    {
        if (index == 1)
        {
            var colors = new[] { "#073B78", "#0A4E9B", "#1268D3", "#4B91E8", "#8BB8F1", "#C8DDF8" };
            return HStack(0, colors.Select(color => Border(null, background: BrushOf(color), padding: new Thickness(20, 22, 20, 22))).ToArray());
        }

        if (index == 2)
        {
            return VStack(8,
                Text("-->", 17, FontWeights.Normal, palette.Text),
                Text("<!--", 17, FontWeights.Normal, palette.Text),
                Text("<--", 17, FontWeights.Normal, palette.Text));
        }

        return GridPreview(2, palette);
    }

    private static Element ColorGuide(GalleryPalette palette)
    {
        var swatches = new (string Name, Brush Color)[]
        {
            ("Window", palette.Window), ("Surface", palette.Surface), ("Accent", palette.Accent),
            ("Accent soft", palette.AccentSoft), ("Border", palette.Border), ("Muted", palette.Muted)
        };
        return Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, GridLength.Auto],
            swatches.Select((swatch, index) => Border(
                    VStack(8,
                        Border(null, background: swatch.Color, cornerRadius: new CornerRadius(6)).Height(48),
                        Text(swatch.Name, 12, FontWeights.SemiBold, palette.Text)),
                    background: palette.Surface,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(10),
                    padding: new Thickness(12))
                .GridCell(index / 3, index % 3)
                .Margin(new Thickness(index % 3 == 0 ? 0 : 6, 0, index % 3 == 2 ? 0 : 6, 12)))
                .Cast<Element?>().ToArray());
    }

    private static Element SpacingGuide(GalleryPalette palette) =>
        VStack(12,
            Text("Reactor layouts use explicit margins and stack spacing.", 14, foreground: palette.Text),
            Border(Text("8 px spacing", 12, FontWeights.SemiBold, palette.Text), background: palette.AccentSoft, padding: new Thickness(10)),
            Border(Text("16 px spacing", 12, FontWeights.SemiBold, palette.Text), background: palette.AccentSoft, padding: new Thickness(18)),
            Border(Text("24 px spacing", 12, FontWeights.SemiBold, palette.Text), background: palette.AccentSoft, padding: new Thickness(26)));

    private static Element IconGuide(GalleryPalette palette)
    {
        var icons = new[] { "\uE80F", "\uE8A5", "\uE713", "\uE721", "\uE74D", "\uE72B", "\uE76C", "\uE894" };
        return Grid(
            Enumerable.Repeat(new GridLength(1, GridUnitType.Star), 4).ToArray(),
            [GridLength.Auto, GridLength.Auto],
            icons.Select((icon, index) => Border(
                    VStack(8, Glyph(icon, palette.Accent, 23), Text("U+" + ((int)icon[0]).ToString("X4"), 11, foreground: palette.Muted, alignment: TextAlignment.Center)),
                    background: palette.Surface,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1),
                    cornerRadius: new CornerRadius(8),
                    padding: new Thickness(12))
                .GridCell(index / 4, index % 4)
                .Margin(new Thickness(index % 4 == 0 ? 0 : 5, 0, index % 4 == 3 ? 0 : 5, 10)))
                .Cast<Element?>().ToArray());
    }

    private static Element GenericGuide(GalleryEntry entry, GalleryPalette palette) =>
        EmptyState(entry.Title, string.IsNullOrWhiteSpace(entry.Description)
            ? "This page is built from Reactor elements."
            : entry.Description, palette);
    private static Element UserDashboardPage(
        GalleryPalette palette,
        GalleryDemoState state,
        Action<string, string, object?> changeDemo)
    {
        var key = "filter";
        var filter = state.Get("UserDashboardPage", key, "");
        var rows = new[]
        {
            ("Amelia Parker", "Design", "Online"),
            ("Noah Williams", "Engineering", "Away"),
            ("Sofia Chen", "Product", "Online"),
            ("Lucas Martin", "Engineering", "Offline")
        }.Where(row => string.IsNullOrWhiteSpace(filter) || row.Item1.Contains(filter, StringComparison.OrdinalIgnoreCase) || row.Item2.Contains(filter, StringComparison.OrdinalIgnoreCase));

        var tableRows = rows.Select((row, index) => Border(
                Grid(
                    [new GridLength(1.2, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(110)],
                    [GridLength.Auto],
                    Text(row.Item1, 13, FontWeights.SemiBold, palette.Text).GridCell(0, 0),
                    Text(row.Item2, 13, foreground: palette.Muted).GridCell(0, 1),
                    Badge(row.Item3, row.Item3 == "Online" ? palette.AccentSoft : palette.SurfaceAlt, row.Item3 == "Online" ? palette.Accent : palette.Muted).GridCell(0, 2)),
                background: index % 2 == 0 ? palette.Surface : palette.SurfaceAlt,
                padding: new Thickness(12))).ToArray();

        var tableHeader = Grid(
            [new GridLength(1.2, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(110)],
            [GridLength.Auto],
            Text("Name", 12, FontWeights.Bold, palette.Muted).GridCell(0, 0),
            Text("Team", 12, FontWeights.Bold, palette.Muted).GridCell(0, 1),
            Text("Status", 12, FontWeights.Bold, palette.Muted).GridCell(0, 2)).GridCell(0, 0);
        var tableChildren = new Element?[] { tableHeader }
            .Concat(tableRows.Select((row, index) => row.GridCell(index + 1, 0)))
            .ToArray();

        return VStack(18,
            PageHeading("User Dashboard", "A sample dashboard composed entirely from Reactor controls and layout elements.", palette),
            Grid(
                [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
                [GridLength.Auto],
                MetricCard("Active users", "2,418", "+12% this month", palette).GridCell(0, 0),
                MetricCard("Projects", "36", "8 in progress", palette).GridCell(0, 1),
                MetricCard("Tasks complete", "84%", "Across all teams", palette).GridCell(0, 2)),
            Border(
                VStack(12,
                    HStack(12,
                        Text("Team members", 18, FontWeights.SemiBold, palette.Text),
                        new TextBoxElement(filter, value => changeDemo("UserDashboardPage", key, value), Background: palette.Surface, Foreground: palette.Text, Padding: new Thickness(8))
                            .Width(240)),
                    Grid([new GridLength(1, GridUnitType.Star)], Enumerable.Repeat(GridLength.Auto, tableRows.Length + 1).ToArray(), tableChildren)),
                background: palette.Surface,
                borderBrush: palette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(18)));
    }

    private static Element EmptyState(string title, string description, GalleryPalette palette) =>
        Border(
            VStack(10,
                Glyph("\uE8A5", palette.Accent, 25),
                Text(title, 17, FontWeights.SemiBold, palette.Text),
                Text(description, 13, foreground: palette.Muted, wrapping: TextWrapping.Wrap)),
            background: palette.SurfaceAlt,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(22));

    private static Element PageHeading(string title, string subtitle, GalleryPalette palette) =>
        VStack(7,
            Text(title, 27, FontWeights.Bold, palette.Text),
            Text(subtitle, 14, foreground: palette.Muted, wrapping: TextWrapping.Wrap));

    private static Element MetricCard(string label, string value, string detail, GalleryPalette palette) =>
        Border(
            VStack(8,
                Text(label, 12, FontWeights.SemiBold, palette.Muted),
                Text(value, 25, FontWeights.Bold, palette.Text),
                Text(detail, 12, foreground: palette.Accent, wrapping: TextWrapping.Wrap)),
            background: palette.Surface,
            borderBrush: palette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(17));

    private static Element Badge(string label, Brush background, Brush foreground) =>
        Border(Text(label, 11, FontWeights.SemiBold, foreground, TextWrapping.NoWrap, TextAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center),
            background: background,
            cornerRadius: new CornerRadius(20),
            padding: new Thickness(10, 5, 10, 5));

    private static Element ActionButton(string label, Action onClick, GalleryPalette palette, bool primary = false)
    {
        var background = primary ? palette.Accent : palette.Surface;
        var foreground = primary ? Brushes.White : palette.Text;
        return WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Control.Background), background),
                    Set(nameof(System.Windows.Controls.Control.Foreground), foreground),
                    Set(nameof(System.Windows.Controls.Control.BorderBrush), primary ? palette.Accent : palette.Border),
                    Set(nameof(System.Windows.Controls.Control.BorderThickness), new Thickness(1)),
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(13, 7, 13, 7)),
                    Set(nameof(System.Windows.Controls.Control.HorizontalContentAlignment), HorizontalAlignment.Center),
                    Set(nameof(System.Windows.Controls.Control.VerticalContentAlignment), VerticalAlignment.Center),
                    Set("AutomationProperties.Name", label)
                ],
                children: [Text(label, 13, FontWeights.SemiBold, foreground, TextWrapping.NoWrap, TextAlignment.Center)],
                events:
                [
                    WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) => onClick())
                ])
            .MinWidth(82)
            .VerticalAlignment(VerticalAlignment.Center);
    }

    private static Element Glyph(string value, Brush foreground, double size) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), value),
                Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Segoe Fluent Icons")),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), size),
                Set(nameof(System.Windows.Controls.TextBlock.FontWeight), FontWeights.Normal),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
                Set(nameof(System.Windows.Controls.TextBlock.TextAlignment), TextAlignment.Center),
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.NoWrap),
                Set(nameof(System.Windows.Controls.TextBlock.VerticalAlignment), VerticalAlignment.Center)
            ]);

    private static TextBlockElement Text(
        string text,
        double fontSize = 14,
        FontWeight? weight = null,
        Brush? foreground = null,
        TextWrapping wrapping = TextWrapping.Wrap,
        TextAlignment alignment = TextAlignment.Left) =>
        new(text, fontSize, weight, foreground, wrapping, alignment);

    private static WpfNamedProperty Set(string name, object? value) =>
        WpfNativeControlBuilder.Set(name, value);

    private static string Key(int index, string name) => $"{index}:{name}";

    private static BitmapImage? LoadImage(string relativePath)
    {
        try
        {
            var path = GalleryCatalog.ResolveImagePath(relativePath);
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri($"pack://application:,,,/{path}", UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            if (image.CanFreeze)
            {
                image.Freeze();
            }

            return image;
        }
        catch (Exception exception) when (exception is IOException or UriFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static SolidColorBrush BrushOf(string value)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)!);
        brush.Freeze();
        return brush;
    }

    private sealed class PreviewWindowComponent : Component
    {
        private readonly GalleryPalette _palette;

        public PreviewWindowComponent(GalleryPalette palette) => _palette = palette;

        public override Element Render() =>
            Border(
                VStack(12,
                    Text("NavigationWindow content", 22, FontWeights.Bold, _palette.Text),
                    Text("This child view is supplied by a ReactorHost.", 14, foreground: _palette.Muted),
                    Badge("C# · Reactor", _palette.AccentSoft, _palette.Accent)),
                background: _palette.Surface,
                padding: new Thickness(24));
    }
}
