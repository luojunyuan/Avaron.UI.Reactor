using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using Avaron.UI.Reactor;
using Microsoft.Win32;
using static Avaron.UI.Reactor.Factories;
using Native = Avaron.UI.Reactor.GeneratedWpfFactories;

namespace Avaron.UI.Reactor.Gallery;

internal static class GalleryPages
{
    private static readonly Dictionary<string, BitmapImage> ImageCache = new(StringComparer.OrdinalIgnoreCase);

    public static Element Build(GalleryEntry? entry, GalleryDemoState state, Action<string> navigate)
    {
        GalleryPalette.SetDarkTheme(state.DarkTheme);
        if (entry is null)
        {
            return BuildSettings(state);
        }

        return entry.PageName switch
        {
            "DashboardPage" => BuildDashboard(state, navigate),
            "WhatsNewPage" => BuildWhatsNew(navigate),
            "AllSamplesPage" => BuildAllControls(navigate),
            "DesignGuidancePage" or "SamplesPage" or "BasicInputPage" or "CollectionsPage" or
            "DateAndTimePage" or "LayoutPage" or "MediaPage" or "NavigationPage" or "StatusAndInfoPage" or
                "TextPage" or "SystemPage" => BuildCategory(entry, navigate),
            _ => BuildControlPage(entry, state)
        };
    }

    private static Element BuildDashboard(GalleryDemoState state, Action<string> navigate)
    {
        var categories = GalleryCatalog.Entries
            .Where(static entry => entry.Items.Count > 0 && entry.UniqueId is not "Samples" and not "Design Guidance")
            .Select(entry => CategoryCard(entry, navigate))
            .ToArray();
        var hero = Border(
            Grid(
                [new GridLength(1, GridUnitType.Star), GridLength.Auto],
                [GridLength.Auto, GridLength.Auto],
                VStack(12,
                    Badge("CODE ONLY • NATIVE WPF"),
                    Heading("Explore every part of WPF.") with { Foreground = GalleryPalette.Ink },
                    TextBlock("Browse the complete WPF Gallery catalog, try each control, and inspect the live examples. Every screen is rendered from immutable Avaron UI Reactor elements.")
                        with { Foreground = GalleryPalette.Muted, TextWrapping = TextWrapping.Wrap },
                    HStack(10,
                        Native.WpfButton(content: "Browse all controls", onClick: (_, _) => navigate("All Controls"),
                            background: GalleryPalette.Accent, foreground: Brushes.White,
                            padding: new Thickness(14, 9, 14, 9)),
                        Native.WpfButton(content: "What's new", onClick: (_, _) => navigate("What's New"),
                            background: GalleryPalette.AccentWash, foreground: GalleryPalette.Accent,
                            padding: new Thickness(14, 9, 14, 9))))
                    .GridCell(0, 0)
                    .Margin(new Thickness(0, 0, 28, 0)),
                Image("Assets/win11-dashboard.png")
                    .Width(260)
                    .Height(180)
                    .GridCell(0, 1)
                    .VerticalAlignment(VerticalAlignment.Center),
                HStack(22,
                    Metric(".NET", "11 Windows"),
                    Metric("Controls", GalleryCatalog.Pages.Count(entry => entry.Items.Count == 0 && entry.PageName is not "DashboardPage" and not "WhatsNewPage" and not "SettingsPage").ToString()),
                    Metric("UI source", "C# only"))
                    .GridCell(1, 0, columnSpan: 2)
                    .Margin(new Thickness(0, 28, 0, 0))),
            background: state.DarkTheme ? GalleryPalette.DarkSurface : Brushes.White,
            borderBrush: state.DarkTheme ? GalleryPalette.DarkBorder : GalleryPalette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(18),
            padding: new Thickness(28));

        return VStack(28,
            hero,
            SectionHeading("Browse by category", "Explore all sample pages from the Microsoft WPF Gallery."),
            Native.WpfWrapPanel(children: categories, orientation: Orientation.Horizontal, itemWidth: 252, itemHeight: 190),
            SectionHeading("Interactive sample", "The slider, progress bar, input and button share component state."),
            DemoCard(
                VStack(14,
                    HStack(12,
                        Native.WpfTextBlock(text: $"Hello, {state.Name}", fontSize: 18, fontWeight: FontWeights.SemiBold),
                        Native.WpfButton(content: $"Clicked {state.ClickCount} times",
                            onClick: (_, _) => state.SetClickCount(state.ClickCount + 1),
                            background: GalleryPalette.Accent, foreground: Brushes.White,
                            padding: new Thickness(12, 8, 12, 8))),
                    Native.WpfTextBox(text: state.Name,
                        onTextChanged: (control, _) => state.SetName(control.Text),
                        padding: new Thickness(9, 6, 9, 6)),
                    Native.WpfSlider(minimum: 0, maximum: 100, value: state.SliderValue,
                        onValueChanged: (control, args) => state.SetSliderValue(args.NewValue)),
                    Native.WpfProgressBar(minimum: 0, maximum: 100, value: state.SliderValue, height: 12))));
    }

    private static Element BuildWhatsNew(Action<string> navigate)
    {
        var entries = GalleryCatalog.Pages
            .Where(static entry => entry.IsNew || entry.IsUpdated)
            .Where(static entry => entry.Items.Count == 0)
            .ToArray();
        if (entries.Length == 0)
        {
            entries = GalleryCatalog.Pages.Where(static entry => entry.Items.Count == 0).Take(12).ToArray();
        }

        return PageFrame("What's New", "Recently added and updated controls and samples.",
            VStack(24,
                Notice("The source catalog marks new and updated pages. Select a card to open its interactive sample."),
                Native.WpfWrapPanel(children: entries.Select(entry => PageCard(entry, navigate)).ToArray(),
                    orientation: Orientation.Horizontal, itemWidth: 270, itemHeight: 184)));
    }

    private static Element BuildAllControls(Action<string> navigate)
    {
        var entries = GalleryCatalog.Entries
            .Where(static category => category.UniqueId is not "Home" and not "What's New" and not "Samples" and not "All Controls")
            .SelectMany(static category => category.Items)
            .ToArray();

        return PageFrame("All Controls", "A complete index of the controls, layout panels, and system features in the Microsoft WPF Gallery.",
            VStack(24,
                TextBlock($"{entries.Length} sample pages") with { Foreground = GalleryPalette.Muted },
                Native.WpfWrapPanel(children: entries.Select(entry => PageCard(entry, navigate)).ToArray(),
                    orientation: Orientation.Horizontal, itemWidth: 270, itemHeight: 184)));
    }

    private static Element BuildCategory(GalleryEntry category, Action<string> navigate)
    {
        var cards = category.Items.Select(entry => PageCard(entry, navigate)).ToArray();
        return PageFrame(category.Title, category.Description,
            VStack(24,
                Native.WpfWrapPanel(children: cards, orientation: Orientation.Horizontal, itemWidth: 270, itemHeight: 184),
                Notice($"{category.Items.Count} examples in this section. Select a card to open its live WPF sample.")));
    }

    private static Element BuildControlPage(GalleryEntry entry, GalleryDemoState state)
    {
        var sample = BuildSample(entry, state);
        var code = BuildCodeSample(entry.PageName);
        var content = VStack(22,
            DemoCard(VStack(12,
                HStack(12,
                    Native.WpfTextBlock(text: "LIVE SAMPLE", fontSize: 11, fontWeight: FontWeights.Bold,
                        foreground: GalleryPalette.Accent),
                    entry.IsNew ? Badge("NEW") : entry.IsUpdated ? Badge("UPDATED") : Spacer(1)),
                sample)),
            DemoCard(VStack(10,
                SectionHeading("About this example", entry.Description),
                TextBlock("This page is built with WPF controls created and reconciled by Avaron UI Reactor. Interact with the sample to see the current component state."),
                TextBlock($"Source page: {entry.PageName}") with { Foreground = GalleryPalette.Muted })),
            DemoCard(VStack(10,
                SectionHeading("C# example", "Elements are immutable records. The host keeps native WPF controls synchronized with each render."),
                CodePanel(code))));

        return PageFrame(entry.Title, entry.Description, content, LoadImageIfAvailable(entry.ImagePath));
    }

    private static Element BuildSettings(GalleryDemoState state) =>
        PageFrame("Settings", "Change the Gallery appearance.",
            VStack(20,
                DemoCard(VStack(12,
                    SectionHeading("Appearance", "The theme setting is held as component state."),
                    Native.WpfCheckBox(content: "Use dark theme", isChecked: state.DarkTheme,
                        onChecked: (_, _) => state.SetDarkTheme(true),
                        onUnchecked: (_, _) => state.SetDarkTheme(false)),
                    TextBlock(state.DarkTheme ? "Dark theme enabled." : "Light theme enabled.") with { Foreground = GalleryPalette.Muted })),
                DemoCard(VStack(8,
                    SectionHeading("About", "WPF Gallery recreated with Avaron UI Reactor."),
                    TextBlock("The gallery catalog and image assets are derived from the pinned Microsoft WPF-Samples commit.")))));

    private static Element BuildSample(GalleryEntry entry, GalleryDemoState state) => entry.PageName switch
    {
        "ButtonPage" => VStack(12,
            Native.WpfButton(content: $"Click count: {state.ClickCount}",
                onClick: (_, _) => state.SetClickCount(state.ClickCount + 1),
                background: GalleryPalette.Accent, foreground: Brushes.White, padding: new Thickness(14, 9, 14, 9)),
            Native.WpfButton(content: "Disabled button", isEnabled: false),
            TextBlock("Buttons raise Click events and update component state.")),
        "CheckBoxPage" => VStack(10,
            Native.WpfCheckBox(content: "Enable notifications", isChecked: state.IsChecked,
                onChecked: (_, _) => state.SetIsChecked(true), onUnchecked: (_, _) => state.SetIsChecked(false)),
            TextBlock(state.IsChecked ? "Notifications are enabled." : "Notifications are paused.")),
        "ComboBoxPage" => VStack(10,
            Native.WpfComboBox(itemsSource: new[] { "WPF", "WinUI", "Avaron UI Reactor", "Windows Forms" },
                selectedIndex: state.SelectedIndex,
                onSelectionChanged: (control, _) => state.SetSelectedIndex(Math.Max(0, control.SelectedIndex)))
                .Width(280),
            TextBlock($"Selected item index: {state.SelectedIndex}")),
        "RadioButtonPage" => VStack(8,
            RadioOption("WPF", state), RadioOption("WinUI", state), RadioOption("Windows Forms", state),
            TextBlock($"Current choice: {state.SelectedRadio}") with { Foreground = GalleryPalette.Muted }),
        "SliderPage" => VStack(12,
            HStack(12, TextBlock("Value"), TextBlock($"{state.SliderValue:0}%") with { Foreground = GalleryPalette.Accent }),
            Native.WpfSlider(minimum: 0, maximum: 100, value: state.SliderValue,
                tickFrequency: 10, isSnapToTickEnabled: true,
                onValueChanged: (_, args) => state.SetSliderValue(args.NewValue)),
            Native.WpfProgressBar(minimum: 0, maximum: 100, value: state.SliderValue, height: 12)),
        "DataGridPage" => Native.WpfDataGrid(
            itemsSource: SampleRows,
            autoGenerateColumns: true,
            isReadOnly: true,
            canUserAddRows: false,
            headersVisibility: DataGridHeadersVisibility.Column,
            height: 220),
        "ListBoxPage" => VStack(10,
            Native.WpfListBox(itemsSource: Frameworks, selectedIndex: state.SelectedIndex,
                onSelectionChanged: (control, _) => state.SetSelectedIndex(Math.Max(0, control.SelectedIndex)))
                .Height(164),
            TextBlock($"Selected index: {state.SelectedIndex}")),
        "ListViewPage" => VStack(10,
            Native.WpfListView(itemsSource: SampleRows, selectedIndex: state.SelectedIndex,
                onSelectionChanged: (control, _) => state.SetSelectedIndex(Math.Max(0, control.SelectedIndex)))
                .Height(210),
            TextBlock($"Selected row: {state.SelectedIndex + 1}")),
        "TreeViewPage" => Native.WpfTreeView(
            children: TreeSample(),
            onSelectedItemChanged: (_, args) =>
            {
                if (args.NewValue is TreeViewItem item && item.Header is string header)
                {
                    state.SetName(header);
                }
            }).Height(220),
        "CalendarPage" => VStack(10,
            Native.WpfCalendar(selectedDate: state.SelectedDate,
                onSelectedDatesChanged: (control, _) => state.SetSelectedDate(control.SelectedDate),
                selectionMode: CalendarSelectionMode.SingleDate).Height(270),
            TextBlock(state.SelectedDate?.ToString("D") ?? "No date selected")),
        "DatePickerPage" => VStack(10,
            Native.WpfDatePicker(selectedDate: state.SelectedDate,
                onSelectedDateChanged: (control, _) => state.SetSelectedDate(control.SelectedDate)),
            TextBlock(state.SelectedDate?.ToString("D") ?? "Choose a date")),
        "BorderPage" => Native.WpfBorder(
            children: [Border(VStack(8,
                SubHeading("Border content"),
                TextBlock("Background, brush, thickness, padding, and corner radius are WPF dependency properties.")),
                padding: new Thickness(18))],
            background: GalleryPalette.AccentWash,
            borderBrush: GalleryPalette.Accent,
            borderThickness: new Thickness(2),
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(10)),
        "ExpanderPage" => Native.WpfExpander(
            children: [VStack(10,
                TextBlock("The Expander keeps its content in the visual tree and toggles visibility when opened."),
                Native.WpfButton(content: "Action in expanded content", onClick: (_, _) => state.SetClickCount(state.ClickCount + 1)))],
            header: "Expand to see additional content",
            isExpanded: true,
            expandDirection: ExpandDirection.Down),
        "GridPage" => Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, GridLength.Auto],
            Swatch("Row 1 • Column 1", GalleryPalette.AccentWash).GridCell(0, 0).Margin(6),
            Swatch("Row 1 • Column 2", GalleryPalette.BlueWash).GridCell(0, 1).Margin(6),
            Swatch("Row 2 • Column 1", GalleryPalette.MintWash).GridCell(1, 0).Margin(6),
            Swatch("Row 2 • Column 2", GalleryPalette.GoldWash).GridCell(1, 1).Margin(6)),
        "GridSplitterPage" => Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(8), new GridLength(1, GridUnitType.Star)],
            [new GridLength(160)],
            Swatch("Left column", GalleryPalette.BlueWash).GridCell(0, 0).Margin(4),
            Native.WpfGridSplitter(width: 8, horizontalAlignment: HorizontalAlignment.Stretch,
                verticalAlignment: VerticalAlignment.Stretch, resizeDirection: GridResizeDirection.Columns,
                showsPreview: true).GridCell(0, 1),
            Swatch("Right column", GalleryPalette.MintWash).GridCell(0, 2).Margin(4)),
        "GroupBoxPage" => Native.WpfGroupBox(
            children: [VStack(8,
                Native.WpfCheckBox(content: "First option", isChecked: true),
                Native.WpfCheckBox(content: "Second option"))],
            header: "Grouped options",
            padding: new Thickness(14)),
        "ResizeGripPage" => VStack(12,
            TextBlock("A ResizeGrip is normally placed in the lower-right corner of a resizable Window."),
            HStack(14,
                Swatch("Resizable window corner", GalleryPalette.BlueWash).Width(240).Height(100),
                Native.WpfResizeGrip(width: 20, height: 20, cursor: System.Windows.Input.Cursors.SizeNWSE)
                    .VerticalAlignment(VerticalAlignment.Bottom))),
        "StackPanelPage" => VStack(10,
            HStack(8, Badge("First"), Badge("Second"), Badge("Third")),
            TextBlock("The sample is a vertical StackPanel containing a horizontal StackPanel.")),
        "MenuPage" => VStack(10,
            Native.WpfMenu(children: [
                Native.WpfMenuItem(header: "File", children: [
                    Native.WpfMenuItem(header: "New", onClick: (_, _) => state.SetClickCount(state.ClickCount + 1)),
                    Native.WpfMenuItem(header: "Open…", onClick: (_, _) => state.SetClickCount(state.ClickCount + 1)),
                    Native.WpfMenuItem(header: "Exit")]),
                Native.WpfMenuItem(header: "Edit", children: [
                    Native.WpfMenuItem(header: "Copy"), Native.WpfMenuItem(header: "Paste")])]),
            TextBlock("Menu items keep their native WPF command and input behavior.")),
        "TabControlPage" => Native.WpfTabControl(
            selectedIndex: state.SelectedIndex % 3,
            onSelectionChanged: (control, _) => state.SetSelectedIndex(Math.Max(0, control.SelectedIndex)),
            children: [
                Native.WpfTabItem(header: "Overview", children: [TextBlock("This is the overview tab.")]),
                Native.WpfTabItem(header: "Details", children: [TextBlock("This is the details tab.")]),
                Native.WpfTabItem(header: "More", children: [TextBlock("This is the third tab.")])],
            height: 180),
        "FramePage" => VStack(10,
            Native.WpfButton(content: "Open window to view Frame", onClick: (_, _) => OpenFrameWindow(),
                padding: new Thickness(12, 8, 12, 8)),
            TextBlock("The sample window hosts Page 1 in a native Frame. Follow its link to Page 2, then use the Frame navigation controls to return.")),
        "NavigationWindowPage" => VStack(10,
            Native.WpfButton(content: "Open navigation window", onClick: (_, _) => OpenNavigationWindow(),
                padding: new Thickness(12, 8, 12, 8)),
            TextBlock("The window opens Page 1 and lets you navigate to Page 2 with native Back and Forward controls.")),
        "CanvasPage" => VStack(12,
            SectionHeading("Canvas inside a Viewbox", "A Canvas positions its children at explicit coordinates. The Viewbox scales the drawing to fit."),
            Native.WpfViewbox(children: [Native.WpfCanvas(children: [
                    Native.WpfPath(data: Geometry.Parse("M0,19H18V84h29v15H0V19Z"), fill: GalleryPalette.Accent),
                    Native.WpfPath(data: Geometry.Parse("M46,80H29V15H0V0H46V80Z"), fill: GalleryPalette.Accent)])
                    .Width(47).Height(123)], stretch: Stretch.Uniform)
                .Width(200).Height(200),
            CodePanel("Viewbox( Canvas( Path(...), Path(...) ) )")),
        "ImagePage" => VStack(12,
            SectionHeading("Image from a local resource", "The image is included as a WPF Resource and loaded through its pack URI."),
            Native.WpfImage(source: LoadImage("Assets/win11-dashboard.png"), stretch: Stretch.Uniform)
                .Width(420).Height(260),
            CodePanel("WpfImage(source: image, stretch: Stretch.Uniform)")),
        "ProgressBarPage" => VStack(12,
            Native.WpfProgressBar(minimum: 0, maximum: 100, value: state.SliderValue, height: 14),
            Native.WpfProgressBar(isIndeterminate: true, height: 14),
            Native.WpfSlider(minimum: 0, maximum: 100, value: state.SliderValue,
                onValueChanged: (_, args) => state.SetSliderValue(args.NewValue)),
            TextBlock("Determinate and indeterminate progress indicators.")),
        "ToolTipPage" => VStack(12,
            Native.WpfButton(content: "Hover for a tooltip", toolTip: "ToolTip content is attached to a WPF control."),
            Native.WpfToolTip(content: "A standalone ToolTip example", isOpen: true, staysOpen: true),
            TextBlock("Tooltips provide supplemental information when users pause over a control.")),
        "LabelPage" => VStack(10,
            Native.WpfLabel(content: "Name", target: null),
            Native.WpfTextBox(text: state.Name, onTextChanged: (control, _) => state.SetName(control.Text), width: 300),
            TextBlock("Labels identify another control and can expose an access key.")),
        "TextBoxPage" => VStack(10,
            Native.WpfTextBox(text: state.Name, onTextChanged: (control, _) => state.SetName(control.Text),
                width: 360, padding: new Thickness(9, 6, 9, 6)),
            Native.WpfTextBox(text: "Multi-line text", acceptsReturn: true,
                textWrapping: TextWrapping.Wrap, height: 90, width: 360,
                padding: new Thickness(8)),
            TextBlock($"You typed: {state.Name}")),
        "TextBlockPage" => VStack(8,
            Native.WpfTextBlock(text: "The quick brown fox jumps over the lazy dog.", fontSize: 22,
                fontWeight: FontWeights.SemiBold, foreground: GalleryPalette.Ink),
            Native.WpfTextBlock(text: "TextBlock supports wrapping, alignment, typography, and trimming.",
                textWrapping: TextWrapping.Wrap, foreground: GalleryPalette.Muted, width: 400)),
        "RichTextEditPage" => Native.WpfRichTextBox(
            document: CreateRichDocument(),
            isReadOnly: false,
            width: 420,
            height: 190,
            padding: new Thickness(10)),
        "PasswordBoxPage" => VStack(10,
            Native.WpfPasswordBox(maxLength: 32, passwordChar: '●',
                onPasswordChanged: (control, _) => state.SetName($"Password length: {control.Password.Length}"))
                .Width(300),
            TextBlock(state.Name)),
        "HyperlinkPage" => VStack(10,
            Native.WpfTextBlock(text: "Visit the Microsoft WPF Samples repository.",
                textWrapping: TextWrapping.Wrap),
            Native.WpfButton(content: "Open WPF-Samples on GitHub", onClick: (_, _) => OpenWebPage("https://github.com/microsoft/WPF-Samples"),
                foreground: GalleryPalette.Accent, padding: new Thickness(10, 7, 10, 7)),
            TextBlock("Hyperlinks navigate to web pages, documents, or sections within a page.")),
        "FileAndFolderDialogsPage" => VStack(10,
            Native.WpfButton(content: "Open file…", onClick: (_, _) => ShowOpenFileDialog()),
            Native.WpfButton(content: "Save file…", onClick: (_, _) => ShowSaveFileDialog()),
            TextBlock("The .NET WPF file dialogs are opened from a native button event.")),
        "MessageBoxPage" => VStack(10,
            Native.WpfButton(content: "Show information", onClick: (_, _) => MessageBox.Show("Avaron UI Reactor is rendering this sample.", "WPF Gallery", MessageBoxButton.OK, MessageBoxImage.Information)),
            Native.WpfButton(content: "Ask a question", onClick: (_, _) => MessageBox.Show("Do you like the WPF Gallery?", "Question", MessageBoxButton.YesNo, MessageBoxImage.Question)),
            TextBlock("MessageBox displays a message and optionally collects a response.")),
        "ClipboardPage" => VStack(10,
            Native.WpfButton(content: "Copy sample text", onClick: (_, _) => Clipboard.SetText("Copied from Avaron UI Reactor.")),
            Native.WpfButton(content: "Paste clipboard text", onClick: (_, _) => state.SetName(Clipboard.ContainsText() ? Clipboard.GetText() : "Clipboard is empty.")),
            TextBlock(state.Name)),
        "ColorsPage" => BuildColorsPage(state),
        "TypographyPage" => VStack(12,
            Native.WpfTextBlock(text: "Display • 28", fontSize: 28, fontWeight: FontWeights.Bold),
            Native.WpfTextBlock(text: "Title • 22", fontSize: 22, fontWeight: FontWeights.SemiBold),
            Native.WpfTextBlock(text: "Body • 16", fontSize: 16),
            Native.WpfTextBlock(text: "Caption • 12", fontSize: 12, foreground: GalleryPalette.Muted)),
        "SpacingPage" => VStack(8,
            SpacingBlock("4 px", 4), SpacingBlock("8 px", 8), SpacingBlock("16 px", 16), SpacingBlock("32 px", 32)),
        "GeometryPage" => HStack(12,
            RoundedShape("4 px", 4), RoundedShape("8 px", 8), RoundedShape("16 px", 16), RoundedShape("Pill", 50)),
        "IconsPage" => HStack(16,
            GlyphTile("E10F", "Search"), GlyphTile("E710", "Close"), GlyphTile("E72B", "Back"), GlyphTile("E713", "Settings")),
        "UserDashboardPage" => BuildUserDashboard(state),
        _ => throw new NotSupportedException($"Gallery sample page '{entry.PageName}' has no C# implementation.")
    };

    private static readonly string[] ColorSectionIds =
    [
        "TextSection", "FillSection", "StrokeSection", "BackgroundSection", "SignalSection", "HighContrastSection"
    ];

    private static readonly string[] ColorSectionLabels =
    [
        "Text", "Fill", "Stroke", "Background", "Signal", "High contrast"
    ];

    private static Element BuildColorsPage(GalleryDemoState state)
    {
        var index = Math.Clamp(state.ColorSectionIndex, 0, ColorSectionIds.Length - 1);
        return VStack(18,
            TextBlock("Color communicates meaning, highlights interaction, and gives an interface visual continuity.")
                with { TextWrapping = TextWrapping.Wrap },
            TextBlock("Choose a color role to explore its use in WPF controls.")
                with { Foreground = GalleryPalette.Muted },
            Native.WpfComboBox(itemsSource: ColorSectionLabels,
                selectedIndex: index,
                onSelectionChanged: (control, _) => state.SetColorSectionIndex(Math.Max(0, control.SelectedIndex)))
                .Width(240),
            BuildColorSection(ColorSectionIds[index], state));
    }

    private static Element BuildColorSection(string section, GalleryDemoState state) => section switch
    {
        "TextSection" => VStack(14,
            SectionHeading("Text", "Text colors indicate hierarchy, status, and interactivity."),
            ColorTokenGrid(
                ColorToken("Primary", "Headings and body copy", "#141F32", GalleryPalette.Ink),
                ColorToken("Secondary", "Supporting descriptions", "#67748A", GalleryPalette.Muted),
                ColorToken("Accent", "Links and selected content", "#5749D9", GalleryPalette.Accent),
                ColorToken("Inverse", "Text on a strong fill", "#FFFFFF", Brushes.White)),
            Native.WpfTextBlock(text: "The quick brown fox jumps over the lazy dog.", fontSize: 20,
                foreground: GalleryPalette.Ink, textWrapping: TextWrapping.Wrap)),

        "FillSection" => VStack(14,
            SectionHeading("Fill", "Control fills communicate rest, hover, pressed, selected, and disabled states."),
            DemoCard(VStack(10,
                HStack(10,
                    Native.WpfButton(content: "Default", background: GalleryPalette.AccentWash,
                        foreground: GalleryPalette.Accent, padding: new Thickness(12, 7, 12, 7)),
                    Native.WpfButton(content: "Accent", background: GalleryPalette.Accent,
                        foreground: Brushes.White, padding: new Thickness(12, 7, 12, 7))),
                Native.WpfCheckBox(content: "Toggle fill sample", isChecked: state.IsChecked,
                    onChecked: (_, _) => state.SetIsChecked(true), onUnchecked: (_, _) => state.SetIsChecked(false)),
                Native.WpfSlider(minimum: 0, maximum: 100, value: state.SliderValue,
                    onValueChanged: (_, args) => state.SetSliderValue(args.NewValue)))),
            ColorTokenGrid(
                ColorToken("Control / Default", "Rest state", "#FFFFFF", Brushes.White),
                ColorToken("Control / Secondary", "Hover state", "#F9F9F9", GalleryPalette.BlueWash),
                ColorToken("Control / Tertiary", "Pressed state", "#E8F3FF", GalleryPalette.BlueWash),
                ColorToken("Control / Disabled", "Disabled state", "#F3F3F3", GalleryPalette.Border))),

        "StrokeSection" => VStack(14,
            SectionHeading("Stroke", "Borders separate content, identify input boundaries, and show focus."),
            Native.WpfWrapPanel(children: new[]
            {
                StrokeExample("Subtle", GalleryPalette.Border, 1),
                StrokeExample("Strong", GalleryPalette.Ink, 1),
                StrokeExample("Accent", GalleryPalette.Accent, 2),
                StrokeExample("Focus", GalleryPalette.Blue, 3)
            }, orientation: Orientation.Horizontal, itemWidth: 190, itemHeight: 96)),

        "BackgroundSection" => VStack(14,
            SectionHeading("Background", "Layered backgrounds group related content and establish depth."),
            Border(VStack(10,
                SubHeading("Card on a page"),
                TextBlock("Cards keep related information together on a page."),
                Border(TextBlock("Nested surface"), background: GalleryPalette.BlueWash,
                    cornerRadius: new CornerRadius(8), padding: new Thickness(12))),
                background: GalleryPalette.CardSurface,
                borderBrush: GalleryPalette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(12),
                padding: new Thickness(18)),
            ColorTokenGrid(
                ColorToken("Page", "Main application surface", "#F6F8FC", GalleryPalette.Canvas),
                ColorToken("Card", "Grouped content surface", "#FFFFFF", GalleryPalette.CardSurface),
                ColorToken("Layer", "Nested content surface", "#E8F3FF", GalleryPalette.BlueWash))),

        "SignalSection" => VStack(14,
            SectionHeading("Signal", "Semantic colors communicate success, caution, errors, and information."),
            ColorTokenGrid(
                ColorToken("Success", "Completed or healthy", "#18865F", Brushes.Honeydew),
                ColorToken("Caution", "Needs attention", "#9A6200", Brushes.LemonChiffon),
                ColorToken("Critical", "An error or destructive action", "#B42318", Brushes.MistyRose),
                ColorToken("Information", "Helpful supporting information", "#175CD3", GalleryPalette.BlueWash)),
            Notice("Pair semantic colors with labels and icons so status remains clear without color alone.")),

        "HighContrastSection" => VStack(14,
            SectionHeading("High contrast", "High-contrast palettes keep text and controls readable across different system themes."),
            HStack(12,
                ContrastExample("Aquatic", Brushes.White, Brushes.Black, Brushes.LightSkyBlue),
                ContrastExample("Desert", Brushes.FloralWhite, Brushes.SaddleBrown, Brushes.DarkOrange)),
            Notice("Use system colors for real high-contrast support; these tiles show two example palettes.")),

        _ => throw new NotSupportedException($"Unknown design guidance section '{section}'.")
    };

    private static Element ColorTokenGrid(params Element[] tokens) =>
        Native.WpfWrapPanel(children: tokens, orientation: Orientation.Horizontal, itemWidth: 190, itemHeight: 144);

    private static Element ColorToken(string title, string description, string value, Brush color) =>
        Border(VStack(8,
            Border(null, background: color, cornerRadius: new CornerRadius(6)).Height(36),
            SubHeading(title),
            TextBlock(description) with { Foreground = GalleryPalette.Muted, TextWrapping = TextWrapping.Wrap },
            Caption(value) with { Foreground = GalleryPalette.Muted }),
            background: GalleryPalette.CardSurface,
            borderBrush: GalleryPalette.Border,
            borderThickness: new Thickness(1),
            cornerRadius: new CornerRadius(10),
            padding: new Thickness(12));

    private static Element StrokeExample(string title, Brush brush, double thickness) =>
        Border(VStack(8,
            SubHeading(title),
            TextBlock($"{thickness:0} px stroke") with { Foreground = GalleryPalette.Muted }),
            background: GalleryPalette.CardSurface,
            borderBrush: brush,
            borderThickness: new Thickness(thickness),
            cornerRadius: new CornerRadius(10),
            padding: new Thickness(12));

    private static Element ContrastExample(string title, Brush background, Brush foreground, Brush accent) =>
        Border(VStack(10,
            SubHeading(title) with { Foreground = foreground },
            TextBlock("Primary text • 4.5:1") with { Foreground = foreground },
            Native.WpfButton(content: "Selected", background: accent, foreground: background,
                padding: new Thickness(10, 6, 10, 6))),
            background: background,
            borderBrush: foreground,
            borderThickness: new Thickness(2),
            cornerRadius: new CornerRadius(10),
            padding: new Thickness(16));

    private static Element RadioOption(string value, GalleryDemoState state) =>
        Native.WpfRadioButton(
            content: value,
            groupName: "Framework",
            isChecked: StringComparer.Ordinal.Equals(state.SelectedRadio, value),
            onChecked: (_, _) => state.SetSelectedRadio(value));

    private static Element BuildUserDashboard(GalleryDemoState state) =>
        VStack(18,
            HStack(14,
                Border(Native.WpfTextBlock(text: "AL", fontSize: 20, fontWeight: FontWeights.Bold,
                    foreground: Brushes.White, textAlignment: TextAlignment.Center),
                    background: GalleryPalette.Accent, cornerRadius: new CornerRadius(32),
                    padding: new Thickness(18)),
                VStack(4,
                    SubHeading(state.Name),
                    TextBlock("Product designer • Seattle, WA") with { Foreground = GalleryPalette.Muted })),
            Native.WpfWrapPanel(children: new[] {
                MetricCard("Projects", "12", GalleryPalette.BlueWash),
                MetricCard("Tasks done", "48", GalleryPalette.MintWash),
                MetricCard("Following", "256", GalleryPalette.GoldWash)
            }, orientation: Orientation.Horizontal, itemWidth: 170, itemHeight: 100),
            DemoCard(VStack(8,
                SectionHeading("Profile", "Update the live form to change the dashboard header."),
                Native.WpfTextBox(text: state.Name, onTextChanged: (control, _) => state.SetName(control.Text), width: 320))),
            DemoCard(VStack(8,
                SectionHeading("Notifications", "Control a profile preference."),
                Native.WpfCheckBox(content: "Email me project updates", isChecked: state.IsChecked,
                    onChecked: (_, _) => state.SetIsChecked(true), onUnchecked: (_, _) => state.SetIsChecked(false)),
                TextBlock(state.IsChecked ? "Email updates are on." : "Email updates are off.") with { Foreground = GalleryPalette.Muted })));

    private static string BuildCodeSample(string pageName) => pageName switch
    {
        "ButtonPage" => "WpfButton(content: \"Save\", onClick: (_, _) => Save())",
        "TextBoxPage" => "WpfTextBox(text: name, onTextChanged: (box, _) => setName(box.Text))",
        "SliderPage" => "WpfSlider(value: volume, onValueChanged: (_, e) => setVolume(e.NewValue))",
        "DataGridPage" => "WpfDataGrid(itemsSource: rows, autoGenerateColumns: true)",
        _ => "WpfControl(children: [TextBlock(\"Hello\")])"
    };

    private static Element CategoryCard(GalleryEntry entry, Action<string> navigate) =>
        CategoryCardCore(entry, navigate);

    private static Element CategoryCardCore(GalleryEntry entry, Action<string> navigate)
    {
        var image = LoadImageIfAvailable(entry.ImagePath);
        return Native.WpfButton(
            children: [Border(VStack(12,
                HStack(12,
                    image is not null ? Native.WpfImage(source: image).Width(54).Height(54) : Spacer(54),
                    VStack(4,
                        SubHeading(entry.Title),
                        TextBlock($"{entry.Items.Count} sample pages") with { Foreground = GalleryPalette.Muted })),
                TextBlock(entry.Description) with { Foreground = GalleryPalette.Muted, TextWrapping = TextWrapping.Wrap }),
                background: GalleryPalette.CardSurface,
                borderBrush: GalleryPalette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(14),
                padding: new Thickness(16))],
            onClick: (_, _) => navigate(entry.UniqueId),
            background: Brushes.Transparent,
            borderBrush: Brushes.Transparent,
            borderThickness: new Thickness(0),
            padding: new Thickness(0),
            horizontalContentAlignment: HorizontalAlignment.Stretch,
            verticalContentAlignment: VerticalAlignment.Stretch);
    }

    private static Element PageCard(GalleryEntry entry, Action<string> navigate)
    {
        var image = LoadImageIfAvailable(entry.ImagePath);
        return Native.WpfButton(
            children: [Border(VStack(10,
                HStack(10,
                    image is not null ? Native.WpfImage(source: image).Width(56).Height(56) : Spacer(56),
                    VStack(4,
                        HStack(8,
                            SubHeading(entry.Title),
                            entry.IsNew ? Badge("NEW") : entry.IsUpdated ? Badge("UPDATED") : Spacer(1)),
                        TextBlock(entry.UniqueId) with { FontSize = 11, Foreground = GalleryPalette.Muted })),
                TextBlock(entry.Description) with { Foreground = GalleryPalette.Muted, TextWrapping = TextWrapping.Wrap }),
                background: GalleryPalette.CardSurface,
                borderBrush: GalleryPalette.Border,
                borderThickness: new Thickness(1),
                cornerRadius: new CornerRadius(14),
                padding: new Thickness(16))],
            onClick: (_, _) => navigate(entry.UniqueId),
            background: Brushes.Transparent,
            borderBrush: Brushes.Transparent,
            borderThickness: new Thickness(0),
            padding: new Thickness(0),
            horizontalContentAlignment: HorizontalAlignment.Stretch,
            verticalContentAlignment: VerticalAlignment.Stretch);
    }

    private static Element PageFrame(string title, string description, Element content, ImageSource? heroImage = null) =>
        VStack(24,
            Grid(
                [new GridLength(1, GridUnitType.Star), GridLength.Auto],
                [GridLength.Auto],
                VStack(8,
                    Native.WpfTextBlock(text: title, fontSize: 30, fontWeight: FontWeights.SemiBold,
                        foreground: GalleryPalette.Ink, textWrapping: TextWrapping.Wrap),
                    Native.WpfTextBlock(text: description, fontSize: 15,
                        foreground: GalleryPalette.Muted, textWrapping: TextWrapping.Wrap))
                    .GridCell(0, 0),
                heroImage is null ? Spacer(1).GridCell(0, 1) : Native.WpfImage(source: heroImage, stretch: Stretch.Uniform)
                    .Width(140).Height(100).GridCell(0, 1)),
            Separator(),
            content);

    private static Element SectionHeading(string title, string description) => VStack(5,
        SubHeading(title) with { Foreground = GalleryPalette.Ink },
        TextBlock(description) with { Foreground = GalleryPalette.Muted, TextWrapping = TextWrapping.Wrap });

    private static Element DemoCard(Element content) => Border(content,
        background: GalleryPalette.CardSurface,
        borderBrush: GalleryPalette.Border,
        borderThickness: new Thickness(1),
        cornerRadius: new CornerRadius(16),
        padding: new Thickness(20));

    private static Element CodePanel(string code) => Border(
        Native.WpfTextBlock(text: code, fontFamily: new FontFamily("Consolas"), fontSize: 13,
            foreground: GalleryPalette.CodeText, textWrapping: TextWrapping.Wrap),
        background: GalleryPalette.CodeBackground,
        cornerRadius: new CornerRadius(10),
        padding: new Thickness(16));

    private static Element Badge(string text) => Border(
        Native.WpfTextBlock(text: text, fontSize: 10, fontWeight: FontWeights.Bold, foreground: GalleryPalette.Accent),
        background: GalleryPalette.AccentWash,
        cornerRadius: new CornerRadius(20),
        padding: new Thickness(9, 5, 9, 5));

    private static Element Notice(string text) => Border(
        TextBlock(text) with { Foreground = GalleryPalette.Muted, TextWrapping = TextWrapping.Wrap },
        background: GalleryPalette.BlueWash,
        cornerRadius: new CornerRadius(10),
        padding: new Thickness(14));

    private static Element Metric(string label, string value) => VStack(3,
        Caption(label) with { Foreground = GalleryPalette.Muted },
        Native.WpfTextBlock(text: value, fontSize: 18, fontWeight: FontWeights.SemiBold));

    private static Element MetricCard(string label, string value, Brush surface) =>
        Border(Metric(label, value), background: surface, cornerRadius: new CornerRadius(12), padding: new Thickness(14));

    private static Element Swatch(string label, Brush color) => Border(
        VStack(8,
            Border(null, background: color, cornerRadius: new CornerRadius(8)).Height(36),
            Native.WpfTextBlock(text: label, fontWeight: FontWeights.SemiBold)),
        background: GalleryPalette.CardSurface,
        borderBrush: GalleryPalette.Border,
        borderThickness: new Thickness(1),
        cornerRadius: new CornerRadius(12),
        padding: new Thickness(12));

    private static Element SpacingBlock(string label, double spacing) =>
        Border(TextBlock(label), background: GalleryPalette.BlueWash,
            cornerRadius: new CornerRadius(6), padding: new Thickness(8)).Margin(spacing);

    private static Element RoundedShape(string label, double radius) => Border(
        Native.WpfTextBlock(text: label, foreground: GalleryPalette.Ink, textAlignment: TextAlignment.Center),
        background: GalleryPalette.AccentWash,
        cornerRadius: new CornerRadius(radius),
        padding: new Thickness(16));

    private static Element GlyphTile(string glyph, string name) => Border(
        VStack(8,
            Native.WpfTextBlock(text: char.ConvertFromUtf32(Convert.ToInt32(glyph, 16)), fontFamily: new FontFamily("Segoe MDL2 Assets"),
                fontSize: 24, foreground: GalleryPalette.Accent, textAlignment: TextAlignment.Center),
            Caption(name) with { Foreground = GalleryPalette.Muted }),
        background: GalleryPalette.CardSurface,
        borderBrush: GalleryPalette.Border,
        borderThickness: new Thickness(1),
        cornerRadius: new CornerRadius(10),
        padding: new Thickness(14));

    private static Element Spacer(double width) => Border(null).Width(width).Height(1);

    private static Element Image(string path) => Native.WpfImage(source: LoadImage(path), stretch: Stretch.UniformToFill);

    private static ImageSource? LoadImageIfAvailable(string path) =>
        string.IsNullOrWhiteSpace(path) ? null : LoadImage(path);

    private static BitmapImage LoadImage(string path)
    {
        if (ImageCache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri($"pack://application:,,,/{GalleryCatalog.ResolveImagePath(path)}", UriKind.Absolute);
        image.EndInit();
        image.Freeze();
        ImageCache.Add(path, image);
        return image;
    }

    private static IReadOnlyList<Element> TreeSample() => [
        Native.WpfTreeViewItem(header: "WPF", isExpanded: true, children: [
            Native.WpfTreeViewItem(header: "Controls", children: [
                Native.WpfTreeViewItem(header: "Button"), Native.WpfTreeViewItem(header: "TextBox")]),
            Native.WpfTreeViewItem(header: "Layout")]),
        Native.WpfTreeViewItem(header: "Avaron UI Reactor", children: [
            Native.WpfTreeViewItem(header: "Elements"), Native.WpfTreeViewItem(header: "Components")])
    ];

    private static readonly SampleRow[] SampleRows = [
        new("Avery", "Design", "Seattle", 12),
        new("Morgan", "Engineering", "Portland", 8),
        new("Riley", "Research", "Vancouver", 16),
        new("Jamie", "Design", "San Francisco", 5)
    ];

    private static readonly string[] Frameworks = ["WPF", "WinUI", "Windows Forms", "Avaron UI Reactor"];

    private static FlowDocument CreateRichDocument()
    {
        var document = new FlowDocument();
        var formatted = new Paragraph(new Run("RichTextBox content can combine "));
        formatted.Inlines.Add(new Run("bold text") { FontWeight = FontWeights.Bold });
        formatted.Inlines.Add(new Run(" and "));
        formatted.Inlines.Add(new Run("accent color") { Foreground = GalleryPalette.Accent });
        formatted.Inlines.Add(new Run(" in a FlowDocument."));
        document.Blocks.Add(formatted);
        document.Blocks.Add(new Paragraph(new Run("This editor is a native WPF RichTextBox.")));
        return document;
    }

    private static void ShowOpenFileDialog()
    {
        var dialog = new OpenFileDialog { Title = "Open a file", CheckFileExists = true };
        _ = dialog.ShowDialog();
    }

    private static void ShowSaveFileDialog()
    {
        var dialog = new SaveFileDialog { Title = "Save a file", AddExtension = true };
        _ = dialog.ShowDialog();
    }

    private static void OpenWebPage(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private static void OpenFrameWindow()
    {
        var frame = new Frame
        {
            NavigationUIVisibility = NavigationUIVisibility.Visible
        };
        frame.Navigate(CreateNavigationSamplePage1());
        var window = new Window
        {
            Title = "WPF Frame",
            Width = 800,
            Height = 450,
            Content = frame,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        window.Show();
    }

    private static void OpenNavigationWindow()
    {
        var window = new NavigationWindow
        {
            Title = "WPF NavigationWindow",
            Width = 800,
            Height = 450,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        window.Navigate(CreateNavigationSamplePage1());
        window.Show();
    }

    private static Page CreateNavigationSamplePage1()
    {
        var page = new Page { Title = "Page 1" };
        page.Content = new ReactorHost(new NavigationSampleComponent(
            "This is Page 1",
            () => page.NavigationService?.Navigate(CreateNavigationSamplePage2())));
        return page;
    }

    private static Page CreateNavigationSamplePage2()
    {
        var page = new Page { Title = "Page 2" };
        page.Content = new ReactorHost(new NavigationSampleComponent("This is Page 2", null));
        return page;
    }

    private sealed class NavigationSampleComponent(string text, Action? navigate) : Component
    {
        public override Element Render()
        {
            var content = navigate is null
                ? new Element[]
                {
                    Native.WpfTextBlock(text: text, fontSize: 20, foreground: GalleryPalette.Ink)
                }
                : new Element[]
                {
                    Native.WpfTextBlock(text: text, fontSize: 20, foreground: GalleryPalette.Ink),
                    Native.WpfButton(content: "This is the link to Page 2", onClick: (_, _) => navigate(),
                        foreground: GalleryPalette.Accent, background: Brushes.Transparent,
                        padding: new Thickness(8, 5, 8, 5))
                };

            return VStack(8, content)
                .HorizontalAlignment(HorizontalAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center);
        }
    }

    private sealed record SampleRow(string Name, string Team, string Location, int Projects);

}

internal static class GalleryPalette
{
    private static bool _isDark;

    public static void SetDarkTheme(bool isDark) => _isDark = isDark;

    public static readonly Brush Canvas = Create(246, 248, 252);
    private static readonly Brush LightBorder = Create(225, 231, 239);
    private static readonly Brush LightInk = Create(20, 31, 50);
    private static readonly Brush LightMuted = Create(103, 116, 138);
    private static readonly Brush LightCodeBackground = Create(30, 35, 48);
    private static readonly Brush LightCodeText = Create(226, 232, 242);
    public static readonly Brush Accent = Create(87, 73, 217);
    public static readonly Brush AccentWash = Create(239, 237, 255);
    public static readonly Brush Blue = Create(65, 132, 227);
    public static readonly Brush BlueWash = Create(232, 243, 255);
    public static readonly Brush Mint = Create(34, 163, 128);
    public static readonly Brush MintWash = Create(230, 248, 242);
    public static readonly Brush Gold = Create(217, 154, 45);
    public static readonly Brush GoldWash = Create(255, 246, 225);
    public static readonly Brush Sidebar = Create(25, 31, 48);
    public static readonly Brush SidebarMuted = Create(137, 150, 173);
    public static readonly Brush SidebarText = Create(206, 214, 228);
    public static readonly Brush DarkCanvas = Create(23, 27, 37);
    public static readonly Brush DarkSurface = Create(34, 40, 53);
    public static readonly Brush DarkBorder = Create(58, 67, 84);
    private static readonly Brush DarkCodeBackground = Create(30, 35, 48);
    private static readonly Brush DarkCodeText = Create(226, 232, 242);
    private static readonly Brush DarkCardSurface = Create(34, 40, 53);
    private static readonly Brush DarkLine = Create(58, 67, 84);
    private static readonly Brush DarkInk = Create(235, 239, 247);
    private static readonly Brush DarkMutedText = Create(172, 182, 200);

    public static Brush CardSurface => _isDark ? DarkCardSurface : Brushes.White;
    public static Brush Border => _isDark ? DarkLine : LightBorder;
    public static Brush Ink => _isDark ? DarkInk : LightInk;
    public static Brush Muted => _isDark ? DarkMutedText : LightMuted;
    public static Brush CodeBackground => _isDark ? DarkCodeBackground : LightCodeBackground;
    public static Brush CodeText => _isDark ? DarkCodeText : LightCodeText;

    private static SolidColorBrush Create(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
