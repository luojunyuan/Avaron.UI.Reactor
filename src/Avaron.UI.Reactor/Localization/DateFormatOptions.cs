namespace Avaron.UI.Reactor.Localization;

/// <summary>Display styles used by <see cref="IntlAccessor.FormatDate"/>.</summary>
public enum DateStyle
{
    Default,
    Short,
    Long,
    Full,
}

public sealed class DateFormatOptions
{
    public DateStyle Style { get; init; }
}
