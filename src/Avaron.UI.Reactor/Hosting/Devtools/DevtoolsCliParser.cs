using System.Globalization;
using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Hosting.Devtools;

/// <summary>Operation requested from the in-process preview host.</summary>
public enum DevtoolsSubverb
{
    Run,
    List,
}

/// <summary>
/// Parsed <c>--devtools</c> options.  A null <see cref="Subverb"/> means the
/// command line did not request devtools (or failed validation).
/// </summary>
public sealed record DevtoolsCliOptions(
    DevtoolsSubverb? Subverb,
    string? ComponentName,
    bool VsCodeMode,
    int Fps,
    string? ListOutputPath,
    bool EmbedRequested = false,
    WindowEmbedStyle EmbedStyle = WindowEmbedStyle.Child,
    int? EmbedHostPid = null,
    string? EmbedValidationError = null,
    bool EmbedAutoEnabledVsCode = false,
    double? WindowWidth = null,
    double? WindowHeight = null,
    double? WindowX = null,
    double? WindowY = null);

/// <summary>Side-effect free parser used by <see cref="ReactorApp"/>.</summary>
public static class DevtoolsCliParser
{
    /// <summary>Largest DIP coordinate accepted by the parser.</summary>
    public const double MaxWindowCoordinateDip = 65_536;

    public static DevtoolsCliOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var devtoolsIndex = IndexOf(args, "--devtools");
        var listIndex = IndexOf(args, "--devtools-list");
        var removedApp = RemovedAppVerbNotice(args) is not null;
        if (removedApp) devtoolsIndex = -1;
        var embedOnly = args.Contains("--embed", StringComparer.Ordinal);

        if (devtoolsIndex < 0 && listIndex < 0)
        {
            return new DevtoolsCliOptions(
                null, null, embedOnly, 10, null,
                embedOnly, ParseEmbedStyle(args), ParseEmbedHostPid(args),
                embedOnly ? "--embed requires '--devtools run'" : null,
                embedOnly && !args.Contains("--vscode", StringComparer.Ordinal));
        }

        if (devtoolsIndex >= 0 && RemovedSubverbMessage(args) is not null)
            return new DevtoolsCliOptions(null, null, false, 10, null);

        DevtoolsSubverb subverb;
        var trailingStart = 0;
        if (listIndex >= 0)
        {
            subverb = DevtoolsSubverb.List;
            trailingStart = listIndex + 1;
        }
        else
        {
            (subverb, trailingStart) = ParseSubverbAfter(args, devtoolsIndex);
        }

        string? component = null;
        string? listOutput = null;
        if (trailingStart < args.Length && !args[trailingStart].StartsWith("-", StringComparison.Ordinal))
        {
            if (subverb == DevtoolsSubverb.Run) component = args[trailingStart];
            else listOutput = args[trailingStart];
        }

        var vscode = args.Contains("--vscode", StringComparer.Ordinal);
        var embedStyle = ParseEmbedStyle(args);
        var embedPid = ParseEmbedHostPid(args);
        var embedAutoVsCode = embedOnly && !vscode;
        if (embedAutoVsCode) vscode = true;

        var fps = 10;
        var fpsIndex = IndexOf(args, "--fps");
        if (fpsIndex >= 0 && fpsIndex + 1 < args.Length &&
            int.TryParse(args[fpsIndex + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedFps))
            fps = Math.Clamp(parsedFps, 1, 30);

        string? embedError = null;
        if (embedOnly)
        {
            if (subverb != DevtoolsSubverb.Run || !IsExplicitRun(args, devtoolsIndex))
                embedError = "--embed requires '--devtools run'";
            else
            {
                var pidIndex = IndexOf(args, "--embed-host-pid");
                if (pidIndex < 0 || pidIndex + 1 >= args.Length)
                    embedError = "--embed requires --embed-host-pid <pid>";
                else if (embedPid is null)
                    embedError = $"--embed-host-pid value '{args[pidIndex + 1]}' is not a valid process id";
            }
        }

        return new DevtoolsCliOptions(
            embedError is null ? subverb : null,
            component,
            vscode,
            fps,
            listOutput,
            embedOnly,
            embedStyle,
            embedPid,
            embedError,
            embedAutoVsCode,
            ParseDimension(args, "--width"),
            ParseDimension(args, "--height"),
            ParseCoordinate(args, "--x"),
            ParseCoordinate(args, "--y"));
    }

    public static string? RemovedSubverbMessage(string[] args) => TokenAfterDevtools(args) switch
    {
        "screenshot" => "'--devtools screenshot' was removed. Use: winapp ui screenshot -a <app>",
        "tree" => "'--devtools tree' was removed. Use: winapp devtools inspect",
        var value when value is "on" or "off" or "headless" =>
            $"'--devtools {value}' is a winapp option, not an app argument. Use: winapp run . --devtools {value}",
        _ => null,
    };

    public static string? RemovedAppVerbNotice(string[] args) =>
        TokenAfterDevtools(args) == "app"
            ? "Ignoring '--devtools app': the in-app dev menu was removed, so the app runs normally. Inspect it with the WinUI DevTools: winapp run . --devtools on"
            : null;

    public static readonly string[] RemovedFlags =
    [
        "--mcp-port", "--mcp-transport", "--devtools-log-level",
        "--devtools-logs", "--devtools-logs-capacity", "--devtools-project",
    ];

    public static string? RemovedFlagsNotice(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var found = RemovedFlags.Where(f => args.Contains(f, StringComparer.Ordinal)).ToArray();
        return found.Length == 0
            ? null
            : $"Ignoring {string.Join(", ", found)}: the in-app MCP server was removed. Inspect the app with the WinUI DevTools: winapp run . --devtools on";
    }

    private static (DevtoolsSubverb Subverb, int TrailingArgStart) ParseSubverbAfter(string[] args, int index)
    {
        if (index + 1 >= args.Length) return (DevtoolsSubverb.Run, index + 1);
        return args[index + 1].ToLowerInvariant() switch
        {
            "run" => (DevtoolsSubverb.Run, index + 2),
            "list" => (DevtoolsSubverb.List, index + 2),
            _ => (DevtoolsSubverb.Run, index + 1),
        };
    }

    private static bool IsExplicitRun(string[] args, int index) =>
        index >= 0 && index + 1 < args.Length &&
        string.Equals(args[index + 1], "run", StringComparison.OrdinalIgnoreCase);

    private static string? TokenAfterDevtools(string[] args)
    {
        var index = IndexOf(args, "--devtools");
        return index >= 0 && index + 1 < args.Length ? args[index + 1].ToLowerInvariant() : null;
    }

    private static WindowEmbedStyle ParseEmbedStyle(string[] args)
    {
        var index = IndexOf(args, "--embed-mode");
        if (index >= 0 && index + 1 < args.Length)
        {
            if (string.Equals(args[index + 1], "owner", StringComparison.OrdinalIgnoreCase)) return WindowEmbedStyle.Owner;
            if (string.Equals(args[index + 1], "child", StringComparison.OrdinalIgnoreCase)) return WindowEmbedStyle.Child;
        }
        return WindowEmbedStyle.Child;
    }

    private static int? ParseEmbedHostPid(string[] args)
    {
        var index = IndexOf(args, "--embed-host-pid");
        return index >= 0 && index + 1 < args.Length &&
            int.TryParse(args[index + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pid)
            ? pid : null;
    }

    private static double? ParseDimension(string[] args, string flag)
    {
        var index = IndexOf(args, flag);
        if (index < 0 || index + 1 >= args.Length ||
            !double.TryParse(args[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return null;
        return double.IsFinite(value) && value > 0 && value <= MaxWindowCoordinateDip ? value : null;
    }

    private static double? ParseCoordinate(string[] args, string flag)
    {
        var index = IndexOf(args, flag);
        if (index < 0 || index + 1 >= args.Length ||
            !double.TryParse(args[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return null;
        return double.IsFinite(value) && Math.Abs(value) <= MaxWindowCoordinateDip ? value : null;
    }

    private static int IndexOf(string[] args, string flag)
    {
        for (var i = 0; i < args.Length; i++)
            if (string.Equals(args[i], flag, StringComparison.Ordinal)) return i;
        return -1;
    }
}
