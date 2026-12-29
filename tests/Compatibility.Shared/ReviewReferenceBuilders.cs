using System.Reflection;

namespace Compatibility;

// Reference builder declarations are compared as public reflection shapes.
// The probe does not create or apply an element reference.
internal static class ReviewReferenceBuilders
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

    private static string Describe(MethodInfo method)
        => method.DeclaringType!.Name + "." + method.Name + "<" + method.GetGenericArguments().Length + ">("
            + string.Join(",", method.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
            + TypeName(method.ReturnType);

    internal static string[] Observe()
    {
        var methods = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.Name is "Reference" or "ReferenceList")
            .Where(m => m.DeclaringType!.Name.StartsWith("ControlDescriptor", StringComparison.Ordinal) ||
                m.DeclaringType.Name.StartsWith("ReactorBinding", StringComparison.Ordinal))
            .Select(Describe)
            .Order(StringComparer.Ordinal);
        return ["references:" + string.Join(";", methods)];
    }
}
