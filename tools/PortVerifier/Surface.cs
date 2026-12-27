using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Avaron.UI.Reactor;

namespace PortVerifier;

// Format the three DSL sections like Microsoft's generated text index. Shape matches
// do not certify overload resolution, generic constraints, nullability or behavior.
internal sealed class Surface
{
    private readonly Dictionary<(string Section, string Name), List<string>> candidates = [];
    private readonly HashSet<string> native = [];
    private readonly Dictionary<string, List<string>> enums = [];

    internal Surface()
    {
        foreach (var method in typeof(GeneratedWpfFactories).GetMethods(BindingFlags.Public | BindingFlags.Static))
            native.Add(method.Name);
        Add("Factories", typeof(Factories), BindingFlags.Public | BindingFlags.Static);
        Add("Hooks", typeof(Component), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Add("Hooks", typeof(RenderContext), BindingFlags.Instance | BindingFlags.Public);
        foreach (var type in typeof(Element).Assembly.GetExportedTypes().Where(t => t.IsAbstract && t.IsSealed))
        {
            Add("Modifiers", type, BindingFlags.Public | BindingFlags.Static);
            Add("Hooks", type, BindingFlags.Public | BindingFlags.Static);
        }
        foreach (var type in typeof(Element).Assembly.GetExportedTypes().Where(t => t.IsEnum))
        {
            if (!enums.TryGetValue(type.Name, out var named)) enums.Add(type.Name, named = []);
            var names = type.GetFields(BindingFlags.Static | BindingFlags.Public).Select(f => f.Name);
            named.Add($"{type.Name} {{ {string.Join(", ", names)} }}");
        }
    }

    private static bool IsElement(Type type) =>
        typeof(Element).IsAssignableFrom(type)
        || type.IsGenericParameter && type.GetGenericParameterConstraints().Any(IsElement);

    private void Add(string section, Type type, BindingFlags flags)
    {
        foreach (var method in type.GetMethods(flags | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName || !(method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly))
                continue;
            if (section == "Hooks" && !method.Name.StartsWith("Use"))
                continue;
            var parameters = method.GetParameters();
            bool extension = method.IsDefined(typeof(ExtensionAttribute), false) && parameters.Length != 0;
            if (section == "Modifiers" && (!extension || !IsElement(parameters[0].ParameterType)))
                continue;
            if (section == "Hooks" && method.IsStatic &&
                (!extension || parameters[0].ParameterType != typeof(RenderContext) && parameters[0].ParameterType != typeof(Component)))
                continue;
            string prefix = section switch
            {
                "Hooks" => "RenderContext.",
                "Modifiers" => TypeName(parameters[0].ParameterType) + ".",
                _ => ""
            };
            var args = parameters.Skip(extension ? 1 : 0)
                .Select(p => $"{TypeName(p.ParameterType)} {p.Name}{DefaultValue(p)}");
            var signature = $"{prefix}{method.Name}{TypeArgs(method.GetGenericArguments())}({string.Join(", ", args)}) → {TypeName(method.ReturnType)}";
            var key = (section, method.Name);
            if (!candidates.TryGetValue(key, out var methods))
                candidates.Add(key, methods = []);
            if (!methods.Contains(signature)) methods.Add(signature);
        }
    }

    internal (string Shape, string[] Candidates, string? Native) Match(Entry row)
    {
        if (row.Section is "Enums" or "Advanced enums")
        {
            if (!enums.TryGetValue(row.Signature.Split(' ')[0], out var definitions)) return ("missing", [], null);
            return (definitions.Contains(row.Signature) ? "match" : "different", definitions.ToArray(), null);
        }
        if (row.Section == "Theme tokens")
        {
            var parts = row.Signature.Split('→', 2, StringSplitOptions.TrimEntries);
            if (parts is not [var token, var key] || !token.StartsWith("Theme.", StringComparison.Ordinal))
                throw new InvalidDataException($"Malformed theme token: {row.Signature}");
            if (typeof(Theme).GetProperty(token[6..])?.GetValue(null) is not ThemeRef value)
                return ("missing", [], null);
            return (key == value.ResourceKey ? "match" : "different", [$"{token} → {value.ResourceKey}"], null);
        }
        var section = row.Section switch
        {
            "Advanced factories" => "Factories",
            "Advanced modifiers" => "Modifiers",
            "Advanced hooks" => "Hooks",
            _ => row.Section
        };
        if (section is not ("Factories" or "Modifiers" or "Hooks"))
            return ("unassessed", [], null);

        var name = row.Signature.Split('(')[0].Split('.').Last().Split('<')[0];
        var hint = row.Section == "Factories" && native.Contains("Wpf" + name) ? "Wpf" + name : null;
        if (!candidates.TryGetValue((section, name), out var methods))
            return ("missing", [], hint);
        return (methods.Contains(row.Signature) ? "match" : "different", methods.ToArray(), hint);
    }

    private static string TypeArgs(Type[] args) => args.Length == 0 ? "" : $"<{string.Join(", ", args.Select(TypeName))}>";

    private static string TypeName(Type t)
    {
        if (t.IsArray) return TypeName(t.GetElementType()!) + "[]";
        if (Nullable.GetUnderlyingType(t) is { } argument) return TypeName(argument) + "?";
        if (t.IsGenericType) return t.Name.Split((char)96)[0] + TypeArgs(t.GetGenericArguments());
        return t.FullName switch
        {
            "System.Object" => "object", "System.String" => "string", "System.Boolean" => "bool",
            "System.Int32" => "int", "System.Single" => "float", "System.Double" => "double",
            "System.UInt32" => "uint", "System.Byte" => "byte", "System.UInt64" => "ulong",
            "System.Decimal" => "decimal", "System.Char" => "char", "System.Int16" => "short",
            "System.Void" => "void", "System.Int64" => "long", _ => t.Name
        };
    }

    private static string DefaultValue(ParameterInfo p)
    {
        if (!p.HasDefaultValue) return "";
        return " = " + (p.DefaultValue switch
        {
            null when p.ParameterType.IsGenericParameter ||
                p.ParameterType.IsValueType && Nullable.GetUnderlyingType(p.ParameterType) is null => "default",
            null => "null",
            bool b => b ? "true" : "false",
            string s => JsonSerializer.Serialize(s),
            Enum e => $"{e.GetType().Name}.{e}",
            var other => Convert.ToString(other, CultureInfo.InvariantCulture)
        });
    }
}
