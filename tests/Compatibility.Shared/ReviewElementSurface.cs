using System.Reflection;

namespace Compatibility;

internal static class ReviewElementSurface
{
    private static readonly HashSet<string> Properties =
    [
        "AnimationConfig", "Attached", "CallSite", "ConnectedAnimationKey", "ContextValues",
        "ElementTransition", "ImplicitTransitions", "InteractionStates", "Key", "KeyframeAnimations",
        "LayoutAnimation", "Margin", "Modifiers", "Padding", "ResourceOverrides", "ScrollAnimation",
        "StaggerConfig", "ThemeBindings", "ThemeTransitions"
    ];

    private static readonly HashSet<string> Methods =
    ["Equals", "GetHashCode", "ToString"];

    private static string TypeName(Type type)
    {
        if (type.IsByRef) return TypeName(type.GetElementType()!) + "&";
        if (type.IsArray) return TypeName(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        if (type.IsGenericParameter) return "!" + type.GenericParameterPosition;
        if (type.IsGenericType)
        {
            string name = type.Name[..type.Name.IndexOf((char)96)];
            return name + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">";
        }
        return type.Name;
    }

    internal static string[] Observe()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Single(t => t.Name == "Element");
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => Properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && Methods.Contains(m.Name))
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return ["element:Element[props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]"];
    }
}
