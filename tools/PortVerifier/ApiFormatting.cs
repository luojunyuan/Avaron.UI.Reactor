// Formatting adapted from tools/Reactor.ApiIndex/ApiIndexGenerator.cs in
// Microsoft.UI.Reactor v0.1.0-preview.19 (MIT, see THIRD-PARTY-NOTICES.md).
using System.Globalization;
using System.Reflection;

namespace PortVerifier;

internal sealed partial class Surface
{
    static string KindOf(Type t)
    {
        if (t.IsInterface) return "interface";
        // Records (class) synthesize a `<Clone>$` method.
        if (t.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) is not null)
            return "record";
        if (t.IsValueType) return "struct";
        if (t.IsClass && t.IsAbstract && t.IsSealed) return "static class";
        return "class";
    }

    static string? FormatProperty(PropertyInfo p)
    {
        var getter = p.GetGetMethod();
        var setter = p.GetSetMethod();
        var hasGet = getter is not null;
        var hasSet = setter is not null;
        if (!hasGet && !hasSet) return null;

        var isInit = false;
        if (setter is not null)
        {
            isInit = setter.ReturnParameter
                .GetRequiredCustomModifiers()
                .Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit");
        }

        var accessors = hasSet ? (isInit ? "get; init;" : "get; set;") : "get;";
        return $"{Short(p.PropertyType)} {p.Name} {{ {accessors} }}";
    }

    // -----------------------------------------------------------------------
    //  Obsolete filtering — keep deprecated surface out of the index so AI agents
    //  don't paste from it. Mirrors what `using` would surface to a real consumer.
    //  [EditorBrowsable(Never)] members are left out for the same reason: they are
    //  infrastructure (e.g. hooks only generated code calls) that IntelliSense hides.
    // -----------------------------------------------------------------------

    static bool IsObsolete(MemberInfo m) =>
        m.IsDefined(typeof(ObsoleteAttribute), inherit: false)
        || m.GetCustomAttribute<global::System.ComponentModel.EditorBrowsableAttribute>(inherit: false)?.State
            == global::System.ComponentModel.EditorBrowsableState.Never;

    static string FormatMethod(MethodInfo m)
    {
        var generics = m.IsGenericMethodDefinition
            ? "<" + string.Join(", ", m.GetGenericArguments().Select(g => g.Name)) + ">"
            : "";

        var isExt = m.IsDefined(typeof(global::System.Runtime.CompilerServices.ExtensionAttribute), false);
        var ps = m.GetParameters();
        var paramList = string.Join(", ", ps.Skip(isExt ? 1 : 0).Select(FormatParam));

        var receiver = isExt && ps.Length > 0 ? Short(ps[0].ParameterType) + "." : "";
        return $"{receiver}{m.Name}{generics}({paramList}) → {Short(m.ReturnType)}";
    }

    static string FormatParam(ParameterInfo p)
    {
        var s = $"{Short(p.ParameterType)} {p.Name}";
        if (p.HasDefaultValue) s += " = " + FormatDefault(p.DefaultValue, p.ParameterType);
        if (p.IsOptional && !p.HasDefaultValue) s += " = ?";
        return s;
    }

    static string FormatDefault(object? v, Type t)
    {
        // Reflection reports `= default` on a non-nullable value type or a generic
        // parameter as a *null* constant. Emitting `null` there is not merely imprecise,
        // it does not compile — `CancellationToken ct = null` is a type error.
        if (v is null)
        {
            return t.IsGenericParameter || (t.IsValueType && Nullable.GetUnderlyingType(t) is null)
                ? "default"
                : "null";
        }

        if (v is bool b) return b ? "true" : "false";
        if (v is string s) return "\"" + string.Concat(s.Select(c => c switch
        {
            '"' => "\\\"",
            '\'' => "'",
            _ => EscapeChar(c),
        })) + "\"";
        // A char default has to carry its quotes and escapes, or the signature is not
        // pasteable C# (`placeholder = _` instead of `placeholder = '_'`).
        if (v is char c) return "'" + EscapeChar(c) + "'";
        if (t.IsEnum) return t.Name + "." + v;
        return FormatNumeric(v);
    }

    // Numeric literals must be culture-invariant and carry the suffix their type needs.
    // Without the invariant culture a comma-decimal machine regenerates `0.6` as `0,6`,
    // which silently corrupts a file that is committed twice and byte-compared by CI;
    // without the suffix `float x = 0.6` is not valid C#.
    static string FormatNumeric(object v) => v switch
    {
        float f => f.ToString("R", CultureInfo.InvariantCulture) + "f",
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
        uint u => u.ToString(CultureInfo.InvariantCulture) + "u",
        long l => l.ToString(CultureInfo.InvariantCulture) + "L",
        ulong ul => ul.ToString(CultureInfo.InvariantCulture) + "UL",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "?",
    };

    static string EscapeChar(char c) => c switch
    {
        '\'' => "\\'",
        '\\' => "\\\\",
        '\0' => "\\0",
        '\a' => "\\a",
        '\b' => "\\b",
        '\f' => "\\f",
        '\n' => "\\n",
        '\r' => "\\r",
        '\t' => "\\t",
        '\v' => "\\v",
        // Anything else non-printable (control chars, lone surrogates) has no literal
        // spelling, so escape it numerically rather than emitting a raw byte.
        _ when char.IsControl(c) || char.IsSurrogate(c) => "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture),
        _ => c.ToString(),
    };

    // Compact type display: drop System.* / WinUI namespaces, keep generics.
    static string Short(Type t)
    {
        if (t.IsByRef) return "ref " + Short(t.GetElementType()!);
        if (t.IsArray) return Short(t.GetElementType()!) + "[]";

        if (t.IsGenericType)
        {
            var def = t.GetGenericTypeDefinition();
            var name = def.Name;
            var tick = name.IndexOf('`');
            if (tick >= 0) name = name[..tick];
            var args = string.Join(", ", t.GetGenericArguments().Select(Short));
            // Nullable<T> → T?
            if (def == typeof(Nullable<>)) return Short(t.GetGenericArguments()[0]) + "?";
            return name + "<" + args + ">";
        }

        return t.Name switch
        {
            "Void" => "void",
            "Boolean" => "bool",
            "String" => "string",
            "Char" => "char",
            "Byte" => "byte",
            "SByte" => "sbyte",
            "Int16" => "short",
            "UInt16" => "ushort",
            "Int32" => "int",
            "UInt32" => "uint",
            "Int64" => "long",
            "UInt64" => "ulong",
            "Double" => "double",
            "Single" => "float",
            "Decimal" => "decimal",
            "Object" => "object",
            _ => t.Name,
        };
    }
}
