using System.Reflection;

namespace Compatibility;

internal static class ReviewCollectionBases
{
    private static readonly HashSet<string> TemplatedListProperties = ["ControlKind", "ItemCount"];
    private static readonly HashSet<string> TemplatedListMethods =
    [
        "ApplyControlSetters", "BuildItemView", "Equals", "GetHashCode", "GetHeader", "GetIsItemClickEnabled",
        "GetSelectedIndex", "GetSelectionMode", "InvokeItemClick", "InvokeSelectionChanged", "ToString"
    ];

    private static readonly HashSet<string> ItemsViewProperties = ["LayoutKind", "SelectionMode", "IsItemInvokedEnabled", "ItemCount"];
    private static readonly HashSet<string> ItemsViewMethods =
    [
        "CreateFactory", "Equals", "GetHashCode", "InvokeItemInvoked", "InvokeSelectionChanged",
        "RefreshRealizedItems", "ToString", "TryUpdateFactory"
    ];

    private static readonly HashSet<string> ItemsRepeaterProperties = ["Layout", "ItemCount"];
    private static readonly HashSet<string> ItemsRepeaterMethods =
    [
        "BuildItemView", "CreateFactory", "Equals", "GetHashCode", "RefreshRealizedItems", "ToString", "TryUpdateFactory"
    ];

    private static readonly HashSet<string> ItemsViewElementProperties =
    ["OnSelectionChanged", "OnItemInvoked", "ViewBuilder", "KeySelector", "Items", "ItemCount"];
    private static readonly HashSet<string> ItemsViewElementMethods =
    [
        "CreateFactory", "Deconstruct", "Equals", "GetHashCode", "InvokeItemInvoked", "InvokeSelectionChanged",
        "RefreshRealizedItems", "ToString", "TryUpdateFactory"
    ];

    private static readonly HashSet<string> ItemsRepeaterElementProperties = ["ViewBuilder", "KeySelector", "Items", "ItemCount"];
    private static readonly HashSet<string> ItemsRepeaterElementMethods =
    [
        "BuildItemView", "CreateFactory", "Deconstruct", "Equals", "GetHashCode", "RefreshRealizedItems",
        "ToString", "TryUpdateFactory"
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

    private static string ObserveType(string typeName, string outputName, HashSet<string> properties, HashSet<string> methods)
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
        var renderedProperties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(p => properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var renderedMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && methods.Contains(m.Name) &&
                !(m.Name == "Equals" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "WpfElement"))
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
        ObserveType("TemplatedListElementBase", "templated-list-base", TemplatedListProperties, TemplatedListMethods),
        ObserveType("ItemsViewElementBase", "items-view-base", ItemsViewProperties, ItemsViewMethods),
        ObserveType("ItemsRepeaterElementBase", "items-repeater-base", ItemsRepeaterProperties, ItemsRepeaterMethods),
        ObserveType("ItemsViewElement`1", "items-view", ItemsViewElementProperties, ItemsViewElementMethods),
        ObserveType("ItemsRepeaterElement`1", "items-repeater", ItemsRepeaterElementProperties, ItemsRepeaterElementMethods)
    ];
}
