using System.Windows;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor.Localization;

/// <summary>Element that establishes a locale for its child subtree.</summary>
public record LocaleProviderElement(
    string Locale,
    Element Child,
    IStringResourceProvider? ResourceProvider = null,
    string DefaultLocale = "en-US",
    bool PseudoLocalize = false) : Element
{
    public override IReadOnlyList<Element> Children => [Child];
}

internal sealed class LocaleProviderComponent : Component<LocaleProviderElement>
{
    private static readonly MessageCache SharedMessageCache = new();

    public override Element Render()
    {
        var provider = UseMemo(
            () => Props.ResourceProvider ?? new ReswResourceProvider(Props.DefaultLocale),
            Props.ResourceProvider, Props.DefaultLocale);
        var accessor = UseMemo(
            () => new IntlAccessor(Props.Locale, provider, SharedMessageCache, Props.DefaultLocale, Props.PseudoLocalize),
            Props.Locale, Props.DefaultLocale, Props.PseudoLocalize, provider);

        // A locale switch must discard any formatter state before descendants render
        // with the new accessor. The formatter itself is culture-keyed, so flushing is
        // conservative and also handles a provider replacing resources in place.
        UseEffect(SharedMessageCache.Flush, Props.Locale, Props.DefaultLocale, provider);

        return Border(Props.Child)
            .Local(FrameworkElement.FlowDirectionProperty, accessor.Direction)
            .Provide(IntlContexts.Locale, accessor);
    }
}
