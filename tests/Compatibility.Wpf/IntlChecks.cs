using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Localization;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

/// <summary>WPF checks for the dependency-free localization port.</summary>
internal static class IntlChecks
{
    private sealed class MemoryProvider : IStringResourceProvider
    {
        private readonly Dictionary<(string Locale, string Namespace, string Key), string> _values = [];

        internal MemoryProvider Add(string locale, string ns, string key, string value)
        {
            _values[(locale, ns, key)] = value;
            return this;
        }

        public string? GetString(string locale, string ns, string key) =>
            _values.TryGetValue((locale, ns, key), out var value) ? value : null;
    }

    private sealed class Probe(string locale, IStringResourceProvider provider) : Component
    {
        public override Element Render() =>
            LocaleProvider(locale, Component<LocalizedText, int>(0), provider);
    }

    private sealed class LocalizedText : Component<int>
    {
        public override Element Render()
        {
            var intl = UseIntl();
            return TextBlock(intl.Message(new MessageKey("Common", "Greeting"), ("name", "WPF")));
        }
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var provider = new MemoryProvider()
            .Add("en-US", "Common", "Greeting", "Hello {name}")
            .Add("en-US", "Common", "Fallback", "English fallback")
            .Add("fr-FR", "Common", "Greeting", "Bonjour {name}")
            .Add("fr-FR", "Common", "Plural", "{count, plural, one {one item} other {# items}}")
            .Add("fr-FR", "Common", "Select", "{gender, select, male {Mr} female {Ms} other {Mx}} {name}");

        var english = new IntlAccessor("en-US", provider, new MessageCache());
        Require(english.Message(new MessageKey("Common", "Greeting"), ("name", "World")) == "Hello World",
            "English resource interpolation failed.");

        var french = new IntlAccessor("fr-FR", provider, new MessageCache());
        Require(french.Message(new MessageKey("Common", "Greeting"), ("name", "Monde")) == "Bonjour Monde",
            "Locale-specific resource lookup failed.");
        Require(french.Message(new MessageKey("Common", "Fallback")) == "English fallback",
            "Default-locale resource fallback failed.");
        Require(french.Message(new MessageKey("Common", "Plural"), ("count", 2)) == "2 items",
            "Plural message formatting failed.");
        Require(french.Message(new MessageKey("Common", "Select"), ("gender", "female"), ("name", "Doe")) == "Ms Doe",
            "Select message formatting failed.");

        Require(!string.IsNullOrWhiteSpace(french.FormatNumber(1234.5)), "Locale number formatting failed.");
        Require(!string.IsNullOrWhiteSpace(french.FormatDate(
            new DateTimeOffset(2025, 1, 2, 0, 0, 0, TimeSpan.Zero), new DateFormatOptions { Style = DateStyle.Short })),
            "Locale date formatting failed.");
        Require(french.FormatList(["A", "B", "C"]).Contains("A", StringComparison.Ordinal),
            "Locale list formatting failed.");
        Require(RtlHelper.IsRtlLocale("ar-SA") && !RtlHelper.IsRtlLocale("en-US"),
            "RTL locale detection failed.");
        Require(PseudoLocalizer.Transform("Hello {name}").Contains("[!!", StringComparison.Ordinal),
            "Pseudo-localization marker missing.");

        host.Mount(new Probe("fr-FR", provider));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(host.Content is Border { FlowDirection: FlowDirection.LeftToRight } border &&
                FindText(border) == "Bonjour WPF",
            "LocaleProvider did not propagate the accessor or flow direction.");

        host.Mount(new Probe("ar-SA", provider));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(host.Content is Border { FlowDirection: FlowDirection.RightToLeft },
            "LocaleProvider did not apply RTL flow direction.");
    }

    private static string? FindText(DependencyObject root)
    {
        if (root is TextBlock text) return text.Text;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var result = FindText(VisualTreeHelper.GetChild(root, index));
            if (result is not null) return result;
        }
        return null;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
