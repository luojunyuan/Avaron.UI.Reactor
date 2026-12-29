using System.Reflection;

namespace Compatibility;

// Advanced factory declarations are compared from the exported Advanced
// Factories type. No factory is invoked by this probe.
internal static class ReviewAdvancedFactories
{
    private static readonly string[] TargetNames =
    [
        "AutoColumns",
        "Column",
        "DataGrid",
        "Markdown",
        "Win2DAnimatedCanvas",
        "Win2DCanvas",
        "Win2DVirtualCanvas",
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

    private static string Describe(MethodInfo method)
        => method.Name + "<" + method.GetGenericArguments().Length + ">("
            + string.Join(",", method.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
            + TypeName(method.ReturnType);

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var type = assembly.GetExportedTypes().Single(t => t.Name == "Factories" &&
            t.GetMethods(BindingFlags.Public | BindingFlags.Static).Any(m => m.Name == "Win2DCanvas"));
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => TargetNames.Contains(m.Name))
            .Select(Describe)
            .Order(StringComparer.Ordinal);
        return ["advanced-factories:" + string.Join(";", methods)];
    }
}
