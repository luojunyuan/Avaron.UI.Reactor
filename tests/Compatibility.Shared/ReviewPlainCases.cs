using System.Reflection;

namespace Compatibility;

internal static class ReviewPlainCases
{
    private static Type Find(string name) => new[] { typeof(Element).Assembly, typeof(LinearScale).Assembly }
        .Distinct().SelectMany(a => a.GetExportedTypes()).Single(t => t.Name == name);

    private static object New(string name) => Activator.CreateInstance(Find(name))!;
    private static void Set(object target, string name, object? value) =>
        target.GetType().GetProperty(name)!.SetValue(target, value);
    private static object? Get(object target, string name) =>
        target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
    private static string Attempt(Action action)
    {
        try { action(); return "ok"; }
        catch (Exception ex) { return ReviewElementModifiers.Error(ex); }
    }

    internal static string[] Groups()
    {
        var results = new List<string>();
        foreach (var (type, firstName, firstValue, secondName, secondValue) in new (string, string, object, string, object)[]
        {
            ("LayoutModifiers", "Width", 2.25d, "Height", 7.5d),
            ("VisualModifiers", "Opacity", 0.25d, "Rotation", 7.5f),
            ("AccessibilityModifiers", "HelpText", "left", "Level", 7),
            ("ElementModifiers", "Width", 2.25d, "Opacity", 0.25d)
        })
        {
            var left = New(type);
            var right = New(type);
            Set(left, firstName, firstValue);
            Set(right, secondName, secondValue);
            var merged = Call(left, "Merge", right)!;
            var overwrite = New(type);
            object changed = firstValue is double ? 8.75d : firstValue is string ? "changed" : firstValue;
            Set(overwrite, firstName, changed);
            var overwritten = Call(merged, "Merge", overwrite)!;
            string Read(object x, string p) => ReviewElementModifiers.Format(Get(x, p));
            results.Add(type + ":left=" + Read(left, firstName) + "/" + Read(left, secondName) +
                ";right=" + Read(right, firstName) + "/" + Read(right, secondName) +
                ";merged=" + Read(merged, firstName) + "/" + Read(merged, secondName) +
                ";overwrite=" + Read(overwritten, firstName) + "/" + Read(overwritten, secondName) +
                ";original=" + Read(left, firstName) + "/" + Read(right, secondName) +
                ";null=" + Attempt(() => Call(left, "Merge", (object?)null)));
        }
        return results.ToArray();
    }

    internal static string[] WindowValidation()
    {
        var results = new List<string>();
        void Check(string label, Action<object> configure)
        {
            var spec = New("WindowSpec");
            configure(spec);
            results.Add(label + ":" + Attempt(() => Call(spec, "Validate")));
        }
        Check("default", _ => { });
        Check("negative-width", s => Set(s, "Width", -1d));
        Check("nan-height", s => Set(s, "Height", double.NaN));
        Check("opacity", s => Set(s, "Opacity", 2d));
        Check("click-through", s => Set(s, "IgnorePointerInput", true));
        Check("persist-without-id", s => Set(s, "PersistPlacement", true));
        Check("size-limits", s => { Set(s, "MinWidth", 4d); Set(s, "MaxWidth", 2d); });
        Check("manual-without-position", s =>
        {
            var p = s.GetType().GetProperty("StartPosition")!;
            Set(s, "StartPosition", Enum.Parse(p.PropertyType, "Manual"));
        });
        Check("aspect-with-no-resize", s =>
        {
            var p = s.GetType().GetProperty("ResizeMode")!;
            Set(s, "AspectRatio", 1d);
            Set(s, "ResizeMode", Enum.Parse(p.PropertyType, "NoResize"));
        });
        var original = New("WindowSpec");
        bool before = (bool)Get(original, "ShowInTaskbarExplicit")!;
        Set(original, "ShowInTaskbar", false);
        results.Add("taskbar-explicit:" + before + "/" + Get(original, "ShowInTaskbarExplicit") + "/" + Get(original, "ShowInTaskbar"));
        var method = original.GetType().GetMethod("WithPersistence")!;
        var fallback = Enum.Parse(method.GetParameters()[1].ParameterType, "Default");
        var persisted = Call(original, "WithPersistence", "stable-id", fallback)!;
        results.Add("persistence:" + Get(persisted, "PersistPlacement") + "/" + Get(persisted, "PersistenceId") +
            "/" + Get(persisted, "PersistenceFallback") + ";original=" + Get(original, "PersistPlacement"));
        results.Add("empty-id:" + Attempt(() => Call(original, "WithPersistence", "", fallback)));
        results.Add("null-id:" + Attempt(() => Call(original, "WithPersistence", null, fallback)));
        return results.ToArray();
    }
}
