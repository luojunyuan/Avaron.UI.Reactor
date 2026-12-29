using System.Reflection;

namespace Compatibility;

// Public D3 chart helper declaration inventory. The probe does not call these
// helpers because most return platform elements and brushes.
internal static class ReviewChartHelpers
{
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
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod is not null ? "g" : "") + (p.SetMethod is not null ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name + "<" + m.GetGenericArguments().Length + ">(" +
                string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return TypeName(type) + "[props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var type = assembly.GetExportedTypes().Single(t => t.Name == "D3Charts");
        return ["helpers:" + Describe(type)];
    }
}
