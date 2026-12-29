using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

if (args.Length != 8)
{
    Console.Error.WriteLine("Usage: ReviewLedger report.json Wpf.metadata.json WinUI.metadata.json Wpf.modifiers.json WinUI.modifiers.json Wpf.specific-modifiers.json WinUI.specific-modifiers.json output-directory");
    return 2;
}

var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
    ?? throw new InvalidDataException(path);
static string Cell(string? s)
{
    s ??= "";
    if (s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') s = "'" + s;
    return "\"" + s.Replace("\"", "\"\"") + "\"";
}

var report = Read<Report>(args[0]);
var wpfSnapshot = Read<Snapshot>(args[1]);
var winuiSnapshot = Read<Snapshot>(args[2]);
var wpfModifiers = Read<Dictionary<string, ModifierProbe>>(args[3]);
var winuiModifiers = Read<Dictionary<string, ModifierProbe>>(args[4]);
foreach (var (key, value) in Read<Dictionary<string, ModifierProbe>>(args[5])) wpfModifiers.Add(key, value);
foreach (var (key, value) in Read<Dictionary<string, ModifierProbe>>(args[6])) winuiModifiers.Add(key, value);
var mapping = new TypeMapping(wpfSnapshot, winuiSnapshot);
var wpf = new SnapshotIndex(wpfSnapshot);
var winui = new SnapshotIndex(winuiSnapshot);
Directory.CreateDirectory(args[7]);
var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
using var csv = new StreamWriter(Path.Combine(args[7], "metadata-ledger.csv"), false, new UTF8Encoding(true));
using var modifierCsv = new StreamWriter(Path.Combine(args[7], "modifier-runtime-ledger.csv"), false, new UTF8Encoding(true));
modifierCsv.WriteLine("Section,Owner,Signature,Source,Line,Status,Assessment,Enum metadata,Wpf observations,WinUI observations");
var modifierCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
int differentEnums = 0;
csv.WriteLine("Section,Owner,Signature,Source,Line,Status,Task,Assessment,Reason,Wpf detail,WinUI detail");
foreach (var row in report.Rows.Where(r => r.Delta != "removed"))
{
    var entry = row.Entry;
    if (entry.Section.EndsWith("Modifiers", StringComparison.OrdinalIgnoreCase))
    {
        var leftProbe = wpfModifiers.GetValueOrDefault(entry.Signature);
        var rightProbe = winuiModifiers.GetValueOrDefault(entry.Signature);
        static IEnumerable<string> Behavior(ModifierProbe p) =>
            p.Observations.Where(s => !s.StartsWith("enum-inputs:", StringComparison.Ordinal));
        static string EnumMetadata(ModifierProbe? p) => p?.Observations.FirstOrDefault(
            s => s.StartsWith("enum-inputs:", StringComparison.Ordinal)) ?? "";
        string enumMetadata = EnumMetadata(leftProbe) == "" || EnumMetadata(rightProbe) == "" ? "unavailable"
            : EnumMetadata(leftProbe) == EnumMetadata(rightProbe) ? "same" : "different";
        if (enumMetadata == "different") differentEnums++;
        string modifierAssessment = leftProbe is null || rightProbe is null ? "not-probed"
            : leftProbe.State != "observed" || rightProbe.State != "observed" ? "unsupported"
            : Behavior(leftProbe).SequenceEqual(Behavior(rightProbe), StringComparer.Ordinal)
                ? "same-observed" : "different-observed";
        modifierCounts[modifierAssessment] = modifierCounts.GetValueOrDefault(modifierAssessment) + 1;
        static string Describe(ModifierProbe? probe) => probe is null ? "" :
            probe.State + " | " + string.Join(" | ", probe.Observations);
        modifierCsv.WriteLine(string.Join(",", new[]
        {
            Cell(entry.Section), Cell(entry.Owner), Cell(entry.Signature), Cell(entry.Path),
            entry.Line.ToString(CultureInfo.InvariantCulture), Cell(row.Status), Cell(modifierAssessment),
            Cell(enumMetadata), Cell(Describe(leftProbe)), Cell(Describe(rightProbe))
        }));
    }
    var left = wpf.Find(entry);
    var right = winui.Find(entry);
    string assessment;
    string reason;
    if (entry.Section is "Projects" or "Specifications" or "Test projects")
        (assessment, reason) = ("inventory", "Requires source and project review");
    else if (entry.Section == "Theme tokens")
        (assessment, reason) = ("theme", "See theme.resources runtime observations");
    else if (left.Count == 0 || right.Count == 0)
        (assessment, reason) = ("unresolved", $"Candidates WPF={left.Count}, WinUI={right.Count}");
    else if (left.Count != 1 || right.Count != 1)
        (assessment, reason) = ("ambiguous", $"Candidates WPF={left.Count}, WinUI={right.Count}");
    else if (left[0].Contains("unavailable:", StringComparison.Ordinal) || right[0].Contains("unavailable:", StringComparison.Ordinal))
        (assessment, reason) = ("unavailable", "Reflection metadata unavailable");
    else if (left[0] == right[0])
        (assessment, reason) = ("same-metadata", "CLR metadata matches; behavior still requires review");
    else if (mapping.Apply(left[0]) == mapping.Apply(right[0]))
        (assessment, reason) = ("mapped-metadata", "Unique Reactor type names match after namespace mapping; verify type identity and behavior");
    else
        (assessment, reason) = ("different-metadata", "Inspect platform types, constraints, accessors or defaults");

    counts[assessment] = counts.GetValueOrDefault(assessment) + 1;
    csv.WriteLine(string.Join(",", new[]
    {
        Cell(entry.Section), Cell(entry.Owner), Cell(entry.Signature), Cell(entry.Path),
        entry.Line.ToString(CultureInfo.InvariantCulture), Cell(row.Status), Cell(row.TaskId),
        Cell(assessment), Cell(reason),
        Cell(assessment is "different-metadata" or "mapped-metadata" or "unavailable" or "ambiguous" ? string.Join(" || ", left) : ""),
        Cell(assessment is "different-metadata" or "mapped-metadata" or "unavailable" or "ambiguous" ? string.Join(" || ", right) : "")
    }));
}
csv.Flush();
modifierCsv.Flush();
var summary = new
{
    report.Commit, report.Dirty, report.Baseline,
    inputs = args.Take(7).Select(p => new { path = Path.GetFullPath(p), sha256 = Hash(p) }),
    counts,
    modifierCounts,
    differentEnums,
    note = "Metadata and sampled modifier observations are evidence only. No acceptance decisions are created."
};
File.WriteAllText(Path.Combine(args[7], "summary.json"),
    JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(JsonSerializer.Serialize(new { counts, modifierCounts }));
return 0;

static string Hash(string path) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

sealed record Entry(string Section, string Owner, string Signature, string Path, int Line);
sealed record Row(Entry Entry, string Delta, string Status, string? TaskId);
sealed record Report(string Commit, bool Dirty, JsonElement Baseline, Row[] Rows);
sealed record Member(string Signature, string Detail);
sealed record TypeEntry(string Kind, string Name, string Namespace, string Detail, Member[] Members);
sealed record Global(string Section, string Signature, string Detail, string DeclaringType);
sealed record Snapshot(TypeEntry[] Types, Global[] Globals);
sealed record ModifierProbe(string State, string[] Observations);

// Only unique names present in both Reactor assemblies can be proposed as
// namespace mappings. The original CLR names remain in the ledger.
sealed class TypeMapping
{
    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal);
    private readonly Regex? pattern;

    public TypeMapping(Snapshot wpf, Snapshot winui)
    {
        var local = wpf.Types.GroupBy(t => (t.Kind, t.Name)).ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var group in winui.Types.GroupBy(t => (t.Kind, t.Name)))
        {
            if (group.Count() != 1 || !local.TryGetValue(group.Key, out var peers) || peers.Length != 1) continue;
            var reference = group.Single();
            foreach (var type in new[] { reference, peers[0] })
            {
                if (type.Name.Contains('.') || string.IsNullOrEmpty(type.Namespace)) continue;
                string name = type.Name;
                int open = name.IndexOf('<');
                if (open >= 0)
                {
                    int arity = name[(open + 1)..^1].Count(c => c == ',') + 1;
                    name = name[..open] + "`" + arity;
                }
                names[type.Namespace + "." + name] = "@reactor:" + type.Kind + ":" + type.Name;
                names[type.Namespace + "." + type.Name] = "@reactor:" + type.Kind + ":" + type.Name;
            }
        }
        if (names.Count > 0)
            pattern = new Regex("(?:" + string.Join("|", names.Keys.OrderByDescending(n => n.Length).Select(Regex.Escape)) +
                @")(?![A-Za-z0-9_`])", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }

    public string Apply(string value) => pattern?.Replace(value, m => names[m.Value]) ?? value;
}

sealed class SnapshotIndex
{
    private readonly Dictionary<string, List<TypeEntry>> types = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Global>> globals = new(StringComparer.Ordinal);

    private static string Normalize(string s) =>
        s.Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);
    private static string Key(params string[] parts) => string.Join('\u001f', parts);

    public SnapshotIndex(Snapshot snapshot)
    {
        foreach (var type in snapshot.Types)
        {
            var key = Key(type.Kind, type.Name);
            if (!types.TryGetValue(key, out var list)) types.Add(key, list = []);
            list.Add(type);
        }
        foreach (var method in snapshot.Globals)
        {
            var key = Key(method.Section, method.Signature);
            if (!globals.TryGetValue(key, out var list)) globals.Add(key, list = []);
            list.Add(method);
        }
    }

    public List<string> Find(Entry entry)
    {
        string section = entry.Section.StartsWith("Advanced ", StringComparison.Ordinal)
            ? char.ToUpperInvariant(entry.Section[9]) + entry.Section[10..] : entry.Section;
        if (section is "Factories" or "Modifiers" or "Hooks")
            return globals.GetValueOrDefault(Key(section, entry.Signature))?
                .Select(g => g.DeclaringType + ":" + g.Detail).Distinct(StringComparer.Ordinal).ToList() ?? [];
        if (section == "Enums")
        {
            var name = entry.Signature.Split(' ')[0];
            return types.GetValueOrDefault(Key("enum", name))?.Select(t =>
                t.Detail + ":" + string.Join(",", t.Members.Select(m => m.Signature + "=" + m.Detail))).ToList() ?? [];
        }
        if (section == "Reference builders")
        {
            var split = entry.Signature.IndexOf('.');
            if (split < 0) return [];
            var name = entry.Signature[..split];
            var signature = entry.Signature[(split + 1)..];
            return types.Values.SelectMany(t => t).Where(t => t.Name == name)
                .SelectMany(t => t.Members.Where(m => m.Signature == signature)
                    .Select(m => t.Namespace + "." + t.Name + ":" + m.Detail)).ToList();
        }
        if (section != "Public types") return [];

        var owner = entry.Owner.Length == 0 ? entry.Signature : entry.Owner;
        var match = Regex.Match(owner, @"^(static class|class|record|interface|struct) (.+?)(?: \(in (.+)\))?$",
            RegexOptions.CultureInvariant);
        if (!match.Success) return [];
        var candidates = types.GetValueOrDefault(Key(match.Groups[1].Value, match.Groups[2].Value)) ?? [];
        if (match.Groups[3].Success)
            candidates = candidates.Where(t => t.Namespace == Normalize(match.Groups[3].Value)).ToList();
        if (entry.Owner.Length == 0)
            return candidates.Select(t => t.Namespace + "." + t.Name + ":" + t.Detail).ToList();
        return candidates.SelectMany(t => t.Members.Where(m => m.Signature == entry.Signature)
            .Select(m => t.Namespace + "." + t.Name + ":" + m.Detail)).ToList();
    }
}
