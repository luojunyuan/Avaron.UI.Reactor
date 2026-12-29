using System.Reflection;

namespace Compatibility;

// A few preview.19 enum names have a WPF compatibility duplicate or a mapped
// namespace. Resolve the intended public type explicitly before comparing CLR
// enum metadata and values.
internal static class ReviewSpecialEnums
{
    private static string Namespace(Type type) =>
        (type.Namespace ?? string.Empty).Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);

    private static Type? Find(string name, Func<Type, bool> namespacePredicate)
        => new[] { typeof(Element).Assembly, typeof(LinearScale).Assembly }
            .Concat(AppDomain.CurrentDomain.GetAssemblies())
            .Distinct()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Where(type => type.IsEnum && type.Name == name && namespacePredicate(type))
            .OrderBy(type => type.Assembly.FullName, StringComparer.Ordinal)
            .FirstOrDefault();

    private static string Describe(Type type)
    {
        var values = type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .Select(field => field.Name + "=" + Enum.Format(type, field.GetValue(null)!, "D"));
        return type.Name + "[underlying=" + Enum.GetUnderlyingType(type).Name
            + ";flags=" + type.IsDefined(typeof(FlagsAttribute), false)
            + ";values=" + string.Join(",", values) + "]";
    }

    internal static string[] Observe()
    {
        var height = Find("WindowTitleBarHeight", static type => Namespace(type) == "Avaron.UI.Reactor");
        var theme = Find("WindowTitleBarTheme", static type => Namespace(type) == "Avaron.UI.Reactor");
        var markdown = Find("MarkdownParserFlags", static type =>
            Namespace(type) is "Avaron.UI.Reactor.Advanced.Markdown" or "Avaron.UI.Reactor.Markdown");
        return
        [
            "enum-special:" + string.Join("|", new[] { height, theme, markdown }
                .Select(type => type is null ? "missing" : Describe(type)))
        ];
    }
}
