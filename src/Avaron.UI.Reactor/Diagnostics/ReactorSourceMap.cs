using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using Avaron.UI.Reactor.Core.Diagnostics;

namespace Avaron.UI.Reactor.Diagnostics;

public static class ReactorSourceMap
{
    private sealed record MountSite(SourceLocation Location, MountSite? Parent);
    private static readonly AsyncLocal<MountSite?> CurrentMount = new();
    private static readonly ConditionalWeakTable<Assembly, ReactorStaticInfoBuilder> StaticInfo = new();
    internal static SourceLocation? MountLocation => CurrentMount.Value?.Location;

    public static bool Enabled { get; set; }

    public static object? EnterRootMountSite(string filePath, int lineNumber, int columnNumber)
    {
        if (!Enabled) return null;
        return CurrentMount.Value = new(new(filePath, lineNumber, columnNumber), CurrentMount.Value);
    }

    public static void ExitRootMountSite(object? token)
    {
        if (token is MountSite mount && ReferenceEquals(CurrentMount.Value, mount))
            CurrentMount.Value = mount.Parent;
    }

    public static SourceLocation? GetSource(UIElement control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return Enabled ? ReactorDiagnostics.GetElement(control)?.CallSite : null;
    }

    public static void RegisterStaticInfo(Assembly assembly, Action<ReactorStaticInfoBuilder> fill)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(fill);
        var builder = new ReactorStaticInfoBuilder();
        fill(builder);
        lock (StaticInfo)
        {
            StaticInfo.Remove(assembly);
            StaticInfo.Add(assembly, builder);
        }
    }

    internal static string? GetDeclaredName(SourceLocation source)
    {
        lock (StaticInfo)
        {
            foreach (var (_, builder) in StaticInfo)
                if (builder.Names.TryGetValue(source, out var name)) return name;
        }
        return null;
    }
}

public sealed class ReactorStaticInfoBuilder
{
    internal Dictionary<SourceLocation, string> Names { get; } = [];
    internal Dictionary<string, string> Fingerprints { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, string> Hooks { get; } = new(StringComparer.Ordinal);
    internal Dictionary<SourceLocation, string> RenderHooks { get; } = [];
    internal string? ProjectDirectory { get; private set; }
    internal string? RootDirectory { get; private set; }

    public void Roots(string projectDirectory, string? rootDirectory)
    {
        ProjectDirectory = projectDirectory;
        RootDirectory = rootDirectory;
    }

    public void Name(string filePath, int lineNumber, int columnNumber, string name) =>
        Names[new(filePath, lineNumber, columnNumber)] = name;

    public void Source(string filePath, string fingerprint) => Fingerprints[filePath] = fingerprint;
    public void ComponentHooks(string componentTypeFullName, string hooks) => Hooks[componentTypeFullName] = hooks;
    public void RenderFunctionHooks(string filePath, int lineNumber, int columnNumber, string hooks) =>
        RenderHooks[new(filePath, lineNumber, columnNumber)] = hooks;
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class ReactorSourceTransparentAttribute : Attribute;
