using System.Reflection;

namespace Compatibility;

// Docking event argument declarations are compared as public reflection shapes.
// The probe does not raise or handle a docking event.
internal static class ReviewDockingEventDeclarations
{
    private static readonly string[] TargetNames =
    [
        "DockActiveContentChangedEventArgs",
        "DockCancelEventArgs",
        "DockContentDockedEventArgs",
        "DockContentDockingEventArgs",
        "DockContentFloatedEventArgs",
        "DockContentFloatingEventArgs",
        "DockDocumentClosedEventArgs",
        "DockDocumentClosingEventArgs",
        "DockFloatingWindowClosedEventArgs",
        "DockFloatingWindowCreatedEventArgs",
        "DockLayoutChangedEventArgs",
        "DockLayoutChangingEventArgs",
        "DockToolWindowClosedEventArgs",
        "DockToolWindowClosingEventArgs",
        "DockToolWindowHiddenEventArgs",
        "DockToolWindowHidingEventArgs",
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

    private static string Describe(Type type)
    {
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod is not null ? "g" : "") + (p.SetMethod is not null ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return TypeName(type) + "[new=" + string.Join(";", constructors)
            + "|props=" + string.Join(";", properties)
            + "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe()
    {
        Assembly assembly = typeof(ArcGenerator).Assembly;
        var exported = assembly.GetExportedTypes();
        return ["docking-events:" + string.Join("/", TargetNames.Select(name =>
            Describe(exported.Single(t => t.Name == name))))];
    }
}
