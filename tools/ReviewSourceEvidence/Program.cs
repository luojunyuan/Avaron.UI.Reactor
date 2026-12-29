using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

if (args.Length != 5)
{
    Console.Error.WriteLine("Usage: ReviewSourceEvidence root report.json Wpf.cobertura.xml WinUI.cobertura.xml output-directory");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var upstream = Path.Combine(root, "upstream", "Microsoft.UI.Reactor");
var locked = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "compatibility", "upstream.lock.json")))
    .RootElement.GetProperty("target").GetProperty("commit").GetString();
static string GitAt(string directory, params string[] arguments)
{
    var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, UseShellExecute = false };
    start.ArgumentList.Add("-C");
    start.ArgumentList.Add(directory);
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start) ?? throw new IOException("Cannot start git.");
    var output = process.StandardOutput.ReadToEnd();
    var error = process.StandardError.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0) throw new IOException(error);
    return output;
}
if (GitAt(upstream, "rev-parse", "HEAD").Trim() != locked || GitAt(upstream, "status", "--porcelain", "--untracked-files=normal").Trim() != "")
    throw new InvalidOperationException("The upstream checkout must match the clean locked commit.");
const string localGitPrefix = "src/Avaron.UI.Reactor/Advanced/Charting/D3";
const string upstreamGitPrefix = "src/Reactor.Advanced/Charting/D3";
if (GitAt(root, "status", "--porcelain", "--untracked-files=normal", "--", localGitPrefix).Trim() != "")
    throw new InvalidOperationException("Commit D3 product changes before comparing source evidence.");
var localCommit = GitAt(root, "rev-parse", "HEAD").Trim();

var localPrefix = Path.Combine(root, "src", "Avaron.UI.Reactor", "Advanced", "Charting", "D3");
var upstreamPrefix = Path.Combine(upstream, "src", "Reactor.Advanced", "Charting", "D3");
var local = Coverage.Load(args[2], localPrefix);
var reference = Coverage.Load(args[3], upstreamPrefix);
var report = JsonSerializer.Deserialize<Report>(File.ReadAllText(args[1]),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException(args[1]);
var outputDirectory = Path.GetFullPath(args[4]);
Directory.CreateDirectory(outputDirectory);
var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
var sourceCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
static string Normalize(string text) => text.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal)
    .Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);
bool SameSource(string relative)
{
    if (!sourceCache.TryGetValue(relative, out var equal))
    {
        var path = relative.Replace('\\', '/');
        // Read Git objects. Some managed environments expose protected working
        // files as ciphertext to processes that are not approved readers.
        var a = GitAt(root, "show", $"HEAD:{localGitPrefix}/{path}");
        var b = GitAt(upstream, "show", $"{locked}:{upstreamGitPrefix}/{path}");
        equal = Normalize(a) == Normalize(b);
        sourceCache.Add(relative, equal);
    }
    return equal;
}
static string Cell(string value)
{
    if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') value = "'" + value;
    return "\"" + value.Replace("\"", "\"\"") + "\"";
}
static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
using var csv = new StreamWriter(Path.Combine(outputDirectory, "d3-source-evidence.csv"), false, new UTF8Encoding(true));
csv.WriteLine("Contract,Status,Source,Source equal,Assessment,Wpf coverage,WinUI coverage");
foreach (var row in report.Rows.Where(r => r.Delta != "removed" && r.Entry.Section == "Advanced public types"))
{
    var entry = row.Entry;
    var owner = entry.Owner.Length == 0 ? entry.Signature : entry.Owner;
    var type = Regex.Match(owner, @"^(?:static class|class|record|struct|interface) (?<name>\w+(?:<[^>]+>)?)");
    if (!type.Success) continue;
    var name = type.Groups["name"].Value;
    var left = local.Find(name);
    var right = reference.Find(name);
    string source = "", assessment = "no-coverage-class", wpf = "", winui = "";
    if (left.Length > 1 || right.Length > 1) assessment = "ambiguous-class";
    else if (left.Length == 1 && right.Length == 1)
    {
        var a = left[0];
        var b = right[0];
        source = a.Relative;
        if (!string.Equals(a.Relative, b.Relative, StringComparison.OrdinalIgnoreCase))
            assessment = "different-source-path";
        else if (!SameSource(source)) assessment = "different-source";
        else if (entry.Owner.Length == 0) assessment = "type-only";
        else
        {
            var methods = Targets.For(entry.Signature);
            if (methods.Length == 0) assessment = "unmapped-member";
            else
            {
                var aResult = a.Resolve(methods);
                var bResult = b.Resolve(methods);
                wpf = aResult.Description;
                winui = bResult.Description;
                assessment = aResult.Ambiguous || bResult.Ambiguous ? "ambiguous-overload"
                    : !aResult.Complete || !bResult.Complete ? "missing-sequence-points"
                    : aResult.Full && bResult.Full ? "full-coverage-both"
                    : aResult.Hit && bResult.Hit ? "partial-coverage-both" : "not-hit-both";
            }
        }
    }
    counts[assessment] = counts.GetValueOrDefault(assessment) + 1;
    csv.WriteLine(string.Join(",", new[] { entry.Key, row.Status, source,
        source.Length == 0 ? "" : SameSource(source).ToString(), assessment, wpf, winui }.Select(Cell)));
}
csv.Flush();
var summary = new
{
    upstream = locked,
    localCommit,
    report = new { path = Path.GetFullPath(args[1]), sha256 = Hash(args[1]) },
    coverage = new[] { args[2], args[3] }.Select(p => new { path = Path.GetFullPath(p), sha256 = Hash(p) }),
    counts,
    note = "Coverage is evidence of execution, not equivalence. Class and overload matching is conservative. No decisions are created."
};
File.WriteAllText(Path.Combine(outputDirectory, "d3-source-evidence.json"),
    JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(JsonSerializer.Serialize(counts));
return 0;

sealed record Entry(string Section, string Owner, string Signature, string Key);
sealed record Row(Entry Entry, string Delta, string Status);
sealed record Report(Row[] Rows);
sealed record Target(string Name, int Arity);
static class Targets
{
    private static int Arity(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        int depth = 0, count = 1;
        foreach (var c in text)
        {
            if (c is '<' or '[' or '(') depth++;
            else if (c is '>' or ']' or ')') depth--;
            else if (c == ',' && depth == 0) count++;
        }
        return count;
    }
    public static int ParameterCount(string signature)
    {
        var start = signature.IndexOf('(');
        if (start < 0) return -1;
        int depth = 1;
        for (int i = start + 1; i < signature.Length; i++)
        {
            if (signature[i] == '(') depth++;
            if (signature[i] == ')' && --depth == 0) return Arity(signature[(start + 1)..i]);
        }
        return -1;
    }
    public static Target[] For(string signature)
    {
        var property = Regex.Match(signature, @"\s(?<name>\w+) \{ (?<access>[^}]+) \}$");
        if (property.Success)
        {
            var name = property.Groups["name"].Value;
            var access = property.Groups["access"].Value;
            var result = new List<Target>();
            if (access.Contains("get;", StringComparison.Ordinal)) result.Add(new("get_" + name, 0));
            if (access.Contains("set;", StringComparison.Ordinal) || access.Contains("init;", StringComparison.Ordinal))
                result.Add(new("set_" + name, 1));
            return [.. result];
        }
        var method = Regex.Match(signature, @"^(?<name>\w+)(?:<[^>]+>)?\(");
        if (!method.Success) return [];
        var methodName = method.Groups["name"].Value;
        return [new(methodName == "new" ? ".ctor" : methodName, ParameterCount(signature))];
    }
}
sealed record Method(string Name, int Arity, double Line, double Branch);
sealed record Resolution(string Description, bool Ambiguous, bool Complete, bool Full, bool Hit);
sealed record CoveredClass(string Name, string Relative, Method[] Methods)
{
    public Resolution Resolve(Target[] targets)
    {
        var results = targets.Select(t => (Target: t, Matches: Methods.Where(m => m.Name == t.Name && m.Arity == t.Arity).ToArray())).ToArray();
        var description = string.Join(" | ", results.Select(r => r.Matches.Length == 1
            ? $"{r.Target.Name}/{r.Target.Arity}:line={r.Matches[0].Line.ToString("R", CultureInfo.InvariantCulture)},branch={r.Matches[0].Branch.ToString("R", CultureInfo.InvariantCulture)}"
            : $"{r.Target.Name}/{r.Target.Arity}:candidates={r.Matches.Length}"));
        return new(description, results.Any(r => r.Matches.Length > 1), results.All(r => r.Matches.Length == 1),
            results.All(r => r.Matches.Length == 1 && r.Matches[0].Line == 1 && r.Matches[0].Branch == 1),
            results.All(r => r.Matches.Length == 1 && r.Matches[0].Line > 0));
    }
}
sealed class Coverage(Dictionary<string, CoveredClass[]> classes)
{
    public CoveredClass[] Find(string name) => classes.GetValueOrDefault(name) ?? [];
    public static Coverage Load(string xml, string prefix)
    {
        var document = XDocument.Load(xml);
        var classes = new List<CoveredClass>();
        foreach (var c in document.Descendants("class"))
        {
            var name = (string?)c.Attribute("name") ?? "";
            name = name.Replace("Microsoft.UI.Reactor", "Avaron.UI.Reactor", StringComparison.Ordinal);
            if (!name.StartsWith("Avaron.UI.Reactor.Charting.D3.", StringComparison.Ordinal)) continue;
            var file = (string?)c.Attribute("filename");
            if (string.IsNullOrEmpty(file)) continue;
            var relative = Path.GetRelativePath(prefix, Path.GetFullPath(file));
            if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
            static double Rate(XElement e, string attribute) =>
                double.TryParse((string?)e.Attribute(attribute), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;
            var methods = c.Element("methods")?.Elements("method").Select(m => new Method(
                (string?)m.Attribute("name") ?? "", Targets.ParameterCount((string?)m.Attribute("signature") ?? ""),
                Rate(m, "line-rate"), Rate(m, "branch-rate"))).ToArray() ?? [];
            classes.Add(new(name["Avaron.UI.Reactor.Charting.D3.".Length..], relative, methods));
        }
        return new(classes.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal));
    }
}
