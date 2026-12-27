using System.Windows;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

public static class ErrorStyling
{
    public const string ErrorBrushKey = "SystemFillColorCriticalBrush";
    public const string WarningBrushKey = "SystemFillColorCautionBrush";
    public const string InfoBrushKey = "SystemFillColorSolidNeutralBrush";
    public static readonly Thickness ErrorBorderThickness = new(2);

    public static string GetBrushKey(Severity severity) => severity switch
    {
        Severity.Warning => WarningBrushKey,
        Severity.Info => InfoBrushKey,
        _ => ErrorBrushKey,
    };

    public static bool ShouldShowErrors(ValidationContext context, string fieldName,
        ShowWhen showWhen, bool submitAttempted = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.HasMessages(fieldName)) return false;
        return showWhen switch
        {
            ShowWhen.Always => true,
            ShowWhen.WhenTouched => context.IsTouched(fieldName),
            ShowWhen.WhenDirty => context.IsDirty(fieldName),
            ShowWhen.AfterFirstSubmit => submitAttempted || context.SubmitAttempted,
            ShowWhen.Never => false,
            _ => true,
        };
    }
}

internal sealed record ErrorStylingMetadata(
    Func<Element, Element>? OnErrorTransform = null,
    Func<Element, Element>? OnWarningTransform = null);

public static class ErrorStylingExtensions
{
    public static T OnError<T>(this T element, Func<T, T> configure) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(configure);
        var metadata = element.ErrorStylingMetadata ?? new();
        return element with
        {
            ErrorStylingMetadata = metadata with { OnErrorTransform = value => configure((T)value) }
        };
    }

    public static T OnWarning<T>(this T element, Func<T, T> configure) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(configure);
        var metadata = element.ErrorStylingMetadata ?? new();
        return element with
        {
            ErrorStylingMetadata = metadata with { OnWarningTransform = value => configure((T)value) }
        };
    }

    public static T WithErrorStyling<T>(this T element, ValidationContext context,
        string fieldName, ShowWhen showWhen = ShowWhen.WhenTouched,
        bool submitAttempted = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(context);
        if (!ErrorStyling.ShouldShowErrors(context, fieldName, showWhen, submitAttempted))
            return element;
        var severity = context.HighestSeverity(fieldName);
        if (severity is null) return element;
        var metadata = element.ErrorStylingMetadata;
        if (severity == Severity.Error && metadata?.OnErrorTransform is not null)
            return (T)metadata.OnErrorTransform(element);
        if (severity == Severity.Warning && metadata?.OnWarningTransform is not null)
            return (T)metadata.OnWarningTransform(element);
        var brush = severity switch
        {
            Severity.Warning => Brushes.DarkOrange,
            Severity.Info => Brushes.SteelBlue,
            _ => Brushes.IndianRed,
        };
        return element.BorderBrush(brush).BorderThickness(ErrorStyling.ErrorBorderThickness);
    }
}

public static class ImmediateExtensions
{
    /// <summary>Marks a value control as eager. WPF text controls already commit per keystroke.</summary>
    public static T Immediate<T>(this T element) where T : Element => element;
}
