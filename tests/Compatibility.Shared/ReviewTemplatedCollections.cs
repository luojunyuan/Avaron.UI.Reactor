using System.Reflection;

namespace Compatibility;

internal static class ReviewTemplatedCollections
{
    private static readonly HashSet<string> ListProperties =
    [
        "OnSelectionChanged", "OnItemClick", "OnSelectedIndexChanged", "ViewBuilder", "KeySelector", "Items",
        "SelectionMode", "ItemCount", "SelectedIndex", "Header"
    ];

    private static readonly HashSet<string> ListMethods =
    [
        "ApplyControlSetters", "BuildItemView", "Deconstruct", "Equals", "GetHashCode", "GetHeader",
        "GetIsItemClickEnabled", "GetSelectedIndex", "GetSelectionMode", "InvokeItemClick", "InvokeSelectionChanged",
        "ToString"
    ];

    private static readonly HashSet<string> FlipProperties =
    ["OnSelectedIndexChanged", "ViewBuilder", "KeySelector", "Items", "SelectedIndex", "ItemCount"];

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

    private static string ObserveType(string typeName, string outputName, HashSet<string> properties)
    {
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Single(t => t.Name == typeName);
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var selectedMethods = typeName == "TemplatedFlipViewElement`1"
            ? ListMethods
            : ListMethods;
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && selectedMethods.Contains(m.Name))
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        var renderedProperties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(p => properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        return outputName + ":" + TypeName(type) + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", renderedProperties) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe() =>
    [
        ObserveType("TemplatedListViewElement`1", "templated-list-view", ListProperties),
        ObserveType("TemplatedGridViewElement`1", "templated-grid-view", ListProperties),
        ObserveType("TemplatedFlipViewElement`1", "templated-flip-view", FlipProperties)
    ];
}
