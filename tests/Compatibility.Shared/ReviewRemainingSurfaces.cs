using System.Reflection;

namespace Compatibility;

internal static class ReviewRemainingSurfaces
{
    private static readonly IReadOnlyDictionary<string, HashSet<string>> ExcludedProperties =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["AppBarToggleButtonData"] = ["IsEnabled"],
            ["FormFieldElement"] = ["Children"],
            ["ParallaxViewElement"] = ["Children"],
            ["ValidationVisualizerElement"] = ["Children"],
            ["CommandBarElement"] = ["Children"],
            ["CommandBarFlyoutElement"] = ["Children"],
            ["LocaleProviderElement"] = ["Children"],
            ["NavigationHostElement"] = ["Children"],
            ["NavigationViewElement"] = ["Children", "DisplayMode"],
            ["SwipeControlElement"] = ["Children"],
            ["DragTargetArgs"] = ["Target"],
        };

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

    internal static string[] Observe(string key, string typeName)
    {
        var candidates = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Where(t => t.Name == typeName)
            .ToArray();
        var preferred = candidates.Where(t => t.Assembly.GetName().Name is "Avaron.UI.Reactor" or "Microsoft.UI.Reactor").ToArray();
        if (preferred.Length == 1)
            candidates = preferred;
        if (candidates.Length != 1)
            throw new InvalidOperationException($"Expected one {typeName}, found {string.Join(",", candidates.Select(t => t.Assembly.GetName().Name + ":" + t.FullName))}");
        var type = candidates[0];
        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(c => typeName != "ReactorAppContext" &&
                !(typeName is "AnnounceHandle" or "ApplicationPersistedScope" && c.GetParameters().Length == 0))
            .Select(c => "new(" + string.Join(",", c.GetParameters().Select(p => TypeName(p.ParameterType))) + ")")
            .Order(StringComparer.Ordinal);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(p => !ExcludedProperties.TryGetValue(typeName, out var excluded) || !excluded.Contains(p.Name))
            .Select(p => p.Name + ":" + TypeName(p.PropertyType) + ":" +
                (p.GetMethod?.IsPublic == true ? "g" : "") + (p.SetMethod?.IsPublic == true ? "s" : ""))
            .Order(StringComparer.Ordinal);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName &&
                !(typeName == "SemanticPanelAutomationPeer" && m.Name == "GetPattern") &&
                !(typeName == "ResourceBuilder" && m.Name == "Set" &&
                    m.GetParameters().Length == 2 &&
                    m.GetParameters()[1].ParameterType.FullName is "System.Int32" or "System.Int64" or "System.Single" or "System.Object") &&
                !(m.Name == "Equals" && m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType.Name.StartsWith("Wpf", StringComparison.Ordinal)))
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);
        return [key + ":" + TypeName(type) + "[new=" + string.Join(";", constructors) +
            "|props=" + string.Join(";", properties) +
            "|methods=" + string.Join(";", methods) + "]"];
    }
}
