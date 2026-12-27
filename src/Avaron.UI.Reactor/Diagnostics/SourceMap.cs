using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;

namespace Avaron.UI.Reactor.Diagnostics;

/// <summary>Source file and line associated with a rendered element.</summary>
public readonly record struct SourceLocation(string FilePath, int LineNumber, int ColumnNumber)
{
    public SourceLocation(string FilePath, int LineNumber) : this(FilePath, LineNumber, 0) { }
    public int Line { get => LineNumber; init => LineNumber = value; }
    public int Column { get => ColumnNumber; init => ColumnNumber = value; }
    public string? DeclaredName => ReactorSourceMap.GetDeclaredName(this);
    public override string ToString() => $"{FilePath}:{LineNumber}";

    public string ToShortString()
    {
        if (string.IsNullOrEmpty(FilePath)) return LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var separator = Math.Max(FilePath.LastIndexOf('/'), FilePath.LastIndexOf('\\'));
        return $"{FilePath[(separator + 1)..]}:{LineNumber}";
    }
}

/// <summary>Compile-time mapping from an Avaron factory call to its source location.</summary>
public readonly record struct SourceMapEntry(string Factory, string FilePath, int Line, int Column);

/// <summary>Runtime registry for the source-map entries generated into each consumer assembly.</summary>
public static class AvaronSourceMap
{
    private static readonly ConcurrentDictionary<Assembly, IReadOnlyList<SourceMapEntry>> EntriesByAssembly = new();

    /// <summary>Returns factory call-site entries registered for <paramref name="assembly"/>.</summary>
    public static IReadOnlyList<SourceMapEntry> GetEntries(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return EntriesByAssembly.TryGetValue(assembly, out var entries) ? entries : Array.Empty<SourceMapEntry>();
    }

    /// <summary>Registers an immutable snapshot of generated call-site entries for an assembly.</summary>
    public static void Register(Assembly assembly, IEnumerable<SourceMapEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(entries);
        EntriesByAssembly[assembly] = Array.AsReadOnly(entries.ToArray());
    }
}
