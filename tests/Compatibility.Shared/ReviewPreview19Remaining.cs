using System.Reflection;

namespace Compatibility;

internal static class ReviewPreview19Remaining
{
    private static string TypeName(Type type)
    {
        if (type.IsByRef) return TypeName(type.GetElementType()!) + "&";
        if (type.IsArray) return TypeName(type.GetElementType()!) + "[]";
        if (type.IsGenericParameter) return "!" + type.GenericParameterPosition;
        if (type.IsGenericType)
        {
            var name = type.Name[..type.Name.IndexOf('`')];
            return name + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">";
        }
        return type.Name;
    }

    private static string MethodShape(MethodInfo method, bool includeParameterNames = true)
    {
        var parameters = method.GetParameters().Select(parameter =>
            includeParameterNames
                ? $"{parameter.Name}:{TypeName(parameter.ParameterType)}"
                : TypeName(parameter.ParameterType));
        return $"{method.Name}({string.Join(",", parameters)})={TypeName(method.ReturnType)}";
    }

    private static Type ExportedType(string name) =>
        AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException error) { return error.Types.OfType<Type>(); }
            })
            .Single(type => type.Name == name);

    internal static string[] DescriptorNames()
    {
        var type = ExportedType("DescriptorHandler`2");
        var method = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Single(candidate => candidate.Name == "Update" && candidate.GetParameters().Length == 4);
        return [$"descriptor-update:{MethodShape(method)}"];
    }

    private static object CreateColor(Type colorType)
    {
        var factory = colorType.GetMethod(
            "FromArgb",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            [typeof(byte), typeof(byte), typeof(byte), typeof(byte)],
            modifiers: null) ?? throw new MissingMethodException(colorType.FullName, "FromArgb");
        return factory.Invoke(null, [(byte)255, (byte)32, (byte)64, (byte)128])!;
    }

    private static string ChartBackgroundShape(Type type)
    {
        var closed = type.MakeGenericType(typeof(int));
        var instance = Activator.CreateInstance(closed)!;
        var methods = closed.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.Name == "ChartBackground")
            .OrderBy(method => TypeName(method.GetParameters().Single().ParameterType), StringComparer.Ordinal)
            .ToArray();
        var invoked = new List<string>();
        foreach (var method in methods)
        {
            var parameter = method.GetParameters().Single().ParameterType;
            object value = parameter == typeof(string)
                ? "#204080"
                : parameter.Name == "D3Color"
                    ? D3Color.Parse("#204080")
                    : CreateColor(parameter);
            var result = method.Invoke(instance, [value]);
            invoked.Add($"{parameter.Name}:{ReferenceEquals(result, instance)}");
        }
        return $"{type.Name[..type.Name.IndexOf('`')]}:{string.Join(";", methods.Select(method => MethodShape(method)))}|invoked={string.Join(";", invoked)}";
    }

    internal static string[] ChartBackground()
    {
        var chart = ExportedType("ChartElement`1");
        var pie = ExportedType("PieChartElement`1");
        return [$"chart-background:{ChartBackgroundShape(chart)}|{ChartBackgroundShape(pie)}"];
    }

    internal static string[] FlyoutSet()
    {
        var type = ExportedType("ElementExtensions");
        var method = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Single(candidate => candidate.Name == "Set" && candidate.GetParameters().Length == 2 &&
                candidate.GetParameters()[0].ParameterType.Name == "FlyoutElement" &&
                candidate.GetParameters()[1].ParameterType.GenericTypeArguments.Single().Name == "Flyout");
        var element = Flyout(Button("anchor"), TextBlock("content"));
        var configured = element.Set(_ => { });
        var parameters = method.GetParameters();
        var shape = $"{method.Name}({TypeName(parameters[0].ParameterType)},configure:{TypeName(parameters[1].ParameterType)})={TypeName(method.ReturnType)}";
        return [$"flyout-set:{shape}|compiled={ReferenceEquals(element, configured)}"];
    }
}
