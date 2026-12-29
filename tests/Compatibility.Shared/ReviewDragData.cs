using System.Reflection;

namespace Compatibility;

internal static class ReviewDragData
{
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

    private static string MethodName(MethodInfo method) =>
        (method.IsStatic ? "static " : "") + method.Name + "<" + method.GetGenericArguments().Length + ">("
        + string.Join(",", method.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
        + TypeName(method.ReturnType);

    private static bool IsUpstreamMethod(MethodInfo method)
    {
        if (method.Name is "Empty" or "GetFilePathsAsync" or "GetBitmapSourceAsync" or
            "GetTextAsync" or "TryGetHtml" or "TryGetTypedPayload")
            return false;

        var parameters = method.GetParameters().Select(p => TypeName(p.ParameterType)).ToArray();
        if (parameters.Any(type => type.Contains("BitmapSource", StringComparison.Ordinal)))
            return false;
        if (method.Name is "WithFiles" or "TryGetFiles" or "TryGetSafeLocalFiles" &&
            parameters.Any(type => type.Contains("String", StringComparison.Ordinal)))
            return false;
        return true;
    }

    internal static string[] Observe()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Single(t => t.Name == "DragData");
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => p.Name is "AvailableFormats" or "OriginProcessId")
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod is not null ? "g" : "") + (p.SetMethod is not null ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && IsUpstreamMethod(m))
            .Select(MethodName)
            .Order(StringComparer.Ordinal);
        return ["drag-data:" + type.Name + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]"];
    }
}
