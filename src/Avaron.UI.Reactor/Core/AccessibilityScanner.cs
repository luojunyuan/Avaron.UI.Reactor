using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor.Core;

/// <summary>Context captured around an accessibility diagnostic.</summary>
public record A11yContext
{
    public string? ParentAutomationName { get; init; }
    public string? NearestHeading { get; init; }
    public string? NearestLandmark { get; init; }
    public string[]? SiblingTexts { get; init; }
    public string? ChildContent { get; init; }
    public string? ChildText { get; init; }
    public string[]? ChildTypes { get; init; }
    public string? Header { get; init; }
    public string? PlaceholderText { get; init; }
}

/// <summary>A suggested source-level fix for an accessibility finding.</summary>
public record A11yFixSuggestion
{
    public required string Modifier { get; init; }
    public string? SuggestedValue { get; init; }
    public string? CodeSnippet { get; init; }
}

/// <summary>One structured finding produced by <see cref="AccessibilityScanner"/>.</summary>
public record A11yDiagnostic
{
    public required string Id { get; init; }
    public required string Severity { get; init; }
    public required string Message { get; init; }
    public required string WcagCriterion { get; init; }
    public required string ElementType { get; init; }
    public string? AutomationId { get; init; }
    public string? ComponentType { get; init; }
    public required A11yFixSuggestion Fix { get; init; }
    public required A11yContext Context { get; init; }
}

/// <summary>
/// Walks a WPF Reactor element tree and emits the same eight diagnostics as the
/// native scanner.  It reads the immutable element descriptors, so scanning is
/// deterministic and does not require a mounted window or a WPF dispatcher.
/// </summary>
public static class AccessibilityScanner
{
    public static List<A11yDiagnostic> Scan(Element root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var findings = new List<A11yDiagnostic>();
        var context = new ScanContext();
        Walk(root, context, findings);
        CheckNoMainLandmark(context, findings);
        CheckTabIndexGaps(context, findings);
        CheckUnresolvedLabeledBy(context, findings);
        return findings;
    }

    /// <summary>Writes an indented camel-case diagnostic report to a JSON file.</summary>
    public static void ExportJson(List<A11yDiagnostic> diagnostics, string filePath)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var report = new A11yReport
        {
            Timestamp = DateTime.UtcNow.ToString("o"),
            DiagnosticCount = diagnostics.Count,
            BySeverity = diagnostics.GroupBy(d => d.Severity).ToDictionary(g => g.Key, g => g.Count()),
            ByCheck = diagnostics.GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.Count()),
            Diagnostics = diagnostics,
        };
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, options));
    }

    private static void Walk(Element element, ScanContext context, List<A11yDiagnostic> findings)
    {
        if (element is EmptyElement) return;
        context.Push(element);
        CheckIconButton(element, context, findings);
        CheckImage(element, context, findings);
        CheckFormField(element, context, findings);
        CheckHeadingStyle(element, context, findings);
        CheckConcreteBrushOnInteractive(element, context, findings);
        CollectTabIndex(element, context);
        CollectLabeledBy(element, context);
        CollectAutomationId(element, context);
        CollectLandmark(element, context);
        foreach (var child in element.Children)
            if (child is not null) Walk(child, context, findings);
        context.Pop();
    }

    private static void CheckIconButton(Element element, ScanContext context, List<A11yDiagnostic> findings)
    {
        if (element is not (ButtonElement or HyperlinkButtonElement or RepeatButtonElement or
            ToggleButtonElement or DropDownButtonElement or SplitButtonElement or
            ToggleSplitButtonElement or CheckBoxElement or RadioButtonElement))
            return;
        if (element is CheckBoxElement { ContentElement: null } or RadioButtonElement { ContentElement: null })
            return;
        var caption = Caption(element);
        if (!string.IsNullOrWhiteSpace(caption) && !IsLikelyEmoji(caption)) return;
        if (HasAutomationName(element) || HasLabeledBy(element)) return;
        findings.Add(new A11yDiagnostic
        {
            Id = "A11Y_001",
            Severity = "warning",
            Message = "Icon-only button has no accessible name — screen readers cannot describe this control",
            WcagCriterion = "1.1.1",
            ElementType = element.GetType().Name,
            AutomationId = AutomationId(element),
            ComponentType = context.CurrentComponent,
            Fix = new A11yFixSuggestion { Modifier = "AutomationName", CodeSnippet = ".AutomationName(\"...\")" },
            Context = context.BuildContext(element),
        });
    }

    private static void CheckImage(Element element, ScanContext context, List<A11yDiagnostic> findings)
    {
        if (element is not ImageElement) return;
        if (HasAutomationName(element) || IsAccessibilityHidden(element)) return;
        findings.Add(new A11yDiagnostic
        {
            Id = "A11Y_002",
            Severity = "warning",
            Message = "Image has no accessible name and is not hidden from assistive technology",
            WcagCriterion = "1.1.1",
            ElementType = nameof(ImageElement),
            AutomationId = AutomationId(element),
            ComponentType = context.CurrentComponent,
            Fix = new A11yFixSuggestion
            {
                Modifier = "AutomationName",
                CodeSnippet = ".AutomationName(\"description\") or .AccessibilityHidden()",
            },
            Context = context.BuildContext(element),
        });
    }

    private static void CheckFormField(Element element, ScanContext context, List<A11yDiagnostic> findings)
    {
        string? header = null;
        string? placeholder = null;
        switch (element)
        {
            case TextBoxElement textBox: header = textBox.Header; placeholder = textBox.PlaceholderText; break;
            case NumberBoxElement numberBox: header = numberBox.Header; placeholder = numberBox.PlaceholderText; break;
            case PasswordBoxElement password: header = password.Header; placeholder = password.PlaceholderText; break;
            case AutoSuggestBoxElement suggest: header = suggest.Header; placeholder = suggest.PlaceholderText; break;
            case ComboBoxElement combo: header = combo.Header; placeholder = combo.PlaceholderText; break;
            case ToggleSwitchElement toggle: header = toggle.Header ?? toggle.OnContent ?? toggle.OffContent; break;
            default: return;
        }
        if (!string.IsNullOrEmpty(header) || HasAutomationName(element) || HasLabeledBy(element)) return;
        findings.Add(new A11yDiagnostic
        {
            Id = "A11Y_003",
            Severity = "warning",
            Message = "Form field has no label — set header:, .AutomationName(), or .LabeledBy() for screen readers",
            WcagCriterion = "3.3.2",
            ElementType = element.GetType().Name,
            AutomationId = AutomationId(element),
            ComponentType = context.CurrentComponent,
            Fix = new A11yFixSuggestion { Modifier = "AutomationName", CodeSnippet = ".AutomationName(\"field label\")" },
            Context = context.BuildContext(element) with { Header = header, PlaceholderText = placeholder },
        });
    }

    private static void CheckHeadingStyle(Element element, ScanContext context, List<A11yDiagnostic> findings)
    {
        if (element is not TextBlockElement text) return;
        var large = (element.Modifiers.FontSize ?? text.FontSize) >= 20;
        var localWeight = element.Modifiers.FontWeight ?? text.Weight;
        var bold = localWeight?.ToOpenTypeWeight() >= 600;
        if (!large || !bold || HasHeadingLevel(element, text)) return;
        findings.Add(new A11yDiagnostic
        {
            Id = "A11Y_004",
            Severity = "info",
            Message = $"Text \"{Truncate(text.Text, 40)}\" is styled as a heading but has no HeadingLevel set",
            WcagCriterion = "1.3.1",
            ElementType = nameof(TextBlockElement),
            AutomationId = AutomationId(element),
            ComponentType = context.CurrentComponent,
            Fix = new A11yFixSuggestion
            {
                Modifier = "HeadingLevel",
                SuggestedValue = "Level1",
                CodeSnippet = ".HeadingLevel(AutomationHeadingLevel.Level1)",
            },
            Context = context.BuildContext(element) with { ChildText = text.Text },
        });
    }

    private static void CheckConcreteBrushOnInteractive(Element element, ScanContext context, List<A11yDiagnostic> findings)
    {
        if (element is not (ButtonElement or TextBoxElement or NumberBoxElement or PasswordBoxElement or
            CheckBoxElement or RadioButtonElement or ComboBoxElement or SliderElement or ToggleSwitchElement or ToggleButtonElement))
            return;
        var brush = element.Modifiers.Background;
        if (brush is null)
        {
            brush = element switch
            {
                ButtonElement button => button.Background,
                TextBoxElement textBox => textBox.Background,
                _ => null,
            };
        }
        if (brush is null || element.ThemeBindings?.ContainsKey(nameof(ElementModifiers.Background)) == true) return;
        findings.Add(new A11yDiagnostic
        {
            Id = "A11Y_005",
            Severity = "warning",
            Message = "Interactive control uses a concrete brush that won't adapt in High Contrast mode",
            WcagCriterion = "1.4.11",
            ElementType = element.GetType().Name,
            AutomationId = AutomationId(element),
            ComponentType = context.CurrentComponent,
            Fix = new A11yFixSuggestion
            {
                Modifier = "Background",
                SuggestedValue = "Theme.Accent",
                CodeSnippet = ".Background(Theme.Accent) or another ThemeRef token",
            },
            Context = context.BuildContext(element),
        });
    }

    private static void CheckNoMainLandmark(ScanContext context, List<A11yDiagnostic> findings)
    {
        if (context.HasMainLandmark) return;
        findings.Add(new A11yDiagnostic
        {
            Id = "A11Y_006", Severity = "info",
            Message = "No element has .Landmark(AutomationLandmarkType.Main) — screen readers cannot identify the main content region",
            WcagCriterion = "1.3.1", ElementType = "(tree-wide)",
            Fix = new A11yFixSuggestion { Modifier = "Landmark", SuggestedValue = "Main", CodeSnippet = ".Landmark(AutomationLandmarkType.Main)" },
            Context = new A11yContext(),
        });
    }

    private static void CheckTabIndexGaps(ScanContext context, List<A11yDiagnostic> findings)
    {
        if (context.TabIndices.Count < 2) return;
        var sorted = context.TabIndices.OrderBy(i => i).ToArray();
        for (var i = 1; i < sorted.Length; i++)
        {
            if (sorted[i] - sorted[i - 1] <= 1) continue;
            findings.Add(new A11yDiagnostic
            {
                Id = "A11Y_007", Severity = "info",
                Message = $"TabIndex gap: {sorted[i - 1]} → {sorted[i]}. Non-sequential values may confuse keyboard navigation order",
                WcagCriterion = "2.1.1", ElementType = "(tree-wide)",
                Fix = new A11yFixSuggestion { Modifier = "TabIndex", CodeSnippet = "Renumber TabIndex values sequentially" },
                Context = new A11yContext(),
            });
            break;
        }
    }

    private static void CheckUnresolvedLabeledBy(ScanContext context, List<A11yDiagnostic> findings)
    {
        foreach (var reference in context.LabeledByRefs)
        {
            if (context.AllAutomationIds.Contains(reference.Id)) continue;
            findings.Add(new A11yDiagnostic
            {
                Id = "A11Y_008", Severity = "warning",
                Message = $".LabeledBy(\"{reference.Id}\") references an AutomationId not found in the element tree",
                WcagCriterion = "3.3.2", ElementType = reference.ElementType,
                AutomationId = reference.AutomationId,
                Fix = new A11yFixSuggestion
                {
                    Modifier = "LabeledBy",
                    CodeSnippet = $"Ensure an element with .AutomationId(\"{reference.Id}\") exists in the tree",
                },
                Context = new A11yContext(),
            });
        }
    }

    private static void CollectTabIndex(Element element, ScanContext context)
    {
        if (element.Modifiers.TabIndex is { } index && index >= 0)
            context.TabIndices.Add(index);
    }

    private static void CollectLabeledBy(Element element, ScanContext context)
    {
        if (element.Accessibility.LabeledBy is { Length: > 0 } id)
            context.LabeledByRefs.Add((id, element.GetType().Name, AutomationId(element)));
    }

    private static void CollectAutomationId(Element element, ScanContext context)
    {
        if (AutomationId(element) is { Length: > 0 } id) context.AllAutomationIds.Add(id);
    }

    private static void CollectLandmark(Element element, ScanContext context)
    {
        if (element.Accessibility.LandmarkType == AutomationLandmarkType.Main)
            context.HasMainLandmark = true;
    }

    private static bool HasAutomationName(Element element) =>
        !string.IsNullOrWhiteSpace(element.Modifiers.AutomationName);

    private static bool HasLabeledBy(Element element) => !string.IsNullOrWhiteSpace(element.Accessibility.LabeledBy);

    private static bool IsAccessibilityHidden(Element element) =>
        element.Accessibility.AccessibilityView == AccessibilityView.Raw;

    private static string? AutomationId(Element element) => element.Modifiers.AutomationId;

    private static string? Caption(Element element) => element switch
    {
        ButtonElement button => button.ContentElement is null ? button.Text : null,
        HyperlinkButtonElement button => button.ContentElement is null ? button.Content : null,
        RepeatButtonElement button => button.ContentElement is null ? button.Label : null,
        ToggleButtonElement button => button.ContentElement is null ? button.Label : null,
        CheckBoxElement check => check.ContentElement is null ? check.Label : null,
        RadioButtonElement radio => radio.ContentElement is null ? radio.Label : null,
        DropDownButtonElement drop => drop.ContentElement is null ? drop.Label : null,
        _ => null,
    };

    private static bool HasHeadingLevel(Element element, TextBlockElement text)
    {
        if (text.HeadingLevel != default) return true;
        var level = element.Modifiers.HeadingLevel;
        return level is { } value && value != AutomationHeadingLevel.None;
    }

    private static bool IsLikelyEmoji(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        if (text.Length <= 2 && text.Any(c => c > 0x2000)) return true;
        return text.Length <= 4 && text.All(c => c > 0x2000 || char.IsSurrogate(c));
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..Math.Max(0, maxLength - 3)] + "...";

    private sealed class ScanContext
    {
        private readonly Stack<ContextFrame> _frames = new();
        public readonly HashSet<int> TabIndices = [];
        public readonly List<(string Id, string ElementType, string? AutomationId)> LabeledByRefs = [];
        public readonly HashSet<string> AllAutomationIds = new(StringComparer.Ordinal);
        public bool HasMainLandmark;
        public string? CurrentComponent => _frames.Count == 0 ? null : _frames.Peek().ComponentType;

        public void Push(Element element)
        {
            var frame = _frames.Count == 0 ? new ContextFrame() : _frames.Peek().Clone();
            if (element is TextBlockElement text && HasHeadingLevel(element, text)) frame.NearestHeading = text.Text;
            if (element.Accessibility.LandmarkType is { } landmark) frame.NearestLandmark = landmark.ToString();
            if (element.Modifiers.AutomationName is { Length: > 0 } name)
                frame.ParentAutomationName = name;
            if (element is ComponentElement component) frame.ComponentType = component.ComponentType.Name;
            frame.SiblingTexts = element.Children
                .SelectMany(child => child switch
                {
                    TextBlockElement text => new[] { text.Text },
                    ButtonElement button when !string.IsNullOrWhiteSpace(button.Text) => new[] { button.Text },
                    _ => Array.Empty<string>(),
                }).ToArray();
            _frames.Push(frame);
        }

        public void Pop() { if (_frames.Count > 0) _frames.Pop(); }

        public A11yContext BuildContext(Element element)
        {
            var frame = _frames.Count == 0 ? new ContextFrame() : _frames.Peek();
            var children = element.Children.Where(child => child is not EmptyElement).ToArray();
            var firstText = children.OfType<TextBlockElement>().FirstOrDefault();
            return new A11yContext
            {
                ParentAutomationName = frame.ParentAutomationName,
                NearestHeading = frame.NearestHeading,
                NearestLandmark = frame.NearestLandmark,
                SiblingTexts = frame.SiblingTexts.Length == 0 ? null : frame.SiblingTexts,
                ChildTypes = children.Length == 0 ? null : children.Select(c => c.GetType().Name).ToArray(),
                ChildText = firstText?.Text,
                ChildContent = children.Length == 1 ? children[0].ToString() : null,
            };
        }
    }

    private sealed class ContextFrame
    {
        public string? ParentAutomationName;
        public string? NearestHeading;
        public string? NearestLandmark;
        public string? ComponentType;
        public string[] SiblingTexts = [];
        public ContextFrame Clone() => new()
        {
            ParentAutomationName = ParentAutomationName,
            NearestHeading = NearestHeading,
            NearestLandmark = NearestLandmark,
            ComponentType = ComponentType,
            SiblingTexts = SiblingTexts,
        };
    }

    private sealed class A11yReport
    {
        public required string Timestamp { get; init; }
        public required int DiagnosticCount { get; init; }
        public required Dictionary<string, int> BySeverity { get; init; }
        public required Dictionary<string, int> ByCheck { get; init; }
        public required List<A11yDiagnostic> Diagnostics { get; init; }
    }
}
