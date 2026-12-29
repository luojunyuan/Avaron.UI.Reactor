using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args.Length > 0 && args[0] == "records")
    return RecordSourceEvidence.Run(args[1..]);

if (args.Length != 5)
{
    Console.Error.WriteLine("Usage: ReviewModifierSource root report.json Wpf.specific-modifiers.json WinUI.specific-modifiers.json output-directory");
    return 2;
}

static string Git(string directory, params string[] arguments)
{
    var start = new ProcessStartInfo("git")
    {
        RedirectStandardOutput = true, RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        UseShellExecute = false
    };
    start.ArgumentList.Add("-C");
    start.ArgumentList.Add(directory);
    foreach (var arg in arguments) start.ArgumentList.Add(arg);
    using var process = Process.Start(start) ?? throw new IOException("Cannot start git.");
    var output = process.StandardOutput.ReadToEnd();
    var error = process.StandardError.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0) throw new IOException(error);
    return output;
}

static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException(path);
static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
static string Cell(string? value)
{
    value ??= "";
    if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') value = "'" + value;
    return "\"" + value.Replace("\"", "\"\"") + "\"";
}
static string TypeName(TypeSyntax? type) => (type?.ToString().Split('.').LastOrDefault() ?? "")
    .Split('<')[0].TrimEnd('?');
static string SignatureKey(string receiver, string name, IEnumerable<string> parameters) =>
    receiver + "." + name + "(" + string.Join(",", parameters) + ")";
static string? ReportKey(string signature)
{
    var match = Regex.Match(signature, @"^(?<receiver>\w+)\.(?<name>\w+)\((?<args>.*)\) → ");
    if (!match.Success) return null;
    var args = match.Groups["args"].Value;
    // The selected data setters have simple parameter types. Complex signatures
    // are left unresolved instead of guessing at overload identity.
    if (args.Contains('<') || args.Contains('>')) return null;
    var names = args.Length == 0 ? [] : args.Split(',').Select(p =>
        p.Split('=')[0].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Last()).ToArray();
    return SignatureKey(match.Groups["receiver"].Value, match.Groups["name"].Value, names);
}

static string? Direct(MethodDeclarationSyntax method)
{
    var expression = method.ExpressionBody?.Expression;
    if (expression is null && method.Body?.Statements is [ReturnStatementSyntax ret]) expression = ret.Expression;
    if (expression is not WithExpressionSyntax with || with.Expression is not IdentifierNameSyntax receiver ||
        receiver.Identifier.ValueText != method.ParameterList.Parameters[0].Identifier.ValueText) return null;
    var parameters = method.ParameterList.Parameters.Skip(1).Select((p, i) => (p.Identifier.ValueText, i))
        .ToDictionary(p => p.ValueText, p => p.i, StringComparer.Ordinal);
    var assignments = new List<string>();
    foreach (var expressionItem in with.Initializer.Expressions)
    {
        if (expressionItem is not AssignmentExpressionSyntax assignment ||
            !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) ||
            assignment.Left is not IdentifierNameSyntax property) return null;
        string? value = assignment.Right switch
        {
            IdentifierNameSyntax id when parameters.TryGetValue(id.Identifier.ValueText, out int index) => "$" + index,
            LiteralExpressionSyntax literal => "literal:" + literal.Token.ValueText,
            MemberAccessExpressionSyntax member => "member:" +
                member.Expression.ToString().Split('.').Last() + "." + member.Name.Identifier.ValueText,
            _ => null
        };
        if (value is null) return null;
        assignments.Add(property.Identifier.ValueText + "=" + value);
    }
    return assignments.Count == 0 ? null : string.Join(";", assignments);
}

var root = Path.GetFullPath(args[0]);
var upstream = Path.Combine(root, "upstream", "Microsoft.UI.Reactor");
var locked = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "compatibility", "upstream.lock.json")))
    .RootElement.GetProperty("target").GetProperty("commit").GetString()!;
if (Git(upstream, "rev-parse", "HEAD").Trim() != locked ||
    Git(upstream, "status", "--porcelain", "--untracked-files=normal").Trim() != "")
    throw new InvalidOperationException("The upstream checkout must match the clean locked commit.");
if (Git(root, "status", "--porcelain", "--untracked-files=normal", "--", "src/Avaron.UI.Reactor").Trim() != "")
    throw new InvalidOperationException("Commit product changes before reviewing source.");
var localCommit = Git(root, "rev-parse", "HEAD").Trim();
var report = Read<Report>(args[1]);
var wpf = Read<Dictionary<string, Probe>>(args[2]);
var winui = Read<Dictionary<string, Probe>>(args[3]);
static IEnumerable<string> Behavior(Probe p) =>
    p.Observations.Where(s => !s.StartsWith("enum-inputs:", StringComparison.Ordinal));
var rows = report.Rows.Where(r => r.Delta != "removed" &&
    r.Entry.Section.EndsWith("Modifiers", StringComparison.OrdinalIgnoreCase) &&
    !r.Entry.Signature.StartsWith("T.", StringComparison.Ordinal) && ReportKey(r.Entry.Signature) is not null)
    .ToArray();
var receivers = rows.Select(r => ReportKey(r.Entry.Signature)!.Split('.')[0]).Distinct().ToArray();

Dictionary<string, List<SourceMethod>> Index(string directory, string revision, string prefix)
{
    var command = new List<string> { "grep", "-l", "-F" };
    foreach (var receiver in receivers) { command.Add("-e"); command.Add("this " + receiver); }
    command.Add("--"); command.Add(prefix);
    var paths = Git(directory, command.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
    var index = new Dictionary<string, List<SourceMethod>>(StringComparer.Ordinal);
    foreach (var path in paths)
    {
        var source = Git(directory, "show", revision + ":" + path);
        var tree = CSharpSyntaxTree.ParseText(source);
        foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var parameters = method.ParameterList.Parameters;
            if (parameters.Count == 0 || !parameters[0].Modifiers.Any(SyntaxKind.ThisKeyword)) continue;
            var receiver = TypeName(parameters[0].Type);
            if (!receivers.Contains(receiver)) continue;
            var key = SignatureKey(receiver, method.Identifier.ValueText, parameters.Skip(1).Select(p => p.Identifier.ValueText));
            if (!index.TryGetValue(key, out var list)) index.Add(key, list = []);
            int line = tree.GetLineSpan(method.Span).StartLinePosition.Line + 1;
            list.Add(new(path, line, Direct(method), method.NormalizeWhitespace().ToFullString()));
        }
    }
    return index;
}

var localIndex = Index(root, "HEAD", "src/Avaron.UI.Reactor");
var referenceIndex = Index(upstream, locked, "src/Reactor");
var output = Path.GetFullPath(args[4]);
Directory.CreateDirectory(output);
var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
using var csv = new StreamWriter(Path.Combine(output, "modifier-source-evidence.csv"), false, new UTF8Encoding(true));
csv.WriteLine("Contract,Status,Assessment,Behavior,Enum metadata,Wpf source,Wpf direct,Wpf code,WinUI source,WinUI direct,WinUI code");
foreach (var row in rows)
{
    var key = ReportKey(row.Entry.Signature)!;
    var left = localIndex.GetValueOrDefault(key) ?? [];
    var right = referenceIndex.GetValueOrDefault(key) ?? [];
    var a = left.Count == 1 ? left[0] : null;
    var b = right.Count == 1 ? right[0] : null;
    string assessment = left.Count > 1 || right.Count > 1 ? "ambiguous"
        : a is null || b is null ? "missing"
        : a.Direct is null || b.Direct is null ? "complex"
        : a.Direct == b.Direct ? "same-direct" : "different-direct";
    var lp = wpf.GetValueOrDefault(row.Entry.Signature);
    var rp = winui.GetValueOrDefault(row.Entry.Signature);
    string behavior = lp is null || rp is null || lp.State != "observed" || rp.State != "observed" ? "unavailable"
        : Behavior(lp).SequenceEqual(Behavior(rp), StringComparer.Ordinal) ? "same-observed" : "different-observed";
    static string EnumInfo(Probe? p) => p?.Observations.FirstOrDefault(s => s.StartsWith("enum-inputs:", StringComparison.Ordinal)) ?? "";
    string enums = EnumInfo(lp) == "" || EnumInfo(rp) == "" ? "unavailable"
        : EnumInfo(lp) == EnumInfo(rp) ? "same" : "different";
    counts[assessment + "/" + behavior] = counts.GetValueOrDefault(assessment + "/" + behavior) + 1;
    csv.WriteLine(string.Join(",", new[]
    {
        Cell(row.Entry.Key), Cell(row.Status), Cell(assessment), Cell(behavior), Cell(enums),
        Cell(a is null ? "" : a.Path + ":" + a.Line.ToString(CultureInfo.InvariantCulture)), Cell(a?.Direct), Cell(a?.Code),
        Cell(b is null ? "" : b.Path + ":" + b.Line.ToString(CultureInfo.InvariantCulture)), Cell(b?.Direct), Cell(b?.Code)
    }));
}
csv.Flush();
var summary = new { localCommit, upstreamCommit = locked, reportCommit = report.Commit, reportDirty = report.Dirty,
    reportMatchesSource = report.Commit == localCommit && !report.Dirty,
    inputs = args.Skip(1).Take(3).Select(p => new { path = Path.GetFullPath(p), sha256 = Hash(p) }), counts,
    note = "Syntax and sampled behavior are evidence only. No acceptance decisions are created." };
File.WriteAllText(Path.Combine(output, "modifier-source-summary.json"), JsonSerializer.Serialize(summary,
    new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(JsonSerializer.Serialize(counts));
return 0;

sealed record Entry(string Section, string Signature, string Key);
sealed record Row(Entry Entry, string Delta, string Status);
sealed record Report(string Commit, bool Dirty, Row[] Rows);
sealed record Probe(string State, string[] Observations);
sealed record SourceMethod(string Path, int Line, string? Direct, string Code);
