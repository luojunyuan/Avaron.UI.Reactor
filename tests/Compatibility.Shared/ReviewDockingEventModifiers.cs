using System.Reflection;

namespace Compatibility;

// Docking event modifiers are compared as public extension method shapes.
// The probe does not attach or raise a docking event.
internal static class ReviewDockingEventModifiers
{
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

    internal static string[] Observe()
    {
        var methods = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Where(type => type.Name == "DockManagerEventExtensions")
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => method.GetParameters().FirstOrDefault()?.ParameterType.Name == "DockManager")
            .Select(method => method.Name + "(" + string.Join(",", method.GetParameters().Skip(1)
                .Select(parameter => TypeName(parameter.ParameterType))) + ")=" + TypeName(method.ReturnType))
            .Order(StringComparer.Ordinal);
        return ["docking-event-modifiers:" + string.Join(";", methods)];
    }
}
