using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PortVerifier;

namespace Compatibility;

// This snapshot records CLR details that the short API index omits.
// It is evidence for review, and does not grant behavioral acceptance.
internal static class ReviewMetadata
{
    private sealed record Member(string Signature, string Detail);
    private sealed record TypeEntry(string Kind, string Name, string Namespace, string Detail, Member[] Members);
    private sealed record Global(string Section, string Signature, string Detail, string DeclaringType);
    private sealed record Snapshot(TypeEntry[] Types, Global[] Globals);
    private static readonly NullabilityInfoContext Nullability = new();

    private static string Normalize(string value) =>
        value.Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);

    private static string Name(Type? type)
    {
        if (type is null) return "-";
        if (type.IsByRef) return Name(type.GetElementType()) + "&";
        if (type.IsPointer) return Name(type.GetElementType()) + "*";
        if (type.IsArray) return Name(type.GetElementType()) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        if (type.IsGenericParameter)
            return (type.DeclaringMethod is null ? "!" : "!!") + type.GenericParameterPosition + ":" + type.Name;
        if (type.IsGenericType)
            return Normalize(type.GetGenericTypeDefinition().FullName ?? type.Name) + "<" +
                string.Join(",", type.GetGenericArguments().Select(Name)) + ">";
        return Normalize(type.FullName ?? type.Name);
    }

    private static string NullableShape(NullabilityInfo info) =>
        $"{info.ReadState}/{info.WriteState}" +
        (info.ElementType is { } element ? "[" + NullableShape(element) + "]" : "") +
        (info.GenericTypeArguments.Length > 0 ? "<" + string.Join(",", info.GenericTypeArguments.Select(NullableShape)) + ">" : "");

    private static string Generic(Type[] args) => string.Join(";", args.Select(t =>
        $"{Name(t)}:{t.GenericParameterAttributes}:" +
        string.Join(",", t.GetGenericParameterConstraints().Select(Name).Order(StringComparer.Ordinal))));

    private static string Value(object? value) => value switch
    {
        null => "null",
        DBNull => "dbnull",
        Missing => "missing",
        string s => "string:" + JsonSerializer.Serialize(s),
        char c => "char:" + ((int)c).ToString(CultureInfo.InvariantCulture),
        IFormattable f => value.GetType().FullName + ":" + f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.GetType().FullName + ":" + value
    };

    private static string Parameter(ParameterInfo p) =>
        $"{p.Name}:{Name(p.ParameterType)}:{p.Attributes}:{NullableShape(Nullability.Create(p))}:" +
        $"optional={p.IsOptional}:default={(p.HasDefaultValue ? Value(p.RawDefaultValue) : "-")}:" +
        $"params={p.IsDefined(typeof(ParamArrayAttribute), false)}:" +
        "required=" + string.Join(",", p.GetRequiredCustomModifiers().Select(Name));

    private static string Method(MethodInfo method) =>
        $"static={method.IsStatic}:abstract={method.IsAbstract}:virtual={method.IsVirtual}:final={method.IsFinal}:" +
        $"return={Name(method.ReturnType)}:{NullableShape(Nullability.Create(method.ReturnParameter))}:" +
        $"returnMods={string.Join(",", method.ReturnParameter.GetRequiredCustomModifiers().Select(Name))}:" +
        $"generic={Generic(method.GetGenericArguments().Where(t => t.IsGenericParameter).ToArray())}:" +
        string.Join(";", method.GetParameters().Select(Parameter));

    private static string Property(PropertyInfo property)
    {
        var getter = property.GetGetMethod();
        var setter = property.GetSetMethod();
        return $"{Name(property.PropertyType)}:{NullableShape(Nullability.Create(property))}:" +
            $"get={getter?.IsStatic.ToString() ?? "-"}:set={setter?.IsStatic.ToString() ?? "-"}:" +
            $"init={setter?.ReturnParameter.GetRequiredCustomModifiers().Any(t => t.FullName == "System.Runtime.CompilerServices.IsExternalInit") == true}";
    }

    private static string Safe(Func<string> read)
    {
        try { return read(); }
        catch (Exception ex) { return "unavailable:" + ex.GetType().Name; }
    }

    private static TypeEntry CaptureType(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var members = new List<Member>();
        foreach (var ctor in type.GetConstructors().Where(c => !Surface.ReviewObsolete(c)))
        {
            var signature = "new(" + string.Join(", ", ctor.GetParameters().Select(p =>
            {
                // Constructor spelling follows the same index formatting as methods.
                var method = typeof(ReviewMetadata).GetMethod(nameof(FormatConstructor), BindingFlags.NonPublic | BindingFlags.Static)!;
                return (string)method.Invoke(null, [p])!;
            })) + ")";
            members.Add(new(signature, Safe(() => "constructor:" + string.Join(";", ctor.GetParameters().Select(Parameter)))));
        }
        foreach (var property in type.GetProperties(flags).Where(p => p.GetIndexParameters().Length == 0 && !Surface.ReviewObsolete(p)))
            if (Surface.ReviewProperty(property) is { } signature)
                members.Add(new(signature, Safe(() => Property(property))));
        foreach (var method in type.GetMethods(flags).Where(m => !m.IsSpecialName && !Surface.ReviewObsolete(m) &&
                     !m.Name.Contains('<') && !m.Name.Contains('>')))
            members.Add(new(Surface.ReviewMethod(method), Safe(() => Method(method))));
        foreach (var evt in type.GetEvents(flags).Where(e => !Surface.ReviewObsolete(e)))
            members.Add(new($"event {Surface.ReviewName(evt.EventHandlerType!)} {evt.Name}",
                Safe(() => "event:" + Name(evt.EventHandlerType))));
        if (type.IsEnum)
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                members.Add(new(field.Name, "constant:" + Value(field.GetRawConstantValue())));
        string detail = Safe(() => $"base={Name(type.BaseType)}:abstract={type.IsAbstract}:sealed={type.IsSealed}:" +
            $"value={type.IsValueType}:readonly={type.IsDefined(typeof(IsReadOnlyAttribute), false)}:" +
            $"generic={Generic(type.GetGenericArguments().Where(t => t.IsGenericParameter).ToArray())}:" +
            $"interfaces={string.Join(",", type.GetInterfaces().Select(Name).Order(StringComparer.Ordinal))}:" +
            $"enum={Name(type.IsEnum ? Enum.GetUnderlyingType(type) : null)}");
        string name = type.IsNested ? Surface.ReviewName(type.DeclaringType!) + "." + Surface.ReviewName(type) : Surface.ReviewName(type);
        return new(type.IsEnum ? "enum" : Surface.ReviewKind(type), name, Normalize(type.Namespace ?? ""), detail,
            members.OrderBy(m => m.Signature, StringComparer.Ordinal).ThenBy(m => m.Detail, StringComparer.Ordinal).ToArray());
    }

    private static string FormatConstructor(ParameterInfo parameter) => Surface.ReviewParameter(parameter);

    private static bool ElementType(Type type) => typeof(Element).IsAssignableFrom(type) ||
        type.IsGenericParameter && type.GetGenericParameterConstraints().Any(ElementType);

    internal static void Write(string path)
    {
        var assemblies = new[] { typeof(Element).Assembly, typeof(LinearScale).Assembly }.Distinct();
        var types = assemblies.SelectMany(a => a.GetExportedTypes()).Where(t => !Surface.ReviewObsolete(t)).Distinct().ToArray();
        var globals = new List<Global>();
        void Add(string section, Type type, BindingFlags flags)
        {
            foreach (var method in type.GetMethods(flags | BindingFlags.DeclaredOnly))
            {
                if (method.IsSpecialName || Surface.ReviewObsolete(method) ||
                    !(method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly)) continue;
                if (section == "Hooks" && !method.Name.StartsWith("Use", StringComparison.Ordinal)) continue;
                var parameters = method.GetParameters();
                bool extension = method.IsDefined(typeof(ExtensionAttribute), false) && parameters.Length != 0;
                if (section == "Modifiers" && (!extension || !ElementType(parameters[0].ParameterType))) continue;
                if (section == "Hooks" && method.IsStatic &&
                    (!extension || parameters[0].ParameterType != typeof(RenderContext) && parameters[0].ParameterType != typeof(Component))) continue;
                var signature = Surface.ReviewMethod(method);
                if (section == "Hooks") signature = "RenderContext." + (extension ? signature[(signature.IndexOf('.') + 1)..] : signature);
                globals.Add(new(section, signature, Safe(() => Method(method)), Name(type)));
            }
        }
        Add("Factories", typeof(Factories), BindingFlags.Public | BindingFlags.Static);
        Add("Hooks", typeof(Component), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Add("Hooks", typeof(RenderContext), BindingFlags.Public | BindingFlags.Instance);
        foreach (var type in types.Where(t => t.IsAbstract && t.IsSealed))
        {
            Add("Modifiers", type, BindingFlags.Public | BindingFlags.Static);
            Add("Hooks", type, BindingFlags.Public | BindingFlags.Static);
        }
        var snapshot = new Snapshot(types.Select(CaptureType).OrderBy(t => t.Namespace, StringComparer.Ordinal)
            .ThenBy(t => t.Name, StringComparer.Ordinal).ToArray(), globals.OrderBy(g => g.Section, StringComparer.Ordinal)
            .ThenBy(g => g.Signature, StringComparer.Ordinal).ThenBy(g => g.DeclaringType, StringComparer.Ordinal).ToArray());
        File.WriteAllText(path, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
