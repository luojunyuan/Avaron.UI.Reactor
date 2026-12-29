using System.Reflection;
using System.IO;
using System.Text.Json.Nodes;

namespace Compatibility;

// The scanner entry points are compared by reflection and ExportJson is
// exercised with an empty diagnostic list. Scan remains a separate behavior
// contract because the element type is mapped between hosts.
internal static class ReviewAccessibilityScanner
{
    private static string TypeName(Type type)
    {
        if (type.IsGenericType)
        {
            string name = type.Name[..type.Name.IndexOf('`')];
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
            .Single(t => t.Name == "AccessibilityScanner");
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name is "ExportJson" or "Scan")
            .Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType)))
                + ")=" + TypeName(m.ReturnType))
            .Order(StringComparer.Ordinal);

        var diagnostic = type.Assembly.GetExportedTypes().Single(t => t.Name == "A11yDiagnostic");
        var list = Activator.CreateInstance(typeof(List<>).MakeGenericType(diagnostic))!;
        string path = Path.Combine(Path.GetTempPath(), "avaron-review-export-" + Guid.NewGuid().ToString("N") + ".json");
        string export;
        try
        {
            type.GetMethod("ExportJson", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, [list, path]);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            export = "count=" + json["diagnosticCount"] +
                ";bySeverity=" + json["bySeverity"] +
                ";byCheck=" + json["byCheck"] +
                ";diagnostics=" + json["diagnostics"];
        }
        finally
        {
            File.Delete(path);
        }

        return ["scanner:" + string.Join(";", methods), "export:" + export];
    }
}
