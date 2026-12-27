using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Gallery;

internal static partial class GalleryPages
{
    private static Element AlignedSamplePage(
        GalleryEntry entry,
        IReadOnlyList<GalleryCodeSample> samples,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var cards = samples
            .Select((sample, index) => AlignedSampleCard(entry, sample, index, palette, demoState, changeDemo))
            .ToArray();

        return AlignedPageFrame(
            PageTitle(entry),
            string.Empty,
            VStack(0, cards),
            palette,
            headerBottomMargin: 32,
            supplementalHeader: StringComparer.Ordinal.Equals(entry.PageName, "ClipboardPage")
                ? ClipboardNotice(palette)
                : null);
    }

    private static Element AlignedSampleCard(
        GalleryEntry entry,
        GalleryCodeSample sample,
        int index,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo)
    {
        var preview = BuildPreview(entry, sample, index, palette, demoState, changeDemo);
        return AlignedControlExample(sample.Header, preview, sample.Code, palette)
            .Margin(AlignedSampleMargin(entry.PageName, index));
    }

    private static Thickness AlignedSampleMargin(string pageName, int index)
    {
        if (StringComparer.Ordinal.Equals(pageName, "GeometryPage"))
        {
            return new Thickness(0);
        }

        if (index == 0)
        {
            return new Thickness(10);
        }

        return (pageName, index) switch
        {
            ("ButtonPage", 1) => new Thickness(10, 32, 10, 10),
            ("ButtonPage", 2) => new Thickness(10, 32, 10, 10),
            ("ButtonPage", >= 3) => new Thickness(0, 32, 0, 0),
            ("RadioButtonPage", _) => new Thickness(10, 36, 10, 10),
            ("ListBoxPage", 1) => new Thickness(10, 36, 10, 10),
            ("ListViewPage", 1) => new Thickness(10, 36, 10, 10),
            ("ListViewPage", >= 2) => new Thickness(10, 36, 10, 10),
            ("CanvasPage", 1) => new Thickness(0),
            ("CalendarPage", _) => new Thickness(10),
            ("DatePickerPage", _) => new Thickness(10),
            ("LabelPage", _) => new Thickness(10, 36, 10, 10),
            ("TextBlockPage", _) => new Thickness(10, 36, 10, 10),
            ("TextBoxPage", _) => new Thickness(10, 36, 10, 10),
            ("CheckBoxPage", _) => new Thickness(10, 32, 10, 10),
            ("ComboBoxPage", _) => new Thickness(10, 32, 10, 10),
            ("SliderPage", _) => new Thickness(10, 32, 10, 10),
            ("ProgressBarPage", 1) => new Thickness(10, 32, 10, 10),
            ("ClipboardPage", _) => new Thickness(10, 32, 10, 10),
            ("FileAndFolderDialogsPage", _) => new Thickness(10, 32, 10, 10),
            ("MessageBoxPage", _) => new Thickness(10, 32, 10, 10),
            _ => new Thickness(10)
        };
    }

    private static Element AlignedControlExample(
        string? header,
        Element example,
        string code,
        GalleryPalette palette,
        Thickness? margin = null)
    {
        var headerText = string.IsNullOrWhiteSpace(header)
            ? null
            : Text(header, 14, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 10));

        var sourceHeader = Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [GridLength.Auto],
            Text("C#", 14, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 5))
                .GridCell(0, 0),
            CopyCodeButton(code, palette).GridCell(0, 1));

        var sourceCode = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBox.Text), code.TrimEnd()),
                Set(nameof(System.Windows.Controls.TextBox.IsReadOnly), true),
                Set(nameof(System.Windows.Controls.TextBox.AcceptsReturn), true),
                Set(nameof(System.Windows.Controls.TextBox.AcceptsTab), true),
                Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.Wrap),
                Set(nameof(System.Windows.Controls.TextBox.FontFamily), new FontFamily("Cascadia Code")),
                Set(nameof(System.Windows.Controls.TextBox.FontSize), 12d),
                Set(nameof(System.Windows.Controls.TextBox.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.TextBox.Background), Brushes.Transparent),
                Set(nameof(System.Windows.Controls.TextBox.BorderBrush), Brushes.Transparent),
                Set(nameof(System.Windows.Controls.TextBox.BorderThickness), new Thickness(0)),
                Set(nameof(System.Windows.Controls.TextBox.Padding), new Thickness(0)),
                Set(nameof(TextBoxBase.VerticalScrollBarVisibility), ScrollBarVisibility.Disabled),
                Set(nameof(TextBoxBase.HorizontalScrollBarVisibility), ScrollBarVisibility.Disabled)
            ]);

        var sourceExpander = WpfNativeControlBuilder.Create<System.Windows.Controls.Expander>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Expander.IsExpanded), false),
                Set("AutomationProperties.Name", $"View Source Code for {header ?? "example"}")
            ],
            header: Text("Source code", 14, foreground: palette.Text),
            children: [VStack(0, sourceHeader, sourceCode)]);

        var baseBackground = Application.Current?.TryFindResource("SolidBackgroundFillColorBaseBrush") as Brush ?? palette.Surface;
        return VStack(0,
                headerText,
                Border(
                    example,
                    background: baseBackground,
                    borderBrush: palette.Border,
                    borderThickness: new Thickness(1, 1, 1, 0),
                    cornerRadius: new CornerRadius(8, 8, 0, 0),
                    padding: new Thickness(16)),
                sourceExpander)
            .Margin(margin ?? new Thickness(2, 10, 2, 10));
    }

    private static Element CopyCodeButton(string code, GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8)),
                Set("AutomationProperties.Name", "Copy C# Code"),
                Set("ToolTip", "Copy to clipboard")
            ],
            children: [Glyph("\uE8C8", palette.Text, 16)],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                {
                    try
                    {
                        Clipboard.SetText(code);
                    }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                        // Clipboard access can be temporarily unavailable to other processes.
                    }
                })
            ]);

    private static Element AlignedCategoryPage(GalleryEntry entry, GalleryPalette palette, Action<string> navigate)
    {
        var tiles = CatalogTiles(entry.Items, palette, navigate, new Thickness(-2, 10, 10, 10));
        return AlignedPageFrame(
            PageTitle(entry),
            PageDescription(entry),
            tiles,
            palette,
            headerBottomMargin: 50);
    }

    private static Element AlignedAllControlsPage(GalleryPalette palette, Action<string> navigate)
    {
        var entries = GalleryCatalog.Entries
            .Where(static entry => !StringComparer.Ordinal.Equals(entry.UniqueId, "Samples"))
            .SelectMany(static entry => entry.Items)
            .ToArray();

        return AlignedPageFrame(
            "All Controls",
            string.Empty,
            CatalogTiles(entries, palette, navigate, new Thickness(-2, 10, 10, 10)),
            palette,
            headerBottomMargin: 50);
    }

    private static Element AlignedPageFrame(
        string title,
        string description,
        Element content,
        GalleryPalette palette,
        double headerBottomMargin = 32,
        double scrollBottomMargin = 24,
        bool horizontalScroll = false,
        Element? supplementalHeader = null)
    {
        var headerMetricAdjustment = string.IsNullOrWhiteSpace(description) ? 4 : 3;
        var heading = AlignedPageHeading(title, description, palette)
            .Margin(new Thickness(0, 0, 0, headerBottomMargin + headerMetricAdjustment))
            .GridCell(0, 0);

        var scrollProperties = new List<WpfNamedProperty>
        {
            Set(nameof(System.Windows.Controls.ScrollViewer.Padding), new Thickness(0, 0, 24, 0)),
            Set(nameof(System.Windows.Controls.ScrollViewer.VerticalScrollBarVisibility), ScrollBarVisibility.Auto)
        };
        if (horizontalScroll)
        {
            scrollProperties.Add(Set(nameof(System.Windows.Controls.ScrollViewer.HorizontalScrollBarVisibility), ScrollBarVisibility.Auto));
        }

        var scroll = WpfNativeControlBuilder.Create<System.Windows.Controls.ScrollViewer>(
                properties: scrollProperties,
                children: [content.Margin(new Thickness(0, 0, 0, 24))])
            .Margin(new Thickness(0, 0, 0, scrollBottomMargin))
            .GridCell(supplementalHeader is null ? 1 : 2, 0);

        var rows = supplementalHeader is null
            ? new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star) }
            : new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star) };
        var children = new List<Element?>
        {
            heading,
            supplementalHeader?.Margin(new Thickness(0, 0, 0, 16)).GridCell(1, 0),
            scroll
        };
        if (supplementalHeader is null)
        {
            children.RemoveAt(1);
        }

        return Grid(
            [new GridLength(1, GridUnitType.Star)],
            rows,
            children.ToArray());
    }

    private static Element ClipboardNotice(GalleryPalette palette)
    {
        var infoLink = new WpfInlineSpec(
            typeof(System.Windows.Documents.Hyperlink),
            Properties:
            [
                Set(nameof(System.Windows.Documents.Hyperlink.NavigateUri), new Uri("https://learn.microsoft.com/en-us/dotnet/desktop/winforms/migration/clipboard-dataobject-net10")),
                Set(nameof(System.Windows.Documents.Hyperlink.Foreground), palette.Accent)
            ],
            Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), "here")],
            Events:
            [
                new WpfInlineEventHandler(nameof(System.Windows.Documents.Hyperlink.RequestNavigate), (_, args) =>
                {
                    if (args is RequestNavigateEventArgs request)
                    {
                        request.Handled = true;
                        Process.Start(new ProcessStartInfo(request.Uri.AbsoluteUri) { UseShellExecute = true });
                    }
                })
            ]);
        var noticeText = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                Set(nameof(System.Windows.FrameworkElement.VerticalAlignment), VerticalAlignment.Center)
            ],
            inlines:
            [
                new WpfInlineSpec(typeof(System.Windows.Documents.Run), "Note:",
                    Properties: [Set(nameof(System.Windows.Documents.Run.FontWeight), FontWeights.SemiBold)]),
                new WpfInlineSpec(typeof(System.Windows.Documents.Run), " Since .NET 9, few of the Clipboard APIs have become obsolete. For more information please read "),
                infoLink,
                new WpfInlineSpec(typeof(System.Windows.Documents.Run), ".")
            ]);

        return WpfNativeControlBuilder.Create<System.Windows.Controls.Border>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Border.Background), ThemeBrush("SubtleFillColorSecondaryBrush", palette.SurfaceAlt)),
                Set(nameof(System.Windows.Controls.Border.BorderBrush), ThemeBrush("AccentFillColorDefaultBrush", palette.Accent)),
                Set(nameof(System.Windows.Controls.Border.BorderThickness), new Thickness(1)),
                Set(nameof(System.Windows.Controls.Border.CornerRadius), new CornerRadius(4)),
                Set(nameof(System.Windows.Controls.Border.Padding), new Thickness(16, 12, 16, 12))
            ],
            children:
            [
                Grid(
                    [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
                    [GridLength.Auto],
                    Glyph("\uE946", palette.Accent, 16)
                        .Margin(new Thickness(0, 2, 12, 0))
                        .VerticalAlignment(VerticalAlignment.Top)
                        .GridCell(0, 0),
                    noticeText.GridCell(0, 1))
            ]);
    }

    private static Element AlignedFixedPageFrame(
        string title,
        string description,
        Element content,
        GalleryPalette palette,
        double headerBottomMargin = 32) =>
        Grid(
            [new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            AlignedPageHeading(title, description, palette)
                .Margin(new Thickness(0, 0, 0, headerBottomMargin +
                    (string.IsNullOrWhiteSpace(description) ? 4 : 3)))
                .GridCell(0, 0),
            content.GridCell(1, 0))
            .Margin(new Thickness(0, 0, 0, 10));

    private static Element AlignedPageHeading(string title, string description, GalleryPalette palette)
    {
        var titleText = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), title),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 28d),
                Set(nameof(System.Windows.Controls.TextBlock.FontWeight), FontWeights.SemiBold),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
                Set(nameof(UIElement.Focusable), false)
            ]);

        var titleLabel = WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                Set(nameof(System.Windows.Controls.Control.Foreground), palette.Text),
                Set("AutomationProperties.Name", title + " Page"),
                Set("AutomationProperties.HeadingLevel", System.Windows.Automation.AutomationHeadingLevel.Level1),
                Set(nameof(UIElement.Focusable), true),
                Set("KeyboardNavigation.IsTabStop", true),
                Set("KeyboardNavigation.TabIndex", 0)
            ],
            children: [titleText])
            .WithKey("page-heading:" + title);

        var descriptionLabel = string.IsNullOrWhiteSpace(description)
            ? null
            : WpfNativeControlBuilder.Create<System.Windows.Controls.Label>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(0)),
                    Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(0, 5, 0, 0)),
                    Set("AutomationProperties.Name", description),
                    Set("AutomationProperties.HeadingLevel", System.Windows.Automation.AutomationHeadingLevel.Level2),
                    Set(nameof(UIElement.Focusable), true),
                    Set("KeyboardNavigation.IsTabStop", true),
                    Set("KeyboardNavigation.TabIndex", 1)
                ],
                children:
                [
                    WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(properties:
                    [
                        Set(nameof(System.Windows.Controls.TextBlock.Text), description),
                        Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                        Set(nameof(System.Windows.Controls.TextBlock.FontWeight), FontWeights.Normal),
                        Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                        Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
                        Set(nameof(UIElement.Focusable), false)
                    ])
                ]);

        return VStack(0, titleLabel, descriptionLabel);
    }

    private static string PageTitle(GalleryEntry entry) => entry.PageName switch
    {
        "WhatsNewPage" => "What's new in WPF",
        "MediaPage" => "Media Controls",
        "NavigationWindowPage" => "Navigation Window",
        "FileAndFolderDialogsPage" => "File and Folder Dialogs",
        "StatusAndInfoPage" => "Status & Info",
        _ => entry.Title
    };

    private static string PageDescription(GalleryEntry entry) => entry.PageName switch
    {
        "WhatsNewPage" => "Discover all the new features, enhancements and APIs introduced in WPF",
        "DesignGuidancePage" => "Design guidelines on how to use colors, typography, and icons in your app.",
        "SamplesPage" => "Sample pages for common scenarios",
        "BasicInputPage" => "Controls for getting user input",
        "CollectionsPage" => "Controls for collection presentation",
        "DateAndTimePage" => "Controls for date and calendar",
        "LayoutPage" => "Controls for layouting",
        "NavigationPage" => "Controls for navigation and actions",
        "StatusAndInfoPage" => "Controls to show progress and extra information",
        "TextPage" => "Controls for displaying and editing text",
        "SystemPage" => "System-level controls and dialogs",
        "MediaPage" => "Controls for media presentation",
        "ColorsPage" => "Guide showing how to use colors in your app",
        "TypographyPage" => "Guide showing how to use typography in your app",
        "SpacingPage" => "Guide showing how to use spacing in your app",
        "IconsPage" => "Guide showing how to use icons in your application.",
        _ => string.Empty
    };

    private static Brush ThemeBrush(string key, Brush fallback) =>
        string.IsNullOrWhiteSpace(key)
            ? fallback
            : Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private static Thickness ThemeThickness(string key, Thickness fallback) =>
        Application.Current?.TryFindResource(key) is Thickness value ? value : fallback;

    private static CornerRadius ThemeCornerRadius(string key, CornerRadius fallback) =>
        Application.Current?.TryFindResource(key) is CornerRadius value ? value : fallback;

    private static Element AlignedSettingsPage(
        GalleryPalette palette,
        ThemeMode themeMode,
        Action<ThemeMode> setThemeMode)
    {
        var selectedThemeIndex = themeMode == ThemeMode.Light
            ? 0
            : themeMode == ThemeMode.Dark
                ? 1
                : 2;
        var themeOptions = new[] { "Light", "Dark", "Use system setting" };
        var themePicker = WpfNativeControlBuilder.Create<System.Windows.Controls.ComboBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.MinWidth), 200d),
                Set(nameof(System.Windows.Controls.Control.HorizontalAlignment), HorizontalAlignment.Right),
                Set(nameof(System.Windows.Controls.ItemsControl.ItemsSource), themeOptions),
                Set(nameof(System.Windows.Controls.Primitives.Selector.SelectedIndex), selectedThemeIndex),
                Set("AutomationProperties.Name", "Change ThemeMode"),
                Set(nameof(System.Windows.FrameworkElement.Margin), new Thickness(10))
            ],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, RoutedEventArgs>("Loaded", (control, _) =>
                    control.SelectedIndex = selectedThemeIndex),
                WpfNativeControlBuilder.On<System.Windows.Controls.ComboBox, SelectionChangedEventArgs>("SelectionChanged", (control, _) =>
                {
                    var next = control.SelectedIndex switch
                    {
                        0 => ThemeMode.Light,
                        1 => ThemeMode.Dark,
                        _ => ThemeMode.System
                    };
                    if (next != themeMode)
                    {
                        setThemeMode(next);
                    }
                })
            ]);

        var themeCard = WpfNativeControlBuilder.Create<System.Windows.Controls.Border>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Border.Background), new WpfResourceValue("ExpanderHeaderBackground", IsDynamic: true)),
                Set(nameof(System.Windows.Controls.Border.BorderBrush), new WpfResourceValue("ExpanderHeaderBorderBrush", IsDynamic: true)),
                Set(nameof(System.Windows.Controls.Border.BorderThickness), ThemeThickness("ExpanderBorderThemeThickness", new Thickness(1))),
                Set(nameof(System.Windows.Controls.Border.CornerRadius), ThemeCornerRadius("ControlCornerRadius", new CornerRadius(4))),
                Set(nameof(System.Windows.Controls.Border.Padding), ThemeThickness("ExpanderPadding", new Thickness(8)) )
            ],
            children:
            [
                Grid(
                    [GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto],
                    [GridLength.Auto],
                    Glyph("\uE790", palette.Text, 20)
                        .Width(20)
                        .Height(20)
                        .Margin(new Thickness(10, 5, 10, 5))
                        .GridCell(0, 0),
                    VStack(0,
                        Text("App theme", 14, foreground: palette.Text),
                        OpacityText("Select which app theme to display", 12, palette.Text, 0.8))
                        .Margin(new Thickness(12))
                        .GridCell(0, 1),
                    themePicker.GridCell(0, 2))
            ])
            .Margin(new Thickness(0, 0, 0, 20));

        var aboutHeader = Grid(
            [GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto],
            GalleryImage("Assets/AppIcons/WPFGallery_48px.png")
                .Width(20)
                .Height(20)
                .Margin(new Thickness(10, 5, 10, 5))
                .GridCell(0, 0),
            VStack(0,
                Text("WPF Gallery", 14, foreground: palette.Text),
                OpacityText("© 2025 Microsoft. All rights reserved.", 12, palette.Text, 0.8))
                .Margin(new Thickness(12))
                .GridCell(0, 1));

        var about = WpfNativeControlBuilder.Create<System.Windows.Controls.Expander>(
            properties: [Set("AutomationProperties.Name", "WPF Gallery Preview")],
            header: aboutHeader,
            children: [AboutSettingsContent(palette)]);

        var body = VStack(0,
            Text("Appearance & behavior", 14, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(10)),
            themeCard,
            Text("About", 14, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(10)),
            about);

        return AlignedPageFrame("Settings", string.Empty, body, palette, headerBottomMargin: 40);
    }

    private static Element AboutSettingsContent(GalleryPalette palette)
    {
        var cloneTextBox = WpfNativeControlBuilder.Create<System.Windows.Controls.TextBox>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBox.Text), "git clone https://github.com/microsoft/WPF-Samples.git"),
                Set(nameof(System.Windows.Controls.TextBox.IsReadOnly), true),
                Set(nameof(System.Windows.Controls.TextBox.TextWrapping), TextWrapping.Wrap),
                Set(nameof(System.Windows.Controls.TextBox.Background), Brushes.Transparent),
                Set(nameof(System.Windows.Controls.TextBox.BorderBrush), Brushes.Transparent),
                Set(nameof(System.Windows.Controls.TextBox.BorderThickness), new Thickness(0)),
                Set(nameof(System.Windows.Controls.TextBox.Padding), new Thickness(0)),
                Set("KeyboardNavigation.IsTabStop", false)
            ]);

        var dependencyLinks = VStack(4,
            Text("Dependencies and References", 14, foreground: palette.Text)
                .Margin(new Thickness(0, 0, 0, 8)),
            TextLink("CommunityToolkit.Mvvm", "https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/", palette),
            TextLink("Microsoft.Extensions.DependencyInjection", "https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection", palette),
            TextLink("Microsoft.Extensions.Hosting", "https://learn.microsoft.com/dotnet/core/extensions/generic-host", palette));

        var legal = VStack(4,
            Text("THIS CODE AND INFORMATION IS PROVIDED ‘AS IS’ WITHOUT WARRANTY OF ANY KIND, EITHER EXPRESSED OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE IMPLIED WARRANTIES OF MERCHANTABILITY AND/OR FITNESS FOR A PARTICULAR PURPOSE.",
                    14,
                    foreground: palette.Text,
                    wrapping: TextWrapping.Wrap)
                .Margin(new Thickness(0, 0, 0, 8)),
            TextLink("Microsoft Services Agreement", "https://www.microsoft.com/servicesagreement", palette),
            TextLink("Microsoft Privacy Statement", "https://privacy.microsoft.com/privacystatement", palette));

        var issueButton = WpfNativeControlBuilder.Create<System.Windows.Controls.Button>(
            properties:
            [
                Set(nameof(System.Windows.Controls.Control.Style), Application.Current?.TryFindResource("CompactBorderlessButtonStyle")),
                Set(nameof(System.Windows.Controls.Control.Padding), new Thickness(8)),
                Set("AutomationProperties.Name", "Open Issues"),
                Set("ToolTip", "Open Issues")
            ],
            children: [Glyph("\uE8A7", palette.Text, 16)],
            events:
            [
                WpfNativeControlBuilder.On<System.Windows.Controls.Button, RoutedEventArgs>("Click", (_, _) =>
                    OpenExternal("https://github.com/microsoft/WPF-Samples/issues"))
            ]);

        var details = VStack(0,
            SettingsDividerRow("To clone this repository", cloneTextBox, palette),
            SettingsDividerRow("File a bug or request a new sample", issueButton, palette),
            SettingsIndentedSection(dependencyLinks, palette),
            SettingsIndentedSection(legal, palette, isLast: true));
        return Border(details, padding: new Thickness(48, 0, 16, 0));
    }

    private static Element SettingsDividerRow(string label, Element value, GalleryPalette palette) =>
        Border(
            Grid(
                [new GridLength(1, GridUnitType.Star), GridLength.Auto],
                [GridLength.Auto],
                Text(label, 14, foreground: palette.Text).GridCell(0, 0),
                value.GridCell(0, 1)),
            borderBrush: ThemeBrush("ExpanderHeaderBorderBrush", palette.Border),
            borderThickness: new Thickness(0, 0, 0, 1),
            padding: new Thickness(0, 16, 16, 16));

    private static Element SettingsIndentedSection(Element content, GalleryPalette palette, bool isLast = false) =>
        Border(
            content,
            borderBrush: ThemeBrush("ExpanderHeaderBorderBrush", palette.Border),
            borderThickness: isLast ? new Thickness(0) : new Thickness(0, 0, 0, 1),
            padding: new Thickness(0, 16, 16, 16));

    private static Element TextLink(string text, string url, GalleryPalette palette) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Margin), new Thickness(0, 4, 0, 4)),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text)
            ],
            inlines:
            [
                new WpfInlineSpec(
                    typeof(System.Windows.Documents.Hyperlink),
                    Properties: [Set(nameof(System.Windows.Documents.Hyperlink.NavigateUri), new Uri(url))],
                    Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: text)],
                    Events: [ExternalLinkHandler()])
            ]);

    private static Element OpacityText(string text, double fontSize, Brush foreground, double opacity) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), text),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), fontSize),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
                Set(nameof(System.Windows.Controls.TextBlock.Opacity), opacity)
            ]);

    private static void OpenExternal(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private static WpfInlineEventHandler ExternalLinkHandler() =>
        new(nameof(System.Windows.Documents.Hyperlink.RequestNavigate), (_, args) =>
        {
            if (args is RequestNavigateEventArgs requestArgs)
            {
                OpenExternal(requestArgs.Uri.AbsoluteUri);
                requestArgs.Handled = true;
            }
        });

    private static Element AlignedWhatsNewPage(
        GalleryEntry entry,
        GalleryPalette palette,
        GalleryDemoState demoState,
        Action<string, string, object?> changeDemo,
        Action<string> navigate)
    {
        var samples = GalleryCodeSampleCatalog.ForPage(entry.PageName);
        var gridSample = samples.ElementAtOrDefault(0);
        var accentSample = samples.ElementAtOrDefault(1);
        var ligatureSample = samples.ElementAtOrDefault(2);

        var body = VStack(0,
            Text(".NET 10", 28, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            Text("New and Enhanced Fluent Styles", 20, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "Fluent styles for remaining PresentationFramework controls have been added in .NET 10, including GridSplitter, GridView, GroupBox, Label, Frame, NavigationWindow, etc. "),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "Apart from the added styles, styles for many other controls like text input controls, DataGrid, Expander have been updated to eliminate various issues like right-to-left layout, same height for various input controls, etc."),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "See the "),
                    new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "Recently Added")]),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: " section on the Home page to see the complete list of added samples."),
                    new WpfInlineSpec(typeof(LineBreak))
                ],
                palette,
                new Thickness(0, 0, 0, 12)),
            Text("Grid Shorthand Syntax", 20, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            Text("The WPF Grid supports a shorthand syntax for defining row and column sizes using the RowDefinitions and ColumnDefinitions attribute. Values are comma‑separated and follow the same rules as the longhand RowDefinition and ColumnDefinition declarations. The new syntax comes with the XAML Hot Reload support.",
                    14,
                    foreground: palette.Text,
                    wrapping: TextWrapping.Wrap)
                .Margin(new Thickness(0, 0, 0, 12)),
            gridSample is null
                ? null
                : AlignedControlExample(
                    "Grid Shorthand Syntax Sample",
                    WhatsNewGridExample(palette),
                    gridSample.Code,
                    palette,
                    new Thickness(2, 10, 2, 24)),
            Text("Extended MessageBox Options", 20, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "MessageBox in WPF calls into the Win32 API for displaying the message dialog box, however some of the options provided by the API was not exposed till now. Thanks to the help from the community we have exposed those options and results in WPF's Messagebox API, allowing developers to make full use of MessageBox in WPF without calling the Win32 API directly. Take a look at the API proposal for complete details on what is added : "),
                    LinkInline("[API Proposal]: Make additional MessageBoxButton and MessageBoxResult values available", "https://github.com/dotnet/wpf/issues/9613"),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "Head over to the "),
                    LinkInline("MessageBox sample", "https://gallery.local/MessageBox", () => navigate("MessageBox")),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: " for details on how to use the MessageBox in WPF.")
                ],
                palette,
                new Thickness(0, 0, 0, 12)),
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "See "),
                    LinkInline("What's New in WPF for .NET 10", "https://learn.microsoft.com/en-in/dotnet/desktop/wpf/whats-new/net100"),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: " for more details.")
                ],
                palette,
                new Thickness(0, 12, 0, 24)),
            Text(".NET 9", 28, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            Text("Accent colors as SystemColors", 20, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 0, 0, 12)),
            Text("Since Windows 10, Accent Color became a cornerstone for visual styling, enhancing consistency across apps by aligning with the system theme. The latest introduction of AccentColors and corresponding brushes in SystemColors simplifies this process for WPF developers, offering them direct access to system accent colors and their variations.",
                    14,
                    foreground: palette.Text,
                    wrapping: TextWrapping.Wrap)
                .Margin(new Thickness(0, 0, 0, 12)),
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "NOTE : ")]),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "In HighContrast mode, all the AccentColor brushes and colors have the same value, and we won't see a difference in the brushes.")
                ],
                palette,
                new Thickness(0, 0, 0, 12)),
            accentSample is null
                ? null
                : AlignedControlExample("AccentColor API", AccentColorExample(), accentSample.Code, palette,
                    new Thickness(2, 10, 2, 10)),
            Text("[ Experimental ] ThemeMode API", 20, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 24, 0, 12)),
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "This experimental API enables easy switching between Fluent Themes in WPF applications, improving user experience and accessibility. This experimental API, available at both the Application and Window level, allows developers to dynamically toggle between Light, Dark, System, or None (Default) themes, offering greater flexibility in adapting app visuals."),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "Since the API is experimental, the usage of ThemeMode from code-behind is a bit restricted. To use ThemeMode from code-behind, the developer either needs to configure the project to ignore the "),
                    new WpfInlineSpec(typeof(Bold), Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: " WPF0001 ")]),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "warning for the project or suppress the warning where needed."),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(LineBreak)),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "See "),
                    LinkInline("Using Fluent theme in WPF in .NET 9", "https://aka.ms/wpf-fluentdoc"),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: " for more information.")
                ],
                palette,
                new Thickness(0, 0, 0, 12)),
            Text("Hyphen based ligature support", 20, FontWeights.SemiBold, palette.Text)
                .Margin(new Thickness(0, 24, 0, 12)),
            Text("Based on the WPF community feedback, we have now fixed the issue with Hyphen based ligatures not working in WPF.",
                    14,
                    foreground: palette.Text,
                    wrapping: TextWrapping.Wrap)
                .Margin(new Thickness(0, 0, 0, 12)),
            ligatureSample is null
                ? null
                : AlignedControlExample("Hyphen based ligature example", LigatureExample(palette), ligatureSample.Code,
                    palette, new Thickness(2, 10, 2, 10)),
            RichTextBlock(
                [
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: "See "),
                    LinkInline("What's New in WPF for .NET 9", "https://learn.microsoft.com/en-in/dotnet/desktop/wpf/whats-new/net90"),
                    new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: " for more details.")
                ],
                palette,
                new Thickness(0, 24, 0, 12)));

        return AlignedPageFrame(PageTitle(entry), PageDescription(entry), body, palette, headerBottomMargin: 32);
    }

    private static Element WhatsNewGridExample(GalleryPalette palette)
    {
        var children = new Element?[]
        {
            Text("Sl. No.", 14, FontWeights.Bold, palette.Text)
                .Margin(new Thickness(0, 0, 10, 0))
                .GridCell(0, 0),
            Text("Name", 14, FontWeights.Bold, palette.Text).GridCell(0, 1),
            Text("Description", 14, FontWeights.Bold, palette.Text).GridCell(0, 2),
            Text("1", 14, foreground: palette.Text).GridCell(1, 0),
            Text("Rectangle", 14, foreground: palette.Text).GridCell(1, 1).Margin(new Thickness(0, 0, 10, 0)),
            Text("Quadrilateral where all the adjacent sides form a right angle.", 14, foreground: palette.Text).GridCell(1, 2),
            Text("2", 14, foreground: palette.Text).GridCell(2, 0),
            Text("Circle", 14, foreground: palette.Text).GridCell(2, 1),
            Text("Set of all points that are equidistant from a fixed point.", 14, foreground: palette.Text).GridCell(2, 2)
        };
        return Grid(
            [GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, GridLength.Auto, GridLength.Auto],
            children)
            .HorizontalAlignment(HorizontalAlignment.Left);
    }

    private static Element AccentColorExample()
    {
        var keys = new object[]
        {
            SystemColors.AccentColorDark3BrushKey,
            SystemColors.AccentColorDark2BrushKey,
            SystemColors.AccentColorDark1BrushKey,
            SystemColors.AccentColorBrushKey,
            SystemColors.AccentColorLight1BrushKey,
            SystemColors.AccentColorLight2BrushKey,
            SystemColors.AccentColorLight3BrushKey
        };

        return HStack(0, keys.Select((key, index) =>
        {
            var radius = index switch
            {
                0 => new CornerRadius(2, 0, 0, 2),
                6 => new CornerRadius(0, 2, 2, 0),
                _ => new CornerRadius(0)
            };
            return WpfNativeControlBuilder.Create<System.Windows.Controls.Border>(
                properties:
                [
                    Set(nameof(System.Windows.Controls.Border.Width), 30d),
                    Set(nameof(System.Windows.Controls.Border.Height), 50d),
                    Set(nameof(System.Windows.Controls.Border.CornerRadius), radius),
                    Set(nameof(System.Windows.Controls.Border.Background), new WpfResourceValue(key, IsDynamic: true))
                ]);
        }).ToArray());
    }

    private static Element LigatureExample(GalleryPalette palette) =>
        HStack(0,
            MonoText("-->", palette.Text, new Thickness(0, 0, 16, 0)),
            MonoText("<!--", palette.Text, new Thickness(0, 0, 16, 0)),
            MonoText("<--", palette.Text, new Thickness(0)));

    private static Element MonoText(string text, Brush foreground, Thickness margin) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.Text), text),
                Set(nameof(System.Windows.Controls.TextBlock.FontFamily), new FontFamily("Cascadia Code")),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), foreground),
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.NoWrap),
                Set(nameof(System.Windows.Controls.TextBlock.Margin), margin)
            ]);

    private static Element RichTextBlock(
        IReadOnlyList<WpfInlineSpec> inlines,
        GalleryPalette palette,
        Thickness margin) =>
        WpfNativeControlBuilder.Create<System.Windows.Controls.TextBlock>(
            properties:
            [
                Set(nameof(System.Windows.Controls.TextBlock.TextWrapping), TextWrapping.Wrap),
                Set(nameof(System.Windows.Controls.TextBlock.Foreground), palette.Text),
                Set(nameof(System.Windows.Controls.TextBlock.FontSize), 14d),
                Set(nameof(System.Windows.Controls.TextBlock.Margin), margin)
            ],
            inlines: inlines);

    private static WpfInlineSpec LinkInline(string text, string url, Action? onNavigate = null) =>
        new(
            typeof(System.Windows.Documents.Hyperlink),
            Properties: [Set(nameof(System.Windows.Documents.Hyperlink.NavigateUri), new Uri(url))],
            Children: [new WpfInlineSpec(typeof(System.Windows.Documents.Run), Text: text)],
            Events:
            [
                new WpfInlineEventHandler(nameof(System.Windows.Documents.Hyperlink.RequestNavigate), (_, args) =>
                {
                    if (onNavigate is not null)
                    {
                        onNavigate();
                        if (args is RequestNavigateEventArgs requestArgs)
                        {
                            requestArgs.Handled = true;
                        }
                    }
                    else if (args is RequestNavigateEventArgs requestArgs)
                    {
                        OpenExternal(requestArgs.Uri.AbsoluteUri);
                        requestArgs.Handled = true;
                    }
                })
            ]);
}
