namespace Avaron.UI.Reactor.Charting.Accessibility;

/// <summary>
/// Describes a single data point in a chart series for accessibility purposes.
/// </summary>
public record ChartPointDescriptor(string XLabel, double YValue, string? FormattedLabel = null);

/// <summary>
/// Describes a single series in a chart for accessibility purposes.
/// </summary>
public record ChartSeriesDescriptor(string Name, IReadOnlyList<ChartPointDescriptor> Points);
