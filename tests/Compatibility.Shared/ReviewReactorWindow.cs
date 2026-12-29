using System.Reflection;

namespace Compatibility;

internal static class ReviewReactorWindow
{
    private static readonly HashSet<string> Properties =
    [
        "AppWindow", "Host", "TaskbarItem", "Position", "NativeWindow", "Key",
        "PersistedScope", "Spec", "State", "IsActive", "IsVisible", "DipScale", "Id", "Dpi"
    ];

    private static readonly HashSet<string> Methods =
    [
        "Activate", "BeginDragMove", "CenterOnScreen", "Close", "Dispose", "Hide", "Mount",
        "SavePlacement", "SetAspectRatio", "SetIgnorePointerInput", "SetNoActivate", "SetOpacity",
        "SetPosition", "SetSize", "Show", "Update"
    ];

    private static readonly HashSet<string> Events =
    [
        "Activated", "Closed", "Deactivated", "Closing", "PositionChanged", "SizeChanged",
        "StateChanged", "ZOrderChanged", "DpiChanged"
    ];

    private static string TypeName(Type type)
    {
        if (type.IsByRef) return TypeName(type.GetElementType()!) + "&";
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
            .Single(t => t.Name == "ReactorWindow");
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => Properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && Methods.Contains(m.Name))
            .Select(m => m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        var events = type.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(e => Events.Contains(e.Name))
            .Select(e => e.Name + ":" + TypeName(e.EventHandlerType!))
            .Order(StringComparer.Ordinal);
        return ["reactor-window:" + type.Name + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) +
            "|events=" + string.Join(";", events) + "]"];
    }
}
