using System.Reflection;

namespace Compatibility;

internal static class ReviewReactorHosts
{
    private static readonly HashSet<string> HostProperties =
    ["OnRenderComplete", "ContentTarget", "OwningWindow", "Reconciler", "EffectiveRenderErrorHandler", "RenderErrorHandler", "Window", "IsIdle", "Stats"];

    private static readonly HashSet<string> ControlProperties =
    ["OnRenderComplete", "ComponentFactory", "Reconciler", "EffectiveRenderErrorHandler", "RenderErrorHandler", "Stats", "ComponentType", "IsIdle", "Props"];

    private static readonly HashSet<string> Methods = ["Dispose", "Mount", "WaitForIdleAsync"];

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

    private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .SelectMany(static assembly =>
        {
            try { return assembly.GetExportedTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
        })
        .Single(t => t.Name == name);

    private static string ObserveType(Type type, string outputName, HashSet<string> properties)
    {
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(c => type.Name != "ReactorHost" || c.GetParameters().Length == 2)
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var renderedProperties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(p => properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var renderedMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && Methods.Contains(m.Name))
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return outputName + ":" + TypeName(type) + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", renderedProperties) +
            "|methods=" + string.Join(";", renderedMethods) + "]";
    }

    internal static string[] Observe() =>
    [
        ObserveType(Find("ReactorHost"), "reactor-host", HostProperties),
        ObserveType(Find("ReactorHostControl"), "reactor-host-control", ControlProperties)
    ];
}
