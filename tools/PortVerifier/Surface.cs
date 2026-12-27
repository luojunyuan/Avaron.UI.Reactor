using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avaron.UI.Reactor;

namespace PortVerifier;

// Signature matches do not certify overload resolution, generic constraints,
// nullability or behavior. Only the acceptance runner can supply behavioral evidence.
internal sealed partial class Surface
{
    private readonly Dictionary<(string Section, string Name), List<string>> candidates = [];
    private readonly HashSet<string> native = [];
    private readonly Dictionary<string, List<string>> enums = [];
    private readonly Dictionary<string, List<Type>> publicTypes = [];
    private readonly Dictionary<Type, string[]> members = [];

    internal Surface()
    {
        foreach (var method in typeof(GeneratedWpfFactories).GetMethods(BindingFlags.Public | BindingFlags.Static))
            native.Add(method.Name);
        Add("Factories", typeof(Factories), BindingFlags.Public | BindingFlags.Static);
        Add("Hooks", typeof(Component), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Add("Hooks", typeof(RenderContext), BindingFlags.Instance | BindingFlags.Public);
        var exported = typeof(Element).Assembly.GetExportedTypes().Where(t => !IsObsolete(t)).ToArray();
        foreach (var type in exported.Where(t => t.IsAbstract && t.IsSealed))
        {
            Add("Modifiers", type, BindingFlags.Public | BindingFlags.Static);
            Add("Hooks", type, BindingFlags.Public | BindingFlags.Static);
        }
        foreach (var type in exported.Where(t => t.IsEnum))
        {
            if (!enums.TryGetValue(type.Name, out var named)) enums.Add(type.Name, named = []);
            var names = type.GetFields(BindingFlags.Static | BindingFlags.Public).Select(f => f.Name);
            named.Add($"{type.Name} {{ {string.Join(", ", names)} }}");
        }
        foreach (var type in exported.Where(t => !t.IsEnum))
        {
            var key = type.IsNested ? $"{Short(type.DeclaringType!)}.{Short(type)}" : Short(type);
            if (!publicTypes.TryGetValue(key, out var group)) publicTypes.Add(key, group = []);
            group.Add(type);
        }
    }

    private static string[] PublicMembers(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static;
        var constructors = type.GetConstructors().Where(c => !IsObsolete(c))
            .Select(c => $"new({string.Join(", ", c.GetParameters().Select(FormatParam))})");
        var properties = type.GetProperties(flags).Where(p => p.GetIndexParameters().Length == 0 && !IsObsolete(p))
            .Select(FormatProperty).OfType<string>();
        var methods = type.GetMethods(flags).Where(m => !m.IsSpecialName && !IsObsolete(m) &&
            !m.Name.Contains('<') && !m.Name.Contains('>')).Select(FormatMethod);
        var events = type.GetEvents(flags).Where(e => !IsObsolete(e))
            .Select(e => $"event {Short(e.EventHandlerType!)} {e.Name}");
        return constructors.Concat(properties).Concat(methods).Concat(events).Order(StringComparer.Ordinal).ToArray();
    }

    private static string MemberName(string signature)
    {
        int paren = signature.IndexOf('(');
        if (paren >= 0) return signature[..paren].Split('.').Last().Split('<')[0];
        return signature.Split(" {")[0].Split(' ').Last();
    }

    private (string, string[], string?) MatchType(Entry row)
    {
        bool header = row.Owner.Length == 0;
        var owner = header ? row.Signature : row.Owner;
        const string suffix = " (in ";
        var parts = owner.Split(suffix, 2, StringSplitOptions.None);
        var label = parts[0];
        var name = label.StartsWith("static class ") ? label[13..] : label[(label.IndexOf(' ') + 1)..];
        if (!publicTypes.TryGetValue(name, out var types)) return ("missing", [], null);
        var ns = parts.Length == 2 ? parts[1].TrimEnd(')').Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor") : null;
        var exact = types.Where(t => (ns == null || t.Namespace == ns) && $"{KindOf(t)} {name}" == label).ToList();
        if (exact.Count != 1)
            return ("different", types.Select(t => $"{KindOf(t)} {name} (in {t.Namespace})").ToArray(), null);
        if (header) return ("match", [owner], null);
        var ownerType = exact.Single();
        if (!members.TryGetValue(ownerType, out var signatures))
            members.Add(ownerType, signatures = PublicMembers(ownerType));
        var key = MemberName(row.Signature);
        var found = signatures.Where(s => MemberName(s) == key).ToArray();
        return (found.Length == 0 ? "missing" : found.Contains(row.Signature) ? "match" : "different", found, null);
    }

    private static bool IsElement(Type type) =>
        typeof(Element).IsAssignableFrom(type)
        || type.IsGenericParameter && type.GetGenericParameterConstraints().Any(IsElement);

    private void Add(string section, Type type, BindingFlags flags)
    {
        foreach (var method in type.GetMethods(flags | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName || IsObsolete(method) || !(method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly))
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
            var signature = FormatMethod(method);
            if (section == "Hooks")
                signature = "RenderContext." + (extension ? signature[(signature.IndexOf('.') + 1)..] : signature);
            var key = (section, method.Name);
            if (!candidates.TryGetValue(key, out var methods))
                candidates.Add(key, methods = []);
            if (!methods.Contains(signature)) methods.Add(signature);
        }
    }

    internal (string Shape, string[] Candidates, string? Native) Match(Entry row)
    {
        if (row.Section is "Public types" or "Advanced public types") return MatchType(row);
        if (row.Section == "Reference builders")
        {
            var separator = row.Signature.IndexOf('.');
            if (separator < 0) throw new InvalidDataException($"Invalid reference builder: {row.Signature}");
            var receiver = row.Signature[..separator];
            if (!publicTypes.TryGetValue(receiver, out var types)) return ("missing", [], null);
            var signatures = types.SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Where(m => !IsObsolete(m) && m.Name == MemberName(row.Signature))
                .Select(m => $"{receiver}.{FormatMethod(m)}").ToArray();
            return (signatures.Length == 0 ? "missing" : signatures.Contains(row.Signature) ? "match" : "different", signatures, null);
        }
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
}
