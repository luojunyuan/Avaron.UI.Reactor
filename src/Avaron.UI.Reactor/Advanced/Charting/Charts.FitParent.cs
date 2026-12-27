using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Charting;

public static partial class Charts
{
    public static Element FitParent<T>(this ChartElement<T> chart, FitParentOptions? options = null) =>
        Factories.FitParent((w, h) => chart.Width(w).Height(h).ToElement(), options);
    public static Element FitParent<T>(this PieChartElement<T> chart, FitParentOptions? options = null) =>
        Factories.FitParent((w, h) => chart.Width(w).Height(h).ToElement(), options);
    public static Element FitParent<T>(this TreeChartElement<T> chart, FitParentOptions? options = null) =>
        Factories.FitParent((w, h) => chart.Width(w).Height(h).ToElement(), options);
    public static Element FitParent(this ForceGraphElement chart, FitParentOptions? options = null) =>
        Factories.FitParent((w, h) => chart.Width(w).Height(h).ToElement(), options);
}
