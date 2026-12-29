using System.Reflection;

namespace Compatibility;

// Docking declarations are compared as public reflection shapes. The probe
// does not open a floating window or claim that layout operations behave alike.
internal static class ReviewDockingDeclarations
{
    private static readonly string[] TargetNames =
    [
        "DockDisplay",
        "DockFloatingBounds",
        "DockHostModel",
        "DockLayoutLoadResult",
        "DockLayoutSnapshot",
        "DockManager",
        "DockOperation",
        "DockOperationLog",
        "DockSnapshot",
        "DockSnapshotPane",
        "DockSnapshotSplit",
        "DockSnapshotTabGroup",
        "DockSplit",
        "DockTabGroup",
        "DockableContent",
        "FloatingDockWindow",
        "ToolWindow",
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
            // WPF records derived from WpfElement receive an adapter-specific
            // equality overload. It is not part of the upstream Element API.
            .Where(m => !m.GetParameters().Any(p => p.ParameterType.Name == "WpfElement"))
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
        return ["docking:" + string.Join("/", TargetNames.Select(name =>
            Describe(exported.Single(t => t.Name == name))))];
    }
}
