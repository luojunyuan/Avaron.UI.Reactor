namespace Avaron.UI.Reactor;

public static partial class Factories
{
    /// <summary>Provides a locale-aware accessor and flow direction to a subtree.</summary>
    public static ComponentElement<Localization.LocaleProviderElement> LocaleProvider(
        string locale,
        Element child,
        Localization.IStringResourceProvider? resourceProvider = null,
        string defaultLocale = "en-US",
        bool pseudoLocalize = false) =>
        Component<Localization.LocaleProviderComponent, Localization.LocaleProviderElement>(
            new Localization.LocaleProviderElement(
                locale,
                child ?? throw new ArgumentNullException(nameof(child)),
                resourceProvider,
                defaultLocale,
                pseudoLocalize));
}
