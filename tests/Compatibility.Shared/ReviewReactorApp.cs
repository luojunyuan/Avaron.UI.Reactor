using System.Reflection;

namespace Compatibility;

internal static class ReviewReactorApp
{
    private static readonly HashSet<string> Properties =
    [
        "UIDispatcher", "AppLogger", "TrayIcons", "Windows", "WindowPersistenceStore", "PrimaryWindow",
        "DefaultRenderErrorHandler", "ShutdownPolicy", "DevtoolsEnabled"
    ];

    private static readonly HashSet<string> Methods =
    [
        "Exit", "FindTrayIcon", "FindWindow", "OpenTrayIcon", "OpenWindow", "RegisterAllBuiltIns",
        "RegisterControlAssembly", "Run", "TryRegisterControlAssembly"
    ];

    private static readonly HashSet<string> Events =
    [
        "TrayIconClosed", "TrayIconOpened", "WindowClosed", "WindowOpened"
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
            .Single(t => t.Name == "ReactorApp" && t.IsAbstract && t.IsSealed);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(p => Properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && Methods.Contains(m.Name))
            .Select(m => m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        var events = type.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(e => Events.Contains(e.Name))
            .Select(e => e.Name + ":" + TypeName(e.EventHandlerType!))
            .Order(StringComparer.Ordinal);
        return ["reactor-app:" + type.Name + "[props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) +
            "|events=" + string.Join(";", events) + "]"];
    }
}
