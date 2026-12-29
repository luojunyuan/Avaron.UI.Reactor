using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

/// <summary>Form field wrapper with label, editor, description and error text.</summary>
public sealed record FormFieldElement(
    Element Content,
    string? Label = null,
    bool Required = false,
    string? Description = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? FieldName { get; init; }
    public ShowWhen ShowWhen { get; init; } = ShowWhen.WhenTouched;

    public override IReadOnlyList<Element> Children => BuildChildren();

    private IReadOnlyList<Element> BuildChildren()
    {
        var result = new List<Element>();
        var displayLabel = FormFieldHelpers.GetDisplayLabel(Label, Required);
        if (!string.IsNullOrEmpty(displayLabel))
            result.Add(new TextBlockElement(displayLabel, 14, FontWeights.SemiBold));

        var field = FormFieldHelpers.ResolveFieldName(FieldName, Content);
        var context = ValidationRenderScope.Current;
        var content = Content;
        if (context is not null && field is not null)
        {
            var attached = content.GetValidation();
            if (attached is not null) context.RegisterField(field);
            if (attached is { HasValue: true })
                ValidationReconciler.ValidateAttached(context, attached, attached.Value);
            content = content.OnLostFocus((_, _) => context.MarkTouched(field));
            var automationName = FormFieldHelpers.GetAutomationName(Label);
            if (!string.IsNullOrEmpty(automationName)) content = content.AutomationName(automationName);
        }
        result.Add(content);

        var (description, isError) = FormFieldHelpers.GetDescriptionOrError(
            context, field, Description, ShowWhen, context?.SubmitAttempted ?? false);
        if (!string.IsNullOrEmpty(description))
        {
            var text = new TextBlockElement(description, 12, null, isError ? Brushes.IndianRed : Brushes.Gray, TextWrapping.Wrap);
            result.Add(text);
        }
        return result;
    }

    internal override FrameworkElement Create() => new StackPanel { Orientation = Orientation.Vertical };
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is StackPanel panel) panel.Orientation = Orientation.Vertical;
    }
}

public static class FormFieldDsl
{
    public static FormFieldElement FormField(
        Element content,
        string? label = null,
        bool required = false,
        string? description = null,
        string? fieldName = null,
        ShowWhen showWhen = ShowWhen.WhenTouched)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new FormFieldElement(content, label, required, description)
        {
            FieldName = fieldName,
            ShowWhen = showWhen,
        };
    }

    /// <summary>
    /// Creates a form field directly from a reflected descriptor. The descriptor's
    /// editor wins; otherwise the optional registry resolves a typed editor and a
    /// plain text label is used as the final fallback.
    /// </summary>
    public static FormFieldElement FormField(
        Data.FieldDescriptor field,
        object value,
        Action<object> onChange,
        TypeRegistry? registry = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(onChange);

        Element content;
        if (field.Editor is not null)
        {
            content = field.Editor(value, onChange);
        }
        else if (registry is not null)
        {
            var metadata = registry.Resolve(field.FieldType);
            content = metadata.Editor?.Invoke(value, onChange) ??
                Factories.TextBlock(value?.ToString() ?? "(null)");
        }
        else
        {
            content = Factories.TextBlock(value?.ToString() ?? "(null)");
        }

        var required = field.Validators?.Any(static validator => validator is Validate.RequiredValidator) == true;
        return new FormFieldElement(content, field.DisplayName ?? field.Name, required, field.Description)
        {
            FieldName = field.Name,
        };
    }
}

public static class FormFieldHelpers
{
    public static string GetDisplayLabel(string? label, bool required) =>
        label is null ? string.Empty : required ? $"{label} *" : label;

    public static (string? Text, bool IsError) GetDescriptionOrError(
        ValidationContext? ctx,
        string? fieldName,
        string? description,
        ShowWhen showWhen,
        bool submitAttempted = false)
    {
        if (ctx is null || fieldName is null ||
            !ErrorStyling.ShouldShowErrors(ctx, fieldName, showWhen, submitAttempted))
            return (description, false);
        var messages = ctx.GetMessages(fieldName);
        if (messages.Count == 0) return (description, false);
        return (string.Join(" • ", messages.Select(static m => m.Text)), true);
    }

    public static string? GetAutomationName(string? label) =>
        label?.Replace(" *", string.Empty, StringComparison.Ordinal);

    public static string? DetectFieldName(Element content) =>
        content.GetValidation()?.FieldName;

    public static string? ResolveFieldName(string? explicitFieldName, Element content) =>
        explicitFieldName ?? DetectFieldName(content);
}

/// <summary>Visual styles supported by a validation message visualizer.</summary>
public enum VisualizerStyle
{
    Inline,
    Summary,
    InfoBar,
    Custom,
}

/// <summary>Wraps content and displays validation messages from its subtree.</summary>
public sealed record ValidationVisualizerElement(
    VisualizerStyle Style,
    Element Content) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Func<IReadOnlyList<ValidationMessage>, Element>? CustomRender { get; init; }
    public Severity? SeverityFilter { get; init; }
    public ShowWhen ShowWhen { get; init; } = ShowWhen.Always;
    public string? Title { get; init; }

    public override IReadOnlyList<Element> Children => BuildChildren();

    private IReadOnlyList<Element> BuildChildren()
    {
        var context = ValidationRenderScope.Current;
        var field = FormFieldHelpers.DetectFieldName(Content);
        var messages = field is null || context is null
            ? Array.Empty<ValidationMessage>()
            : context.GetMessages(field);
        var (caught, _) = ErrorBubbling.FilterMessages(messages, SeverityFilter);
        var visible = ErrorBubbling.ShouldDisplay(caught, ShowWhen, context, context?.SubmitAttempted ?? false);
        if (!visible || caught.Count == 0)
            return [Content];

        if (Style == VisualizerStyle.Custom && CustomRender is not null)
            return [Content, CustomRender(caught)];

        var result = new List<Element> { Content };
        if (!string.IsNullOrEmpty(Title))
            result.Add(new TextBlockElement(Title!, 13, FontWeights.SemiBold));
        if (Style == VisualizerStyle.Summary)
        {
            result.Add(Factories.VStack(caught.Select(m =>
                (Element)new TextBlockElement($"- {m.Text}", 12, null, BrushFor(m.Severity), TextWrapping.Wrap)).ToArray()));
        }
        else
        {
            result.Add(new TextBlockElement(string.Join(" | ", caught.Select(static m => m.Text)), 12,
                null, BrushFor(ErrorBubbling.HighestSeverity(caught) ?? Severity.Error), TextWrapping.Wrap));
        }
        return result;
    }

    internal override FrameworkElement Create() => new StackPanel { Orientation = Orientation.Vertical };
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is StackPanel panel) panel.Orientation = Orientation.Vertical;
    }

    private static Brush BrushFor(Severity severity) => severity switch
    {
        Severity.Warning => Brushes.DarkOrange,
        Severity.Info => Brushes.SteelBlue,
        _ => Brushes.IndianRed,
    };
}

public static class ValidationVisualizerDsl
{
    public static ValidationVisualizerElement ValidationVisualizer(
        VisualizerStyle style,
        Element content,
        string? title = null,
        Severity? severityFilter = null,
        ShowWhen showWhen = ShowWhen.Always) =>
        new(style, content) { Title = title, SeverityFilter = severityFilter, ShowWhen = showWhen };

    public static ValidationVisualizerElement ValidationVisualizer(
        Func<IReadOnlyList<ValidationMessage>, Element> render,
        Element content,
        Severity? severityFilter = null,
        ShowWhen showWhen = ShowWhen.Always)
    {
        ArgumentNullException.ThrowIfNull(render);
        return new ValidationVisualizerElement(VisualizerStyle.Custom, content)
        {
            CustomRender = render,
            SeverityFilter = severityFilter,
            ShowWhen = showWhen,
        };
    }
}

public static class ShowErrorsExtension
{
    public static ValidationVisualizerElement ShowErrors<T>(this T element,
        ShowWhen showWhen = ShowWhen.Always) where T : Element =>
        new(VisualizerStyle.Inline, element) { ShowWhen = showWhen };
}

public static class ErrorBubbling
{
    public static (IReadOnlyList<ValidationMessage> Caught, IReadOnlyList<ValidationMessage> Uncaught)
        FilterMessages(IReadOnlyList<ValidationMessage> messages, Severity? severityFilter)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (severityFilter is null) return (messages, Array.Empty<ValidationMessage>());
        var caught = messages.Where(m => m.Severity == severityFilter.Value).ToArray();
        var uncaught = messages.Where(m => m.Severity != severityFilter.Value).ToArray();
        return (caught, uncaught);
    }

    public static bool ShouldDisplay(IReadOnlyList<ValidationMessage> messages,
        ShowWhen showWhen, ValidationContext? ctx = null, bool submitAttempted = false)
    {
        if (messages.Count == 0) return false;
        return showWhen switch
        {
            ShowWhen.Always => true,
            ShowWhen.WhenTouched => ctx is not null && messages.Any(m => ctx.IsTouched(m.Field)),
            ShowWhen.WhenDirty => ctx is not null && messages.Any(m => ctx.IsDirty(m.Field)),
            ShowWhen.AfterFirstSubmit => submitAttempted,
            ShowWhen.Never => false,
            _ => true,
        };
    }

    public static Severity? HighestSeverity(IReadOnlyList<ValidationMessage> messages) =>
        messages.Count == 0 ? null : messages.Max(static m => m.Severity);
}
