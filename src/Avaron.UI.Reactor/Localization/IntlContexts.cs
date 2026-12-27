namespace Avaron.UI.Reactor.Localization;

/// <summary>Contexts used by the localization hooks.</summary>
public static class IntlContexts
{
    /// <summary>The accessor supplied by the nearest <c>LocaleProvider</c>.</summary>
    public static readonly Context<IntlAccessor?> Locale = new(null, "Locale");
}
