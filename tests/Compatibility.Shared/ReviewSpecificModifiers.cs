using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PortVerifier;

namespace Compatibility;

// The named control descriptors below are constructed without mounting a native
// control. Only data setters with supported arguments are invoked.
internal static class ReviewSpecificModifiers
{
    private sealed record Probe(string State, string[] Observations);
    private static readonly Lazy<SortedDictionary<string, Probe>> Results = new(Capture);
    internal static readonly HashSet<string> Types = new(StringComparer.Ordinal)
    {
        "TextBlockElement", "ButtonElement", "TextBoxElement", "CheckBoxElement", "SliderElement",
        "NumberBoxElement", "ToggleSwitchElement", "ProgressRingElement", "InfoBarElement",
        "PasswordBoxElement", "ComboBoxElement", "RadioButtonElement", "ToggleButtonElement",
        "DatePickerElement", "TimePickerElement", "NavigationViewElement", "TabViewElement",
        "ListViewElement", "GridViewElement", "ExpanderElement", "SplitViewElement",
        "ScrollViewerElement", "RichTextBlockElement", "AutoSuggestBoxElement", "ColorPickerElement",
        "TitleBarElement", "TeachingTipElement", "RectangleElement", "EllipseElement", "LineElement",
        "StackElement", "GridElement"
    };
    private static readonly HashSet<string> Setters = new(StringComparer.Ordinal)
    {
        "Header", "IsSuggestionListOpen", "PlaceholderText", "IsDisabledFocusable", "AlphaEnabled",
        "ColorChannelTextInputVisible", "ColorSliderVisible", "ColorSpectrumShape", "ColorSpectrumVisible",
        "HexInputVisible", "HueRange", "MoreButtonVisible", "SaturationRange", "ValueRange",
        "Description", "IsEditable", "MaxDropDownHeight", "DayFormat", "MonthFormat", "Orientation",
        "YearFormat", "IsClosable", "Severity", "AlwaysShowHeader", "BackButtonVisible",
        "CompactModeThresholdWidth", "CompactPaneLength", "ExpandedModeThresholdWidth", "OpenPaneLength",
        "OverflowLabelMode", "PaneDisplayMode", "PaneTitle", "PaneToggleButtonVisible", "PaneVisible",
        "SelectionFollowsFocus", "ShoulderNavigation", "TitleBarAutoPadding", "AcceptsExpression", "Range",
        "SpinButtons", "ValidationMode", "MaxLength", "PasswordChar", "PasswordRevealMode", "IsActive",
        "IncrementalLoadingTrigger", "SelectionMode", "Direction", "HorizontalScrollMode", "VerticalScrollMode",
        "ZoomMode", "Spacing", "CharacterSpacing", "FontFamily", "FontSize", "FontStyle", "FontWeight",
        "HorizontalTextAlignment", "IsColorFontEnabled", "IsTextScaleFactorEnabled", "LineHeight",
        "LineStackingStrategy", "MaxLines", "OpticalMarginAlignment", "TextAlignment", "TextDecorations",
        "TextIndent", "TextLineBounds", "TextReadingOrder", "TextTrimming", "Bold", "SemiBold",
        "TextWrapping", "IsTextSelectionEnabled", "AcceptsReturn", "CharacterCasing", "IsReadOnly",
        "IsSpellCheckEnabled", "EmailInput", "NumericInput", "PhoneInput", "SearchInput", "UrlInput",
        "SnapsTo", "StepFrequency", "ThumbToolTip", "TickFrequency", "TickPlacement", "LightDismissOverlayMode",
        "AllowDropTabs", "CanDragTabs", "CanReorderTabs", "CloseButtonOverlayMode", "FillContentArea",
        "IsAddTabButtonVisible", "TabWidthMode", "AutoRefreshDragRegions", "BackButtonEnabled",
        "HeightOption", "PaneToggleButtonVisible", "PreferredTheme", "Subtitle", "Tall", "IsThreeState",
        "CheckedState", "PlacementMargin", "PreferredPlacement", "StrokeThickness", "Error",
        "Informational", "Success", "Warning", "NoIcon", "AccentButton", "SubtleButton", "TextLink"
    };

    private static bool ConstructorArgument(ParameterInfo parameter, out object? value)
    {
        value = null;
        if (parameter.IsOptional) { value = Type.Missing; return true; }
        var t = parameter.ParameterType;
        if (t.IsInstanceOfType(new TextBlockElement("child")) && typeof(Element).IsAssignableFrom(t))
        {
            value = new TextBlockElement("child");
            return true;
        }
        if (t.IsArray) { value = Array.CreateInstance(t.GetElementType()!, 0); return true; }
        if (t.IsGenericType && t.GetGenericTypeDefinition() is var g &&
            (g == typeof(IReadOnlyList<>) || g == typeof(IReadOnlyCollection<>) ||
             g == typeof(IEnumerable<>) || g == typeof(IList<>) || g == typeof(ICollection<>)))
        {
            var array = Array.CreateInstance(t.GetGenericArguments()[0], 0);
            if (!t.IsInstanceOfType(array)) return false;
            value = array;
            return true;
        }
        if (t == typeof(DateTimeOffset)) { value = DateTimeOffset.UnixEpoch; return true; }
        if (t == typeof(TimeSpan)) { value = TimeSpan.FromMinutes(3); return true; }
        if (t.IsGenericType && t.GetGenericTypeDefinition().Name == "Optional`1" &&
            t.Assembly == typeof(Element).Assembly)
        {
            value = Activator.CreateInstance(t);
            return true;
        }
        return ReviewElementModifiers.TryArgument(t, 0, 0, out value);
    }

    internal static Element? Create(Type type, out string constructor)
    {
        constructor = "";
        if (type.IsAbstract || type.ContainsGenericParameters) return null;
        foreach (var ctor in type.GetConstructors().OrderBy(c => c.GetParameters().Count(p => !p.IsOptional))
                     .ThenBy(c => c.GetParameters().Length))
        {
            var parameters = ctor.GetParameters();
            var args = new object?[parameters.Length];
            bool supported = true;
            for (int i = 0; i < args.Length; i++)
                if (!ConstructorArgument(parameters[i], out args[i])) { supported = false; break; }
            if (!supported) continue;
            constructor = string.Join(",", parameters.Select(p => p.ParameterType.Name + " " + p.Name));
            return (Element)ctor.Invoke(args);
        }
        return null;
    }

    internal static bool Scalar(Type type)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) ||
            t.FullName is "System.Windows.Thickness" or "Microsoft.UI.Xaml.Thickness" or
                "System.Windows.CornerRadius" or "Microsoft.UI.Xaml.CornerRadius" or
                "System.Windows.Media.FontFamily" or "Microsoft.UI.Xaml.Media.FontFamily" or
                "System.Windows.FontStyle" or "System.Windows.FontWeight" or "Windows.UI.Text.FontWeight" or
                "Avaron.UI.Reactor.Typography.TextDecorations";
    }

    internal static Dictionary<string, string> Snapshot(Element element)
    {
        var result = ReviewElementModifiers.Snapshot(element).ToDictionary(
            p => "Common." + p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var property in element.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                     .Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod?.IsPublic == true && Scalar(p.PropertyType))
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            try { result["Own." + property.Name] = ReviewElementModifiers.Format(property.GetValue(element)); }
            catch (Exception ex) { result["Own." + property.Name] = "unavailable:" + ReviewElementModifiers.Error(ex); }
        }
        return result;
    }

    private static string Delta(Dictionary<string, string> before, Dictionary<string, string> after) =>
        string.Join(";", after.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Where(p => before.GetValueOrDefault(p.Key) != p.Value).Select(p => p.Key + "=" + p.Value));

    private static Probe Exercise(MethodInfo method)
    {
        var parameters = method.GetParameters();
        for (int i = 1; i < parameters.Length; i++)
            if (!ReviewElementModifiers.TryArgument(parameters[i].ParameterType, 0, i, out _))
                return new("unsupported-argument:" + parameters[i].ParameterType.Name, []);
        try
        {
            var original = Create(parameters[0].ParameterType, out var ctor);
            if (original is null) return new("unsupported-constructor", []);
            var before = Snapshot(original);
            object?[] Args(Element receiver, int variant)
            {
                var args = new object?[parameters.Length];
                args[0] = receiver;
                for (int i = 1; i < args.Length; i++)
                {
                    if (!ReviewElementModifiers.TryArgument(parameters[i].ParameterType, variant, i, out args[i]))
                        throw new InvalidOperationException("Unsupported argument");
                    if (method.Name == "FontFamily" && args[i] is string)
                        args[i] = variant == 0 ? "Arial" : "Consolas";
                    if (method.Name == "PasswordChar" && args[i] is string)
                        args[i] = variant == 0 ? "*" : "#";
                }
                return args;
            }
            var first = (Element)method.Invoke(null, Args(original, 0))!;
            var firstState = Snapshot(first);
            var second = (Element)method.Invoke(null, Args(first, 1))!;
            var after = Snapshot(second);
            string delta1 = Delta(before, firstState), delta2 = Delta(firstState, after);
            var observations = new List<string>
            {
                "inputs:" + string.Join(",", Args(original, 0).Skip(1).Select(ReviewElementModifiers.Format)) + " / " +
                    string.Join(",", Args(first, 1).Skip(1).Select(ReviewElementModifiers.Format)),
                "enum-inputs:" + string.Join(";", parameters.Skip(1).Where(p => p.ParameterType.IsEnum)
                    .Select(p => p.Name + "=" + string.Join("/", Enum.GetNames(p.ParameterType)
                        .Order(StringComparer.Ordinal).Select(n => n + "=" +
                            Enum.Format(p.ParameterType, Enum.Parse(p.ParameterType, n), "D"))))),
                "first:" + delta1, "second:" + delta2,
                "original-unchanged:" + (Delta(before, Snapshot(original)).Length == 0),
                "first-unchanged:" + (Delta(firstState, Snapshot(first)).Length == 0),
                "type-preserved:" + (first.GetType() == original.GetType() && second.GetType() == original.GetType())
            };
            if (parameters.Skip(1).Any(p => p.IsOptional))
            {
                var omitted = Args(original, 0);
                for (int i = 1; i < omitted.Length; i++)
                    if (parameters[i].IsOptional) omitted[i] = Type.Missing;
                var defaulted = (Element)method.Invoke(null, omitted)!;
                observations.Add("defaults:" + Delta(before, Snapshot(defaulted)));
            }
            // Constructor spelling is diagnostic, since equivalent overloads
            // may be exposed differently on the two hosts.
            if (delta1.Length == 0 && delta2.Length == 0)
                return new("no-visible-change", observations.ToArray());
            return new("observed", observations.ToArray());
        }
        catch (Exception ex) { return new("error:" + ReviewElementModifiers.Error(ex), []); }
    }

    private static SortedDictionary<string, Probe> Capture()
    {
        var methods = typeof(Element).Assembly.GetExportedTypes().Where(t => t.IsAbstract && t.IsSealed)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => !m.ContainsGenericParameters && m.IsDefined(typeof(ExtensionAttribute), false) &&
                Setters.Contains(m.Name) && typeof(Element).IsAssignableFrom(m.ReturnType))
            .Where(m => m.GetParameters() is { Length: > 0 } ps &&
                Types.Contains(ps[0].ParameterType.Name) && typeof(Element).IsAssignableFrom(ps[0].ParameterType));
        var result = new SortedDictionary<string, Probe>(StringComparer.Ordinal);
        foreach (var group in methods.GroupBy(Surface.ReviewMethod, StringComparer.Ordinal))
            result[group.Key] = group.Count() == 1 ? Exercise(group.Single()) : new("ambiguous", []);
        return result;
    }

    internal static string[] Observe()
    {
        var results = Results.Value;
        return ReviewSpecificModifierContracts.Signatures.Select(key => key + " => " +
            (results.TryGetValue(key, out var probe)
                ? probe.State + " | " + string.Join(" | ", probe.Observations) : "missing")).ToArray();
    }

    internal static void Write(string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(Results.Value, new JsonSerializerOptions { WriteIndented = true }));
    }
}
