using System.Reflection;

namespace Compatibility;

internal static class ReviewReactorBinding
{
    private static readonly HashSet<string> BindingMethods =
    [
        "OnCustomEvent", "OnDoubleTapped", "OnGotFocus", "OnHolding", "OnKeyDown", "OnKeyUp", "OnLostFocus",
        "OnPointerCaptureLost", "OnPointerEntered", "OnPointerExited", "OnPointerMoved", "OnPointerPressed",
        "OnPointerReleased", "OnPointerWheelChanged", "OnRightTapped", "OnTapped", "Reference", "ReferenceList",
        "WriteSuppressed"
    ];

    private static readonly HashSet<string> StateMethods = ["ShouldSuppressEcho", "WriteSuppressed"];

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

    private static string ObserveType(Type type, string outputName, HashSet<string> properties, HashSet<string> methods)
    {
        var renderedProperties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(p => properties.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var renderedMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && methods.Contains(m.Name))
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return outputName + ":" + TypeName(type) + "[props=" + string.Join(";", renderedProperties) +
            "|methods=" + string.Join(";", renderedMethods) + "]";
    }

    internal static string[] Observe() =>
    [
        ObserveType(Find("ReactorBinding`1"), "reactor-binding", ["Control"], BindingMethods),
        ObserveType(Find("ReactorBinding"), "reactor-binding-state", [], StateMethods)
    ];
}
