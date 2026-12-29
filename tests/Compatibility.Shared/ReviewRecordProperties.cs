using System.IO;
using Expression = System.Linq.Expressions.Expression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PortVerifier;

namespace Compatibility;

// Tests init-only properties on a bounded set of unmounted descriptor records.
// Native controls and callbacks are deliberately outside this probe.
internal static class ReviewRecordProperties
{
    private sealed record Probe(string State, string[] Observations);
    private static readonly NullabilityInfoContext Nullability = new();
    private static readonly Lazy<SortedDictionary<string, Probe>> Results = new(Capture);
    private static readonly HashSet<string> AdditionalTypes = new(StringComparer.Ordinal)
    {
        "BorderElement", "CanvasElement", "WrapGridElement", "RadioButtonsElement", "ListBoxElement",
        "PivotElement", "RefreshContainerElement", "SelectorBarElement", "FlipViewElement",
        "DropDownButtonElement", "ViewboxElement", "BreadcrumbBarElement", "RepeatButtonElement",
        "HyperlinkButtonElement", "ProgressElement", "ScrollViewElement", "CalendarViewElement",
        "CalendarDatePickerElement", "RichEditBoxElement", "PathElement", "SplitButtonElement",
        "ToggleSplitButtonElement", "PipsPagerElement", "RatingControlElement", "TreeViewElement"
    };
    // These records have in-memory, parameterless constructors. No window or
    // control is created by the probe.
    private static readonly HashSet<string> PlainTypes = new(StringComparer.Ordinal)
    {
        "LayoutModifiers", "VisualModifiers", "AccessibilityModifiers", "ElementModifiers",
        "FieldDescriptor", "MarkdownOptions", "WindowSpec"
    };

    private static bool InitOnly(PropertyInfo property) => property.SetMethod?.IsPublic == true &&
        property.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(t => t.FullName == "System.Runtime.CompilerServices.IsExternalInit");

    private static bool Argument(Type type, int variant, out object? value)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        value = null;
        if (t == typeof(object))
        {
            value = variant == 0 ? "probe-object" : 7;
            return true;
        }
        if (t == typeof(Type))
        {
            value = variant == 0 ? typeof(string) : typeof(int);
            return true;
        }
        if (typeof(Element).IsAssignableFrom(t) && t.IsAssignableFrom(typeof(TextBlockElement)))
        {
            value = new TextBlockElement(variant == 0 ? "child-a" : "child-b");
            return true;
        }
        Type? item = t.IsArray ? t.GetElementType() : t.IsGenericType &&
            t.GetGenericTypeDefinition() is var g && (g == typeof(IReadOnlyList<>) || g == typeof(IReadOnlyCollection<>) ||
                g == typeof(IEnumerable<>) || g == typeof(IList<>) || g == typeof(ICollection<>))
                ? t.GetGenericArguments()[0] : null;
        if (item == typeof(string) || item == typeof(Element))
        {
            Array array = Array.CreateInstance(item, variant == 0 ? 2 : 1);
            for (int i = 0; i < array.Length; i++)
                array.SetValue(item == typeof(string) ? (variant == 0 ? "a" + i : "b" + i) :
                    new TextBlockElement(variant == 0 ? "child-a" + i : "child-b" + i), i);
            if (!t.IsInstanceOfType(array)) return false;
            value = array;
            return true;
        }
        bool supported = ReviewSpecificModifiers.Scalar(t) || t == typeof(DateTimeOffset) || t == typeof(DateTime) ||
            t == typeof(TimeSpan) || t == typeof(DateOnly) || t == typeof(TimeOnly) || t == typeof(Guid) || t == typeof(Uri);
        return supported && ReviewElementModifiers.TryArgument(type, variant, 0, out value);
    }

    private static string Delta(Dictionary<string, string> before, Dictionary<string, string> after) =>
        string.Join(";", after.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Where(p => before.GetValueOrDefault(p.Key) != p.Value).Select(p => p.Key + "=" + p.Value));

    private static object? Create(Type type)
    {
        if (typeof(Element).IsAssignableFrom(type))
            return ReviewSpecificModifiers.Create(type, out _) is { } element
                ? element with { Key = "record-review-key" } : null;
        return PlainTypes.Contains(type.Name) ? type.GetConstructor(Type.EmptyTypes)?.Invoke(null) : null;
    }

    private static Dictionary<string, string> Snapshot(object value)
    {
        if (value is Element element) return ReviewSpecificModifiers.Snapshot(element);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(p => p.GetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0))
        {
            if (!Argument(p.PropertyType, 0, out _) && !typeof(Delegate).IsAssignableFrom(p.PropertyType)) continue;
            try
            {
                var v = p.GetValue(value);
                result[p.Name] = v is Type t ? "type:" + t.FullName :
                    v is Delegate ? "callback" : ReviewElementModifiers.Format(v);
            }
            catch (Exception ex) { result[p.Name] = "unavailable:" + ReviewElementModifiers.Error(ex); }
        }
        return result;
    }

    private static string Metadata(PropertyInfo property)
    {
        static string Shape(NullabilityInfo info) => info.ReadState + "/" + info.WriteState +
            (info.ElementType is { } element ? "[" + Shape(element) + "]" : "") +
            (info.GenericTypeArguments.Length > 0 ? "<" + string.Join(",", info.GenericTypeArguments.Select(Shape)) + ">" : "");
        static string TypeShape(Type type)
        {
            if (type.IsArray) return TypeShape(type.GetElementType()!) + "[]";
            if (type.IsByRef) return TypeShape(type.GetElementType()!) + "&";
            if (type.IsGenericType)
                return type.GetGenericTypeDefinition().FullName + "<" +
                    string.Join(",", type.GetGenericArguments().Select(TypeShape)) + ">";
            string name = type.FullName ?? type.Name;
            if (name.StartsWith("Avaron.UI.Reactor.", StringComparison.Ordinal) ||
                name.StartsWith("Microsoft.UI.Reactor.", StringComparison.Ordinal) ||
                name.StartsWith("System.Windows.", StringComparison.Ordinal) ||
                name.StartsWith("Microsoft.UI.Xaml.", StringComparison.Ordinal)) name = "@mapped:" + type.Name;
            if (type.IsEnum)
                name += ":" + Enum.GetUnderlyingType(type).FullName + ":flags=" + type.IsDefined(typeof(FlagsAttribute), false);
            return name;
        }
        return "metadata:required=" + property.IsDefined(typeof(RequiredMemberAttribute), false) +
            ";type=" + TypeShape(property.PropertyType) + ";nullable=" + Shape(Nullability.Create(property));
    }

    private static string Sibling(Type type, PropertyInfo property, MethodInfo clone, object? value)
    {
        string[] candidates = type.Name switch
        {
            "LayoutModifiers" => ["Width", "Height"],
            "VisualModifiers" => ["Opacity", "Rotation"],
            "AccessibilityModifiers" => ["HelpText", "Level"],
            "ElementModifiers" when property.Name is "Opacity" or "Rotation" or "CornerRadius" or "BorderThickness" => ["Opacity", "Rotation"],
            "ElementModifiers" => ["Width", "Height"],
            "FieldDescriptor" => ["Order", "Category"],
            "MarkdownOptions" => ["MaxInputBytes", "CodeFontFamily"],
            "WindowSpec" => ["Title", "Width"],
            _ => []
        };
        var sibling = candidates.Where(n => n != property.Name).Select(n => type.GetProperty(n))
            .FirstOrDefault(p => p is not null && Argument(p.PropertyType, 0, out _));
        if (sibling is null || !Argument(sibling.PropertyType, 0, out var seed)) return "sibling:unavailable";
        var original = Create(type)!;
        sibling.SetValue(original, seed);
        var copy = clone.Invoke(original, null)!;
        property.SetValue(copy, value);
        return "sibling:" + sibling.Name + ":" + Equals(sibling.GetValue(original), seed) + "/" +
            Equals(sibling.GetValue(copy), seed);
    }

    private static Probe ExerciseCallback(Type type, PropertyInfo property)
    {
        var invoke = property.PropertyType.GetMethod("Invoke");
        if (invoke is null || invoke.GetParameters().Length > 3) return new("unsupported-callback", []);
        var parameters = invoke.GetParameters();
        var argsA = new object?[parameters.Length];
        var argsB = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
            if (parameters[i].ParameterType.IsByRef || !Argument(parameters[i].ParameterType, 0, out argsA[i]) ||
                !Argument(parameters[i].ParameterType, 1, out argsB[i])) return new("unsupported-callback-argument", []);
        object? returnA = null, returnB = null;
        if (invoke.ReturnType != typeof(void) &&
            (!Argument(invoke.ReturnType, 0, out returnA) || !Argument(invoke.ReturnType, 1, out returnB)))
            return new("unsupported-callback-return", []);
        try
        {
            var calls = new List<string>();
            Delegate Callback(string label, object? result)
            {
                Func<object?[], object?> handler = values =>
                {
                    calls.Add(label + "(" + string.Join(",", values.Select(ReviewElementModifiers.Format)) + ")");
                    return result;
                };
                var expressions = parameters.Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
                var values = Expression.NewArrayInit(typeof(object), expressions.Select(p => Expression.Convert(p, typeof(object))));
                var call = Expression.Invoke(Expression.Constant(handler), values);
                Expression body = invoke.ReturnType == typeof(void)
                    ? Expression.Block(call, Expression.Empty()) : Expression.Convert(call, invoke.ReturnType);
                return Expression.Lambda(property.PropertyType, body, expressions).Compile();
            }
            var original = Create(type);
            var clone = type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance);
            if (original is null || clone is null) return new("unsupported-constructor-or-clone", []);
            var initial = property.GetValue(original);
            var a = Callback("a", returnA);
            var b = Callback("b", returnB);
            var first = clone.Invoke(original, null)!;
            property.SetValue(first, a);
            var second = clone.Invoke(first, null)!;
            property.SetValue(second, b);
            var results = new List<string>();
            string Call(Delegate callback, object?[] args) => ReviewElementModifiers.Format(callback.DynamicInvoke(args));
            results.Add("returns:" + Call((Delegate)property.GetValue(first)!, argsA) + "/" +
                Call((Delegate)property.GetValue(second)!, argsB) + "/" + Call((Delegate)property.GetValue(first)!, argsA));
            results.Add("calls:" + string.Join("|", calls));
            results.Add("original-unchanged:" + ReferenceEquals(initial, property.GetValue(original)));
            results.Add("callbacks-preserved:" + (ReferenceEquals(a, property.GetValue(first)) && ReferenceEquals(b, property.GetValue(second))));
            if (original is Element originalElement)
                results.Add("key-preserved:" + (((Element)first).Key == originalElement.Key && ((Element)second).Key == originalElement.Key));
            if (Nullability.Create(property).WriteState == NullabilityState.Nullable)
            {
                var cleared = clone.Invoke(second, null)!;
                property.SetValue(cleared, null);
                results.Add("clear:" + (property.GetValue(cleared) is null) + " | prior:" + ReferenceEquals(b, property.GetValue(second)));
            }
            if (original is not Element) results.Add(Metadata(property));
            results.Add("enum:" + string.Join(";", parameters.Select(p => EnumShape(p.ParameterType))
                .Append(EnumShape(invoke.ReturnType)).Select((shape, i) => shape.Length == 0 ? "" : i + "=" + shape)
                .Where(shape => shape.Length != 0)));
            return new("observed", results.ToArray());
        }
        catch (Exception ex) { return new("error:" + ReviewElementModifiers.Error(ex), []); }
    }

    private static Probe Exercise(Type type, PropertyInfo property)
    {
        if (typeof(Delegate).IsAssignableFrom(property.PropertyType)) return ExerciseCallback(type, property);
        if (!Argument(property.PropertyType, 0, out var a) || !Argument(property.PropertyType, 1, out var b))
            return new("unsupported-type:" + property.PropertyType.Name, []);
        if (property.Name == "PasswordChar" && property.PropertyType == typeof(string)) { a = "*"; b = "#"; }
        if (property.Name == "Opacity" && (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) == typeof(double))
        { a = 0.25d; b = 0.75d; }
        try
        {
            var original = Create(type);
            var clone = type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance);
            if (original is null || clone is null) return new("unsupported-constructor-or-clone", []);
            string Read(object instance) => ReviewElementModifiers.Format(property.GetValue(instance));
            var before = Snapshot(original);
            string initial = Read(original);
            var first = clone.Invoke(original, null)!;
            bool cloneEqual = original.Equals(first);
            bool cloneHash = original.GetHashCode() == first.GetHashCode();
            property.SetValue(first, a);
            var firstState = Snapshot(first);
            string firstValue = Read(first);
            var second = clone.Invoke(first, null)!;
            property.SetValue(second, b);
            var result = new List<string>
            {
                "inputs:" + ReviewElementModifiers.Format(a) + " / " + ReviewElementModifiers.Format(b),
                "enum:" + EnumShape(property.PropertyType),
                "initial:" + initial,
                "first:" + firstValue,
                "second:" + Read(second),
                "original-unchanged:" + (Read(original) == initial && Delta(before, Snapshot(original)).Length == 0),
                "first-unchanged:" + (Read(first) == firstValue && Delta(firstState, Snapshot(first)).Length == 0),
                "clone-distinct:" + (!ReferenceEquals(original, first) && !ReferenceEquals(first, second)),
                "clone-equality:" + cloneEqual + "/" + cloneHash,
                "copy-equality:" + original.Equals(first) + "/" + first.Equals(second),
                "type-preserved:" + (first.GetType() == type && second.GetType() == type)
            };
            if (original is Element originalElement)
                result.Insert(result.Count - 1, "key-preserved:" + (((Element)first).Key == originalElement.Key && ((Element)second).Key == originalElement.Key));
            bool nullable = Nullable.GetUnderlyingType(property.PropertyType) is not null ||
                !property.PropertyType.IsValueType && Nullability.Create(property).WriteState == NullabilityState.Nullable;
            if (nullable)
            {
                var cleared = clone.Invoke(second, null)!;
                property.SetValue(cleared, null);
                result.Add("clear:" + Read(cleared) + " | prior:" + Read(second));
                if (original is not Element)
                {
                    var empty = clone.Invoke(original, null)!;
                    property.SetValue(empty, null);
                    result.Add("clear-equality:" + cleared.Equals(original) + "/" + empty.Equals(original) +
                        ";hash:" + (cleared.GetHashCode() == original.GetHashCode()) + "/" +
                        (empty.GetHashCode() == original.GetHashCode()));
                }
            }
            if (original is not Element)
            {
                result.Add(Sibling(type, property, clone, a));
                result.Add(Metadata(property));
            }
            if (firstValue == initial && Read(second) == initial)
                return new("no-visible-change", result.ToArray());
            return new("observed", result.ToArray());
        }
        catch (Exception ex) { return new("error:" + ReviewElementModifiers.Error(ex), []); }
    }

    private static string EnumShape(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return !type.IsEnum ? "" : string.Join("/", Enum.GetNames(type).Order(StringComparer.Ordinal)
            .Select(n => n + "=" + Enum.Format(type, Enum.Parse(type, n), "D")));
    }

    private static SortedDictionary<string, Probe> Capture()
    {
        var result = new SortedDictionary<string, Probe>(StringComparer.Ordinal);
        var types = new[] { typeof(Element).Assembly, typeof(LinearScale).Assembly }.Distinct()
            .SelectMany(a => a.GetExportedTypes())
            .Where(t => ((ReviewSpecificModifiers.Types.Contains(t.Name) || AdditionalTypes.Contains(t.Name)) &&
                typeof(Element).IsAssignableFrom(t)) || PlainTypes.Contains(t.Name))
            .GroupBy(t => t.Name).Where(g => g.Count() == 1).Select(g => g.Single());
        foreach (var type in types)
        {
            string owner = Surface.ReviewKind(type) + " " + Surface.ReviewName(type);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                         .Where(p => p.GetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0 &&
                             InitOnly(p) && !Surface.ReviewObsolete(p)))
            {
                if (Surface.ReviewProperty(property) is not { } signature) continue;
                result.Add(owner + " | " + signature, Exercise(type, property));
            }
        }
        return result;
    }

    private static string[] Observe(string[] signatures)
    {
        var results = Results.Value;
        return signatures.Select(key => key + " => " +
            (results.TryGetValue(key, out var probe)
                ? probe.State + " | " + string.Join(" | ", probe.Observations) : "missing")).ToArray();
    }

    internal static string[] Observe() => Observe(ReviewRecordPropertyContracts.Signatures);
    internal static string[] ObserveNext() => Observe(ReviewRecordPropertyContractsNext.Signatures);
    internal static string[] ObservePlain() => Observe(ReviewPlainRecordContracts.Signatures);

    internal static void Write(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(Results.Value, new JsonSerializerOptions { WriteIndented = true }));
}
