using System.Reflection;

namespace Compatibility;

// Accessibility option and result declarations are checked structurally. No
// system color query or palette hardening algorithm is accepted here.
internal static class ReviewChartAccessibility
{
    private static readonly string[] TargetNames = ["ForcedColorsTheme", "HardenDiff", "HardenOptions", "HardenResult"];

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
            .Where(p => !(type.Name == "ForcedColorsTheme" && p.Name == "Default"))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod is not null ? "g" : "") + (p.SetMethod is not null ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !(type.Name == "ForcedColorsTheme" && m.Name == "get_Default"))
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "(" +
                string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return TypeName(type) + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var types = TargetNames.Select(name => assembly.GetExportedTypes().Single(t => t.Name == name)).ToArray();
        var options = Activator.CreateInstance(types.Single(t => t.Name == "HardenOptions"))!;
        var maxPasses = options.GetType().GetProperty("MaxPasses")!.GetValue(options);
        return [
            "shape:" + string.Join("/", types.Select(Describe)),
            "defaults:HardenOptions.MaxPasses=" + maxPasses
        ];
    }
}
