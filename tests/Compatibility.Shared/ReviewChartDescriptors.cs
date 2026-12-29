using System.Reflection;

namespace Compatibility;

// Structural and small value probes for the public chart descriptor surface.
// This deliberately stays outside the renderer so the result does not claim
// that a chart was mounted or painted.
internal static class ReviewChartDescriptors
{
    private static readonly string[] TargetNames =
    [
        "ChartAxisDescriptor", "ChartPalette", "ChartPointDescriptor",
        "ChartRange", "ChartViewport"
    ];

    private static string TypeName(Type type)
    {
        if (type.IsByRef) return TypeName(type.GetElementType()!) + "&";
        if (type.IsArray) return TypeName(type.GetElementType()!) + "[]";
        if (type.IsGenericParameter) return "!" + type.GenericParameterPosition;
        if (type.IsGenericType)
        {
            string name = type.Name[..type.Name.IndexOf('`')];
            return name + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">";
        }
        return type.Name;
    }

    private static string Describe(Type type)
    {
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod is not null ? "g" : "") + (p.SetMethod is not null ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "(" +
                string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return type.Name + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    private static object Create(Type type, params object?[] args) =>
        Activator.CreateInstance(type, args) ?? throw new InvalidOperationException(type.Name);

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var types = TargetNames.ToDictionary(
            name => name,
            name =>
            {
                var candidates = assembly.GetExportedTypes().Where(t => t.Name == name).ToArray();
                string Namespace(Type type) => type.Namespace?.Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal) ?? "";
                if (name != "ChartPalette" && candidates.FirstOrDefault(t => Namespace(t) == "Avaron.UI.Reactor.Charting") is { } charting)
                    return charting;
                return candidates.Single(t => Namespace(t) == "Avaron.UI.Reactor.Charting.Accessibility");
            },
            StringComparer.Ordinal);

        var point = Create(types["ChartPointDescriptor"], "Jan", 12.5, "12.5");
        var range = Create(types["ChartRange"], 1d, 9d);
        var axisType = types["ChartAxisDescriptor"].GetProperty("AxisType")!.PropertyType;
        var axis = Create(types["ChartAxisDescriptor"], Enum.Parse(axisType, "X"), "time", 0d, 10d, "s");
        var viewport = Create(types["ChartViewport"], 0d, 10d, -2d, 2d);
        string Value(object value) => (value.ToString() ?? "").Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);
        string records = "records:" + string.Join("/", [
            Value(range), Value(axis), Value(point), Value(viewport),
            range.Equals(Create(types["ChartRange"], 1d, 9d)).ToString(),
            axis.Equals(Create(types["ChartAxisDescriptor"], Enum.Parse(axisType, "X"), "time", 0d, 10d, "s")).ToString()
        ]);

        var shape = "shape:" + string.Join("/", TargetNames.Select(name => Describe(types[name])));
        return [shape, records];
    }
}
