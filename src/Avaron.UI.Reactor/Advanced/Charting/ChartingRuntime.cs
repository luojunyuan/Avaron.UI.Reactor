using System.Threading;
using System.Windows;

namespace Avaron.UI.Reactor.Charting;

/// <summary>Initializes the WPF charting subsystem.</summary>
internal static class ChartingRuntime
{
    private static readonly object Gate = new();
    private static bool _activated;

    /// <summary>
    /// Initializes chart-wide WPF settings on first use.  WPF exposes high-contrast
    /// colors through <see cref="SystemParameters"/>; capture them before a chart
    /// creates brushes so forced-colors rendering is deterministic for that thread.
    /// </summary>
    internal static void Activate()
    {
        if (Volatile.Read(ref _activated)) return;
        lock (Gate)
        {
            if (_activated) return;
            if (SystemParameters.HighContrast)
            {
                D3Charts.IsForcedColors = true;
                D3Charts.ForcedColors = ForcedColorsTheme.FromSystem();
            }
            _activated = true;
        }
    }
}
