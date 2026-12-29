using System.Reflection;

namespace PortVerifier;

// Share index spelling only. The review captures CLR metadata independently.
internal sealed partial class Surface
{
    internal static string ReviewKind(Type type) => KindOf(type);
    internal static string ReviewName(Type type) => Short(type);
    internal static string ReviewMethod(MethodInfo method) => FormatMethod(method);
    internal static string ReviewParameter(ParameterInfo parameter) => FormatParam(parameter);
    internal static string? ReviewProperty(PropertyInfo property) => FormatProperty(property);
    internal static bool ReviewObsolete(MemberInfo member) => IsObsolete(member);
}
