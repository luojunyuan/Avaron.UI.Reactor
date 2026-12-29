using System.Globalization;
using System.IO;
using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PortVerifier;

namespace Compatibility;

// Exercises only data-only modifiers with a fixed, non-native element.
// A match is evidence for these inputs, not an acceptance decision.
internal static class ReviewElementModifiers
{
    private sealed record Probe(string State, string[] Observations);
    private static readonly Lazy<SortedDictionary<string, Probe>> Results = new(Capture);

    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        "WithKey", "Margin", "Padding", "BorderThickness", "CornerRadius",
        "Width", "Height", "Size", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight",
        "HAlign", "VAlign", "HorizontalAlignment", "VerticalAlignment", "Center",
        "Grid", "Canvas", "CenterAt", "Flex", "WrapGridColumnSpan", "WrapGridRowSpan",
        "HorizontalContentAlignment", "VerticalContentAlignment", "IsVisible",
        "MarginInlineStart", "MarginInlineEnd", "PaddingInlineStart", "PaddingInlineEnd",
        "BorderInlineStart", "BorderInlineEnd", "Opacity", "Rotation", "TransformOrigin",
        "IsEnabled", "IsHitTestVisible", "IsTabStop", "TabIndex", "FontSize",
        "AutomationId", "AutomationName", "HelpText", "ItemStatus", "FullDescription",
        "HierarchyLevel", "Required", "PositionInSet", "AccessKey", "RequestedTheme",
        "Scale", "Translation", "CenterPoint", "SoundMode"
    };

    private static readonly string[] Fields =
    [
        "Key", "Margin", "Padding", "BorderThickness", "CornerRadius",
        "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight",
        "HorizontalAlignment", "VerticalAlignment", "HorizontalContentAlignment",
        "VerticalContentAlignment", "IsVisible", "MarginInlineStart", "MarginInlineEnd",
        "PaddingInlineStart", "PaddingInlineEnd", "BorderInlineStart", "BorderInlineEnd",
        "Opacity", "Rotation", "TransformOrigin", "IsEnabled", "IsHitTestVisible",
        "IsTabStop", "TabIndex", "FontSize", "AutomationId", "AutomationName", "HelpText", "ItemStatus",
        "FullDescription", "HierarchyLevel", "Required", "IsRequiredForForm", "PositionInSet",
        "SizeOfSet", "Level", "AccessKey", "RequestedTheme", "Scale", "Translation", "CenterPoint",
        "ElementSoundMode", "GridAttached.Row", "GridAttached.Column", "GridAttached.RowSpan", "GridAttached.ColumnSpan",
        "CanvasAttached.Left", "CanvasAttached.Top", "CanvasAttached.AnchorX", "CanvasAttached.AnchorY",
        "WrapGridAttached.RowSpan", "WrapGridAttached.ColumnSpan",
        "FlexAttached.Grow", "FlexAttached.Shrink", "FlexAttached.Basis", "FlexAttached.MinWidth",
        "FlexAttached.MinHeight", "FlexAttached.AlignSelf", "FlexAttached.Position",
        "FlexAttached.Left", "FlexAttached.Top", "FlexAttached.Right", "FlexAttached.Bottom"
    ];

    private static object? Get(object? value, string name) =>
        value?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(value);

    internal static string Format(object? value)
    {
        if (value is null) return "null";
        if (value is bool b) return b ? "true" : "false";
        if (value is string s) return JsonSerializer.Serialize(s);
        if (value is Enum e) return e.ToString();
        if (value is double d) return d.ToString("R", CultureInfo.InvariantCulture);
        if (value is float f) return f.ToString("R", CultureInfo.InvariantCulture);
        if (value is DateTimeOffset dto) return dto.ToString("O", CultureInfo.InvariantCulture);
        if (value is DateTime dt) return dt.ToString("O", CultureInfo.InvariantCulture);
        if (value is TimeSpan duration) return duration.ToString("c", CultureInfo.InvariantCulture);
        if (value is DateOnly date) return date.ToString("O", CultureInfo.InvariantCulture);
        if (value is TimeOnly time) return time.ToString("O", CultureInfo.InvariantCulture);
        if (value is Guid guid) return guid.ToString("D");
        if (value is Uri uri) return "Uri(" + Format(uri.OriginalString) + ")";
        if (value is TextBlockElement text) return "TextBlockElement(" + Format(text.Content) + ")";
        if (value is Element element) return "Element:" + element.GetType().Name;
        if (value is IReadOnlyList<Element> elements)
            return "Elements[" + string.Join(",", elements.Take(8).Select(Format)) + "]:" + elements.Count;
        if (value is IReadOnlyList<string> strings)
            return "Strings[" + string.Join(",", strings.Take(8).Select(Format)) + "]:" + strings.Count;
        if (value is Vector2 v2) return "Vector2(" + Format(v2.X) + "," + Format(v2.Y) + ")";
        if (value is Vector3 v3) return "Vector3(" + Format(v3.X) + "," + Format(v3.Y) + "," + Format(v3.Z) + ")";
        if (value.GetType().FullName is "System.Windows.Media.FontFamily" or "Microsoft.UI.Xaml.Media.FontFamily")
            return "FontFamily(" + Format(Get(value, "Source")) + ")";
        if (value.GetType().FullName == "System.Windows.FontStyle") return value.ToString() ?? "";
        if (value.GetType().FullName == "System.Windows.FontWeight")
            return value.GetType().GetMethod("ToOpenTypeWeight", Type.EmptyTypes)?.Invoke(value, null)?.ToString() ?? "";
        if (value.GetType().FullName == "Windows.UI.Text.FontWeight")
            return (value.GetType().GetField("Weight")?.GetValue(value) ?? Get(value, "Weight"))?.ToString() ?? "";
        if (value.GetType().FullName == "Avaron.UI.Reactor.Typography.TextDecorations")
        {
            if (Get(value, "Native") is not IEnumerable decorations) return "None";
            var locations = new List<string>();
            foreach (var decoration in decorations)
                if (Get(decoration, "Location") is { } location) locations.Add(location.ToString() ?? "");
            return locations.Count == 0 ? "None" : string.Join(", ", locations.Order(StringComparer.Ordinal));
        }
        if (value is IFormattable n && value.GetType().IsPrimitive) return n.ToString(null, CultureInfo.InvariantCulture);
        if (value.GetType().Name is "Thickness" or "CornerRadius")
        {
            string[] sides = value.GetType().Name == "Thickness"
                ? ["Left", "Top", "Right", "Bottom"]
                : ["TopLeft", "TopRight", "BottomRight", "BottomLeft"];
            return value.GetType().Name + "(" + string.Join(",", sides.Select(s => Format(Get(value, s)))) + ")";
        }
        return "unsupported:" + value.GetType().Name;
    }

    internal static Dictionary<string, string> Snapshot(Element element)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var modifiers = Get(element, "Modifiers");
        var layout = Get(modifiers, "Layout");
        var visual = Get(modifiers, "Visual");
        var accessibility = Get(element, "Accessibility") ?? Get(modifiers, "Accessibility");
        var attached = new Dictionary<string, object>(StringComparer.Ordinal);
        if (Get(element, "Attached") is IEnumerable entries)
            foreach (var entry in entries)
                if (entry is not null && Get(entry, "Key") is Type key && Get(entry, "Value") is { } item)
                    attached[key.Name] = item;
        foreach (var name in Fields)
        {
            object? value;
            if (name == "Key") value = Get(element, name);
            else if (name.Contains('.'))
            {
                var parts = name.Split('.');
                value = Get(attached.GetValueOrDefault(parts[0]), parts[1]);
            }
            else
            {
                value = Get(modifiers, name) ?? Get(layout, name) ?? Get(visual, name) ?? Get(accessibility, name);
                if (name == "IsVisible" && value is null && Get(modifiers, "Visibility") is Enum visibility)
                    value = visibility.ToString() == "Visible";
            }
            result[name] = Format(value);
        }
        return result;
    }

    private static string Delta(Dictionary<string, string> before, Dictionary<string, string> after) =>
        string.Join(";", Fields.Where(k => before[k] != after[k]).Select(k => k + "=" + after[k]));

    internal static bool TryArgument(Type type, int variant, int index, out object? value)
    {
        value = null;
        var t = Nullable.GetUnderlyingType(type) ?? type;
        if (t == typeof(string)) value = variant == 0 ? "probe-key" : "other-key";
        else if (t == typeof(bool)) value = variant == 0;
        else if (t == typeof(double)) value = (variant == 0 ? 2.25 : 7.5) + index;
        else if (t == typeof(float)) value = (float)((variant == 0 ? 2.25 : 7.5) + index);
        else if (t == typeof(int)) value = (variant == 0 ? 2 : 7) + index;
        else if (t == typeof(DateTimeOffset)) value = new DateTimeOffset(2025, 1, variant == 0 ? 2 : 4, 3, 4, 5, TimeSpan.Zero);
        else if (t == typeof(DateTime)) value = new DateTime(2025, 1, variant == 0 ? 2 : 4, 3, 4, 5, DateTimeKind.Utc);
        else if (t == typeof(TimeSpan)) value = TimeSpan.FromSeconds(variant == 0 ? 1.25 : 2.5);
        else if (t == typeof(DateOnly)) value = new DateOnly(2025, 1, variant == 0 ? 2 : 4);
        else if (t == typeof(TimeOnly)) value = new TimeOnly(3, variant == 0 ? 4 : 8, 5);
        else if (t == typeof(Guid)) value = new Guid(variant == 0 ? "00000000-0000-0000-0000-000000000001" : "00000000-0000-0000-0000-000000000002");
        else if (t == typeof(Uri)) value = new Uri(variant == 0 ? "https://example.invalid/a" : "https://example.invalid/b");
        else if (t == typeof(Vector3)) value = variant == 0 ? new Vector3(2.25f, 3.25f, 4.25f) : new Vector3(7.5f, 8.5f, 9.5f);
        else if (t.FullName is "System.Windows.Media.FontFamily" or "Microsoft.UI.Xaml.Media.FontFamily")
        {
            var ctor = t.GetConstructor([typeof(string)]);
            if (ctor is null) return false;
            value = ctor.Invoke([variant == 0 ? "Arial" : "Consolas"]);
        }
        else if (t.FullName == "System.Windows.FontStyle")
        {
            value = t.Assembly.GetType("System.Windows.FontStyles")?.GetProperty(variant == 0 ? "Italic" : "Oblique")?.GetValue(null);
            if (value is null) return false;
        }
        else if (t.FullName == "System.Windows.FontWeight")
        {
            value = t.Assembly.GetType("System.Windows.FontWeights")?.GetProperty(variant == 0 ? "Bold" : "Normal")?.GetValue(null);
            if (value is null) return false;
        }
        else if (t.FullName == "Windows.UI.Text.FontWeight")
        {
            value = Activator.CreateInstance(t);
            var field = t.GetField("Weight");
            var property = t.GetProperty("Weight");
            if (field is not null) field.SetValue(value, (ushort)(variant == 0 ? 700 : 400));
            else if (property?.SetMethod is not null) property.SetValue(value, (ushort)(variant == 0 ? 700 : 400));
            else return false;
        }
        else if (t.FullName == "Avaron.UI.Reactor.Typography.TextDecorations")
        {
            value = t.GetProperty(variant == 0 ? "Underline" : "Strikethrough")?.GetValue(null);
            if (value is null) return false;
        }
        else if (t.IsEnum)
        {
            var names = Enum.GetNames(t);
            (string First, string Second)? pair = t.Name switch
            {
                "ExpandDirection" => ("Up", "Down"),
                "NavigationViewShoulderNavigationEnabled" => ("Always", "Never"),
                "PasswordRevealMode" => ("Peek", "Hidden"),
                "LineStackingStrategy" => ("BlockLineHeight", "MaxHeight"),
                "TextReadingOrder" => ("Default", "DetectFromContent"),
                "TickPlacement" => ("TopLeft", "BottomRight"),
                "ScrollBarVisibility" => ("Visible", "Hidden"),
                "TextWrapping" => ("Wrap", "NoWrap"),
                "TextDecorations" => ("Underline", "Strikethrough"),
                _ => null
            };
            if (pair is { } required)
            {
                string name = variant == 0 ? required.First : required.Second;
                if (!names.Contains(name)) return false;
                value = Enum.Parse(t, name);
                return true;
            }
            string? chosen = (variant == 0 ? new[] { "Center", "Right", "Bottom", "Stretch", "Visible", "Horizontal", "Dark" }
                : new[] { "Left", "Top", "Bottom", "Stretch", "Visible", "Light", "Center" }).FirstOrDefault(names.Contains);
            chosen ??= variant == 0 ? names.Order(StringComparer.Ordinal).FirstOrDefault()
                : names.Order(StringComparer.Ordinal).LastOrDefault();
            if (chosen is null) return false;
            value = Enum.Parse(t, chosen);
        }
        else if (t.FullName is "System.Windows.Thickness" or "Microsoft.UI.Xaml.Thickness" or
                 "System.Windows.CornerRadius" or "Microsoft.UI.Xaml.CornerRadius")
        {
            var ctor = t.GetConstructor([typeof(double), typeof(double), typeof(double), typeof(double)]);
            if (ctor is null) return false;
            double start = variant == 0 ? 2.25 : 7.5;
            value = ctor.Invoke([start, start + 1, start + 2, start + 3]);
        }
        else return false;
        return true;
    }

    internal static string Error(Exception ex)
    {
        while (ex is TargetInvocationException { InnerException: { } inner }) ex = inner;
        return ex is ArgumentException arg ? ex.GetType().Name + ":" + arg.ParamName : ex.GetType().Name;
    }

    private static Probe Exercise(MethodInfo definition)
    {
        MethodInfo method;
        try { method = definition.MakeGenericMethod(typeof(TextBlockElement)); }
        catch (ArgumentException) { return new("unsupported-constraint", []); }
        var parameters = method.GetParameters();
        for (int i = 1; i < parameters.Length; i++)
            if (!TryArgument(parameters[i].ParameterType, 0, i, out _))
                return new("unsupported-argument:" + parameters[i].ParameterType.Name, []);

        var observations = new List<string>();
        try
        {
            Element original = new TextBlockElement("probe");
            var before = Snapshot(original);
            object?[] Args(Element receiver, int variant)
            {
                var args = new object?[parameters.Length];
                args[0] = receiver;
                for (int i = 1; i < args.Length; i++)
                {
                    if (!TryArgument(parameters[i].ParameterType, variant, i, out args[i]))
                        throw new InvalidOperationException("Unsupported argument");
                    if (definition.Name is "Opacity" or "TransformOrigin" && args[i] is float or double)
                    {
                        double fraction = (variant == 0 ? 0.2 : 0.65) + i * 0.05;
                        args[i] = parameters[i].ParameterType == typeof(float) ? (object)(float)fraction : fraction;
                    }
                }
                return args;
            }
            var first = (Element)method.Invoke(null, Args(original, 0))!;
            var firstState = Snapshot(first);
            var second = (Element)method.Invoke(null, Args(first, 1))!;
            var after = Snapshot(second);
            observations.Add("inputs:" + string.Join(",", Args(original, 0).Skip(1).Select(Format)) + " / " +
                string.Join(",", Args(first, 1).Skip(1).Select(Format)));
            observations.Add("first:" + Delta(before, firstState));
            observations.Add("second:" + Delta(firstState, after));
            observations.Add("original-unchanged:" + (Delta(before, Snapshot(original)).Length == 0));
            observations.Add("first-unchanged:" + (Delta(firstState, Snapshot(first)).Length == 0));
            observations.Add("type-preserved:" + (first.GetType() == original.GetType() && second.GetType() == original.GetType()));
            observations.Add("content:" + ((TextBlockElement)second).Content);
            if (parameters.Skip(1).Any(p => p.IsOptional))
            {
                var omitted = new object?[parameters.Length];
                omitted[0] = original;
                for (int i = 1; i < omitted.Length; i++)
                    omitted[i] = parameters[i].IsOptional ? Type.Missing : Args(original, 0)[i];
                var defaulted = (Element)method.Invoke(null, omitted)!;
                observations.Add("defaults:" + Delta(before, Snapshot(defaulted)));
            }
            return new("observed", observations.ToArray());
        }
        catch (Exception ex) { return new("error:" + Error(ex), observations.ToArray()); }
    }

    private static SortedDictionary<string, Probe> Capture()
    {
        var candidates = typeof(Element).Assembly.GetExportedTypes()
            .Where(t => t.IsAbstract && t.IsSealed)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => Allowed.Contains(m.Name) && m.IsGenericMethodDefinition &&
                m.GetGenericArguments().Length == 1 && m.IsDefined(typeof(ExtensionAttribute), false))
            .Where(m => m.GetParameters() is { Length: > 0 } ps && ps[0].ParameterType.IsGenericParameter);
        var result = new SortedDictionary<string, Probe>(StringComparer.Ordinal);
        foreach (var group in candidates.GroupBy(Surface.ReviewMethod, StringComparer.Ordinal))
            result[group.Key] = group.Count() == 1 ? Exercise(group.Single()) : new("ambiguous", []);
        return result;
    }

    internal static string[] Observe()
    {
        var results = Results.Value;
        return ReviewModifierContracts.Signatures.Select(key => key + " => " +
            (results.TryGetValue(key, out var probe)
                ? probe.State + " | " + string.Join(" | ", probe.Observations) : "missing")).ToArray();
    }

    internal static void Write(string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(Results.Value, new JsonSerializerOptions { WriteIndented = true }));
    }
}
