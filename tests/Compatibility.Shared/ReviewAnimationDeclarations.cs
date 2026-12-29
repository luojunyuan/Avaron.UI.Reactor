using System.Reflection;

namespace Compatibility;

// Animation declarations are compared as public reflection shapes.
// No animation is started by this probe.
internal static class ReviewAnimationDeclarations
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
            .Select(m => (m.IsStatic ? "static " : "") + m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return type.Name + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]";
    }

    internal static string[] Observe()
    {
        var types = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Where(type => type.Name is "AnimationConfig" or "AnimationScope" or "Animations")
            .ToDictionary(type => type.Name, StringComparer.Ordinal);
        return ["animation-declarations:" + string.Join("/", new[]
            { "AnimationConfig", "AnimationScope", "Animations" }.Select(name => Describe(types[name])))];
    }
}
