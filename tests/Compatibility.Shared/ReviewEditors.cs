using System.Reflection;

namespace Compatibility;

internal static class ReviewEditors
{
    private static readonly HashSet<string> Methods =
    [
        "CheckBox", "Color", "ColorCompact", "Combo", "Date", "DateOffset", "DateOnly", "Decimal", "Double",
        "EnumCombo", "Float", "Int", "Long", "Number", "Text", "TimeOfDay", "TimeOnlyEditor", "TimeSpanEditor",
        "Toggle", "Uri"
    ];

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

    internal static string[] Observe()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Single(t => t.Name == "Editors");
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => Methods.Contains(m.Name))
            .Select(m => "static " + m.Name + "<" + m.GetGenericArguments().Length + ">("
                + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")="
                + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return ["editors:Editors[methods=" + string.Join(";", methods) + "]"];
    }
}
