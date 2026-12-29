using System.Reflection;

namespace Compatibility;

// The upstream accessibility descriptors live in a namespace that differs
// from the older charting aliases. This probe selects that public namespace
// explicitly and compares its record shape and value semantics on both hosts.
internal static class ReviewChartSeriesDescriptor
{
    private static string TypeName(Type type)
    {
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
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod is not null ? "g" : "") + (p.SetMethod is not null ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return type.Name + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe()
    {
        var assembly = typeof(ArcGenerator).Assembly;
        var types = assembly.GetExportedTypes()
            .Where(type => type.Namespace?.Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal)
                == "Avaron.UI.Reactor.Charting.Accessibility")
            .ToDictionary(type => type.Name, StringComparer.Ordinal);
        var pointType = types["ChartPointDescriptor"];
        var seriesType = types["ChartSeriesDescriptor"];
        var points = Array.CreateInstance(pointType, 1);
        points.SetValue(Activator.CreateInstance(pointType, "Jan", 12.5, "12.5"), 0);
        var series = Activator.CreateInstance(seriesType, "Revenue", points)!;
        var same = Activator.CreateInstance(seriesType, "Revenue", points)!;
        string Value(object value) => (value.ToString() ?? "")
            .Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);
        return
        [
            "shape:" + Describe(pointType) + "/" + Describe(seriesType),
            "records:" + Value(series) + "/" + series.Equals(same)
        ];
    }
}
