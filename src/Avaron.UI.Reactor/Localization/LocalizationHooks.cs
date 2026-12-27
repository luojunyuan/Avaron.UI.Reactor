namespace Avaron.UI.Reactor;

/// <summary>Localization hooks for components and render contexts.</summary>
public sealed partial class RenderContext
{
    /// <summary>Returns the nearest locale accessor, or the process UI locale by default.</summary>
    public Localization.IntlAccessor UseIntl()
    {
        var accessor = UseContext(Localization.IntlContexts.Locale);
        return accessor ?? DefaultIntlAccessor;
    }

    internal static Localization.IntlAccessor DefaultIntlAccessor => s_defaultIntlAccessor.Value;

    private static readonly Lazy<Localization.IntlAccessor> s_defaultIntlAccessor = new(() =>
    {
        var locale = System.Globalization.CultureInfo.CurrentUICulture.Name;
        if (string.IsNullOrWhiteSpace(locale)) locale = "en-US";
        return new Localization.IntlAccessor(
            locale,
            new Localization.ReswResourceProvider(locale),
            new Localization.MessageCache(),
            locale);
    });
}

public abstract partial class Component
{
    /// <summary>Returns the nearest locale accessor while rendering this component.</summary>
    protected Localization.IntlAccessor UseIntl() => HookContext.UseIntl();
}
