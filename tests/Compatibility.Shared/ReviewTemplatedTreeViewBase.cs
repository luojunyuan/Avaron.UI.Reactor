using System.Reflection;

namespace Compatibility;

internal static class ReviewTemplatedTreeViewBase
{
    private static readonly HashSet<string> Methods =
    [
        "ApplyControlSetters", "BuildView", "Equals", "GetAllowDrop", "GetCanDragItems",
        "GetCanReorderItems", "GetChildren", "GetHashCode", "GetIsExpanded", "GetKey", "GetRoots",
        "GetSelectionMode", "InvokeExpanding", "InvokeItemInvoked", "ToString"
    ];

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
            .Single(t => t.Name == "TemplatedTreeViewElementBase");
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && Methods.Contains(m.Name) &&
                !(m.Name == "Equals" && m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType.Name == "WpfElement"))
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return ["templated-tree-view-base:" + TypeName(type) + "[new=|props=|methods=" +
            string.Join(";", methods) + "]"];
    }
}
