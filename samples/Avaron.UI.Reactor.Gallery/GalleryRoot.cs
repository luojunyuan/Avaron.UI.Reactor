using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Gallery;

internal sealed class GalleryRoot : Component
{
    public override Element Render()
    {
        var (activePage, setActivePage) = UseState("Overview");
        var (search, setSearch) = UseState(string.Empty);
        var (displayName, setDisplayName) = UseState("Ada Lovelace");
        var (clickCount, setClickCount) = UseState(0);
        var (notificationsEnabled, setNotificationsEnabled) = UseState(true);
        var (volume, setVolume) = UseState(38d);

        return Grid(
            [new GridLength(260), new GridLength(1, GridUnitType.Star)],
            [new GridLength(1, GridUnitType.Star)],
            Sidebar(activePage, setActivePage, clickCount).GridCell(0, 0),
            MainContent(activePage, search, setSearch, displayName, setDisplayName, clickCount, setClickCount,
                notificationsEnabled, setNotificationsEnabled, volume, setVolume).GridCell(0, 1));
    }

    private static Element Sidebar(string activePage, Action<string> setActivePage, int clickCount)
    {
        var logo = Border(
            TextBlock("A") with { FontSize = 22, Weight = FontWeights.Bold, Foreground = Palette.White, TextAlignment = TextAlignment.Center },
            background: Palette.Accent,
            cornerRadius: new CornerRadius(12),
            padding: new Thickness(10));

        return Border(
            VStack(26,
                HStack(12,
                    logo.Width(44).Height(44),
                    VStack(2,
                        TextBlock("AVARON") with { FontSize = 12, Weight = FontWeights.Bold, Foreground = Palette.White },
                        TextBlock("UI REACTOR") with { FontSize = 10, Foreground = Palette.SidebarMuted })),
                Separator(),
                Caption("WORKSPACE") with { Foreground = Palette.SidebarMuted },
                VStack(6,
                    NavigationButton("Overview", activePage == "Overview", () => setActivePage("Overview")),
                    NavigationButton("Controls", activePage == "Controls", () => setActivePage("Controls")),
                    NavigationButton("Layout", activePage == "Layout", () => setActivePage("Layout"))),
                Caption("COMPONENTS") with { Foreground = Palette.SidebarMuted },
                VStack(6,
                    NavigationButton("Buttons", activePage == "Buttons", () => setActivePage("Buttons")),
                    NavigationButton("Inputs", activePage == "Inputs", () => setActivePage("Inputs"))),
                Border(
                    VStack(8,
                        Caption("LIVE COUNTER") with { Foreground = Palette.SidebarMuted },
                        TextBlock($"{clickCount} interactions") with { FontSize = 20, Weight = FontWeights.SemiBold, Foreground = Palette.White },
                        Caption("Changes are reconciled into the existing WPF tree.") with { Foreground = Palette.SidebarMuted, TextWrapping = TextWrapping.Wrap }),
                    background: Palette.SidebarCard,
                    cornerRadius: new CornerRadius(12),
                    padding: new Thickness(16))),
            background: Palette.Sidebar,
            padding: new Thickness(22, 26, 22, 22));
    }

    private static ButtonElement NavigationButton(string label, bool isSelected, Action onClick)
    {
        var button = Button(label, onClick);
        return button with
        {
            Background = isSelected ? Palette.SidebarSelected : Brushes.Transparent,
            Foreground = isSelected ? Palette.White : Palette.SidebarText,
            Padding = new Thickness(12, 9, 12, 9),
            Modifiers = button.Modifiers with { HorizontalAlignment = HorizontalAlignment.Stretch }
        };
    }

    private static Element MainContent(
        string activePage,
        string search,
        Action<string> setSearch,
        string displayName,
        Action<string> setDisplayName,
        int clickCount,
        Action<int> setClickCount,
        bool notificationsEnabled,
        Action<bool> setNotificationsEnabled,
        double volume,
        Action<double> setVolume)
    {
        var normalizedSearch = search.Trim();
        var showButtons = Matches(normalizedSearch, "button action click" );
        var showInputs = Matches(normalizedSearch, "input textbox checkbox slider" );
        var showFeedback = Matches(normalizedSearch, "progress feedback status" );
        var showLayout = Matches(normalizedSearch, "layout grid border card" );

        var cards = Grid(
            [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)],
            [GridLength.Auto, GridLength.Auto],
            showButtons ? ButtonCard(clickCount, setClickCount).GridCell(0, 0).Margin(9).WithKey("buttons") : null,
            showInputs ? InputCard(displayName, setDisplayName, notificationsEnabled, setNotificationsEnabled).GridCell(0, 1).Margin(9).WithKey("inputs") : null,
            showFeedback ? FeedbackCard(volume, setVolume).GridCell(1, 0).Margin(9).WithKey("feedback") : null,
            showLayout ? LayoutCard().GridCell(1, 1).Margin(9).WithKey("layout") : null);

        var noResults = VStack(8,
            SubHeading("No matching cards"),
            TextBlock($"Nothing in the gallery matches \"{search}\".") with { Foreground = Palette.Muted });

        var pageContent = VStack(28,
            HStack(20,
                VStack(7,
                    Heading(activePage),
                    TextBlock("A small, interactive showcase rendered from C# element records.") with { Foreground = Palette.Muted }),
                TextBox(search, setSearch) with
                {
                    Background = Palette.White,
                    Padding = new Thickness(12, 9, 12, 9),
                    Modifiers = new ElementModifiers { Width = 300, VerticalAlignment = VerticalAlignment.Center }
                }),
            IntroCard(),
            showButtons || showInputs || showFeedback || showLayout ? cards : noResults,
            Caption("WPF controls • immutable elements • keyed reconciliation") with { Foreground = Palette.Muted });

        return Border(
            ScrollViewer(pageContent),
            background: Palette.Canvas,
            padding: new Thickness(38, 32, 38, 28));
    }

    private static BorderElement IntroCard() => Border(
        Grid(
            [new GridLength(1, GridUnitType.Star), GridLength.Auto],
            [GridLength.Auto, GridLength.Auto],
            VStack(10,
                TextBlock("Declarative UI, native WPF.") with { FontSize = 22, Weight = FontWeights.SemiBold, Foreground = Palette.Ink },
                TextBlock("Describe controls with C# records. Reactor keeps the WPF visual tree in sync as component state changes.")
                    with { Foreground = Palette.Muted, TextWrapping = TextWrapping.Wrap }).GridCell(0, 0),
            Border(
                TextBlock("NO XAML") with { FontSize = 11, Weight = FontWeights.Bold, Foreground = Palette.Accent },
                background: Palette.AccentWash,
                cornerRadius: new CornerRadius(99),
                padding: new Thickness(12, 8, 12, 8)).GridCell(0, 1).VerticalAlignment(VerticalAlignment.Center),
            Separator().GridCell(1, 0, columnSpan: 2).Margin(new Thickness(0, 18, 0, 8)),
            HStack(26,
                Metric("Runtime", ".NET 11"),
                Metric("Renderer", "WPF"),
                Metric("Authoring", "C# only")).GridCell(1, 0, columnSpan: 2)),
        background: Palette.White,
        borderBrush: Palette.Border,
        borderThickness: new Thickness(1),
        cornerRadius: new CornerRadius(16),
        padding: new Thickness(24));

    private static Element Metric(string label, string value) => VStack(3,
        Caption(label) with { Foreground = Palette.Muted },
        TextBlock(value) with { Weight = FontWeights.SemiBold, Foreground = Palette.Ink });

    private static BorderElement ButtonCard(int clickCount, Action<int> setClickCount) => Card(
        VStack(18,
            CardHeading("Buttons", "Actions update state and preserve their native WPF controls."),
            HStack(10,
                Button($"Clicked {clickCount} times", () => setClickCount(clickCount + 1)) with
                {
                    Background = Palette.Accent,
                    Foreground = Palette.White,
                    Padding = new Thickness(14, 9, 14, 9)
                },
                Button("Secondary action", () => setClickCount(clickCount + 1)) with
                {
                    Background = Palette.AccentWash,
                    Foreground = Palette.Accent,
                    Padding = new Thickness(14, 9, 14, 9)
                }),
            Button("Disabled") with { IsEnabled = false }));

    private static BorderElement InputCard(
        string displayName,
        Action<string> setDisplayName,
        bool notificationsEnabled,
        Action<bool> setNotificationsEnabled) => Card(
        VStack(16,
            CardHeading("Inputs", "Controlled values flow back through component state."),
            VStack(7,
                Caption("DISPLAY NAME") with { Foreground = Palette.Muted },
                TextBox(displayName, setDisplayName) with { Padding = new Thickness(10, 7, 10, 7) }),
            CheckBox("Enable notifications", notificationsEnabled, value => setNotificationsEnabled(value == true)),
            Caption(notificationsEnabled ? "Notifications are enabled." : "Notifications are paused.") with { Foreground = Palette.Muted }));

    private static BorderElement FeedbackCard(double volume, Action<double> setVolume) => Card(
        VStack(17,
            CardHeading("Range and progress", "A slider drives the progress indicator."),
            HStack(12,
                TextBlock("Volume") with { Weight = FontWeights.SemiBold },
                TextBlock($"{volume:0}%") with { Foreground = Palette.Accent, Weight = FontWeights.Bold }),
            Slider(volume, onValueChanged: value => setVolume(Math.Round(value))),
            ProgressBar(volume),
            Caption("The same value is used by both controls.") with { Foreground = Palette.Muted }));

    private static BorderElement LayoutCard() => Card(
        VStack(16,
            CardHeading("Layout", "Grid, StackPanel and Border are created by the WPF renderer."),
            HStack(10,
                ColorSwatch("Surface", Palette.Canvas),
                ColorSwatch("Accent", Palette.Accent),
                ColorSwatch("Border", Palette.Border))));

    private static BorderElement ColorSwatch(string name, Brush color) => Border(
        VStack(10,
            Border(null, background: color, cornerRadius: new CornerRadius(8)).Height(34),
            Caption(name) with { Foreground = Palette.Muted }),
        background: Palette.White,
        borderBrush: Palette.Border,
        borderThickness: new Thickness(1),
        cornerRadius: new CornerRadius(10),
        padding: new Thickness(10));

    private static Element CardHeading(string title, string description) => VStack(6,
        SubHeading(title) with { Foreground = Palette.Ink },
        TextBlock(description) with { Foreground = Palette.Muted, TextWrapping = TextWrapping.Wrap });

    private static BorderElement Card(Element child) => Border(
        child,
        background: Palette.White,
        borderBrush: Palette.Border,
        borderThickness: new Thickness(1),
        cornerRadius: new CornerRadius(16),
        padding: new Thickness(20));

    private static bool Matches(string query, string fields) =>
        query.Length == 0 || fields.Contains(query, StringComparison.OrdinalIgnoreCase);
}

internal static class Palette
{
    public static readonly Brush Canvas = Create(246, 248, 252);
    public static readonly Brush White = Brushes.White;
    public static readonly Brush Ink = Create(20, 31, 50);
    public static readonly Brush Muted = Create(103, 116, 138);
    public static readonly Brush Border = Create(225, 231, 239);
    public static readonly Brush Accent = Create(87, 73, 217);
    public static readonly Brush AccentWash = Create(239, 237, 255);
    public static readonly Brush Sidebar = Create(25, 31, 48);
    public static readonly Brush SidebarCard = Create(35, 43, 62);
    public static readonly Brush SidebarSelected = Create(57, 65, 91);
    public static readonly Brush SidebarText = Create(206, 214, 228);
    public static readonly Brush SidebarMuted = Create(137, 150, 173);

    private static SolidColorBrush Create(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
