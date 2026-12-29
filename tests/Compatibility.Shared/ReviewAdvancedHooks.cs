using System.Reflection;

namespace Compatibility;

// Advanced hook declarations are compared from exported extension methods.
// Only RenderContext extensions are selected, and none is executed.
internal static class ReviewAdvancedHooks
{
    private static readonly string[] TargetNames =
    [
        "UseActivePaneKey",
        "UseCanvasResources",
        "UseDockHost",
        "UseDockLayout",
        "UseDockPanePersisted",
        "UseDockState",
        "UseDrawCommand",
        "UseDrawState",
        "UseIsActivePane",
        "UsePane",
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
        var methods = assembly.GetExportedTypes()
            .Where(t => t.IsAbstract && t.IsSealed)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => TargetNames.Contains(m.Name) && m.GetParameters().FirstOrDefault()?.ParameterType.Name == "RenderContext")
            .Select(Describe)
            .Order(StringComparer.Ordinal);
        return ["advanced-hooks:" + string.Join(";", methods)];
    }
}
