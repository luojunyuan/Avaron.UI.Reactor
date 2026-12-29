using System.Reflection;

namespace Compatibility;

// Public chart factory and fluent-surface inventory. It does not mount a
// chart, so a matching result is limited to the CLR declaration shape.
internal static class ReviewChartSurface
{
    private static readonly string[] TargetNames = ["ChartElement`1", "Charts"];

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
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "<" + m.GetGenericArguments().Length + ">(" +
                string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return TypeName(type) + "[new=" + string.Join(";", constructors) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var types = TargetNames.Select(name => assembly.GetExportedTypes().Single(t => t.Name == name));
        return ["surface:" + string.Join("/", types.Select(Describe))];
    }
}
