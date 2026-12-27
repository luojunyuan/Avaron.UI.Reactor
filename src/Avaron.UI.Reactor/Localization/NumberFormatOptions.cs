namespace Avaron.UI.Reactor.Localization;

/// <summary>Display styles used by <see cref="IntlAccessor.FormatNumber"/>.</summary>
public enum NumberStyle
{
    Default,
    Currency,
    Percent,
}

public sealed class NumberFormatOptions
{
    public NumberStyle Style { get; init; }
    public int? MinimumFractionDigits { get; init; }
    public int? MaximumFractionDigits { get; init; }
}
