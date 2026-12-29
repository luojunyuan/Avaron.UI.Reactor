using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class RecordSourceEvidence
{
    private sealed record Entry(string Section, string Owner, string Signature, string Key);
    private sealed record Row(Entry Entry, string Delta, string Status);
    private sealed record Report(string Commit, bool Dirty, Row[] Rows);
    private sealed record Probe(string State, string[] Observations);
    private sealed record Source(string Identity, string Kind, string Path, int Line, string Code);

    private static string Git(string directory, params string[] arguments)
    {
        var info = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, UseShellExecute = false
        };
        info.ArgumentList.Add("-C");
        info.ArgumentList.Add(directory);
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException("Cannot start git.");
        string output = process.StandardOutput.ReadToEnd(), error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new IOException(error);
        return output;
    }

    private static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException(path);
    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    private static string Cell(string? value)
    {
        value ??= "";
        if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static Dictionary<string, List<Source>> Index(string directory, string revision, string prefix, string[] types)
    {
        var args = new List<string> { "grep", "-l", "-F" };
        foreach (var type in types) { args.Add("-e"); args.Add("record " + type); }
        args.Add("--"); args.Add(prefix);
        var paths = Git(directory, args.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Distinct();
        var index = new Dictionary<string, List<Source>>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var tree = CSharpSyntaxTree.ParseText(Git(directory, "show", revision + ":" + path));
            foreach (var record in tree.GetRoot().DescendantNodes().OfType<RecordDeclarationSyntax>()
                         .Where(r => types.Contains(r.Identifier.ValueText, StringComparer.Ordinal)))
            {
                string type = record.Identifier.ValueText;
                string ns = string.Join(".", record.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                    .Reverse().Select(n => n.Name.ToString()));
                string parents = string.Join(".", record.Ancestors().OfType<TypeDeclarationSyntax>()
                    .Reverse().Select(n => n.Identifier.ValueText));
                string identity = ns + "." + parents + "." + type;
                void Add(string name, string kind, SyntaxNode node)
                {
                    string key = type + "." + name;
                    if (!index.TryGetValue(key, out var list)) index.Add(key, list = []);
                    string code = node.NormalizeWhitespace().ToFullString();
                    if (code.Length > 1200) code = code[..1200] + "…";
                    list.Add(new(identity, kind, path, tree.GetLineSpan(node.Span).StartLinePosition.Line + 1, code));
                }
                foreach (var property in record.Members.OfType<PropertyDeclarationSyntax>())
                {
                    var accessors = property.AccessorList?.Accessors;
                    bool auto = accessors is { Count: 2 } list &&
                        list.Any(a => a.IsKind(SyntaxKind.GetAccessorDeclaration)) &&
                        list.Any(a => a.IsKind(SyntaxKind.InitAccessorDeclaration)) &&
                        list.All(a => a.Body is null && a.ExpressionBody is null && !a.SemicolonToken.IsMissing);
                    bool partial = property.Modifiers.Any(SyntaxKind.PartialKeyword);
                    Add(property.Identifier.ValueText, partial ? (auto ? "partial-definition" : "partial-implementation")
                        : auto ? "auto-init" : "custom", property);
                }
                foreach (var parameter in record.ParameterList?.Parameters ?? default)
                    Add(parameter.Identifier.ValueText, "positional", parameter);
            }
        }
        return index;
    }

    private static Source? Find(Dictionary<string, List<Source>> index, string key, out string state)
    {
        var candidates = index.GetValueOrDefault(key) ?? [];
        if (candidates.Count == 0) { state = "missing"; return null; }
        if (candidates.Select(c => c.Identity).Distinct(StringComparer.Ordinal).Count() != 1)
        { state = "ambiguous"; return null; }
        if (candidates.Count == 2 && candidates.Count(c => c.Kind == "partial-definition") == 1 &&
            candidates.Count(c => c.Kind == "partial-implementation") == 1)
        {
            var implementation = candidates.Single(c => c.Kind == "partial-implementation");
            state = implementation.Kind;
            return implementation;
        }
        var explicitProperties = candidates.Where(c => c.Kind != "positional").ToArray();
        var selected = explicitProperties.Length > 0 ? explicitProperties : candidates.ToArray();
        if (selected.Length != 1) { state = "ambiguous"; return null; }
        state = selected[0].Kind;
        return selected[0];
    }

    internal static int Run(string[] args)
    {
        if (args.Length != 5)
        {
            Console.Error.WriteLine("Usage: ReviewModifierSource records root report.json Wpf.record-properties.json WinUI.record-properties.json output-directory");
            return 2;
        }
        var root = Path.GetFullPath(args[0]);
        var upstream = Path.Combine(root, "upstream", "Microsoft.UI.Reactor");
        var locked = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "compatibility", "upstream.lock.json")))
            .RootElement.GetProperty("target").GetProperty("commit").GetString()!;
        if (Git(upstream, "rev-parse", "HEAD").Trim() != locked ||
            Git(upstream, "status", "--porcelain", "--untracked-files=normal").Trim() != "" ||
            Git(root, "status", "--porcelain", "--untracked-files=normal", "--", "src/Avaron.UI.Reactor").Trim() != "")
            throw new InvalidOperationException("Record source evidence requires clean product and locked upstream sources.");
        string commit = Git(root, "rev-parse", "HEAD").Trim();
        var report = Read<Report>(args[1]);
        var wpf = Read<Dictionary<string, Probe>>(args[2]);
        var winui = Read<Dictionary<string, Probe>>(args[3]);
        var ownerPattern = new Regex(@"^record (?<type>\w+)(?: \(in .+\))?$", RegexOptions.CultureInvariant);
        var propertyPattern = new Regex(@" (?<name>\w+) \{ get; init; \}$", RegexOptions.CultureInvariant);
        var rows = report.Rows.Where(r => r.Delta != "removed" &&
            r.Entry.Section is "Public types" or "Advanced public types" &&
            ownerPattern.IsMatch(r.Entry.Owner) && propertyPattern.IsMatch(r.Entry.Signature)).ToArray();
        var types = wpf.Keys.Concat(winui.Keys).Select(k => k.Split(" | ")[0].Replace("record ", ""))
            .Distinct(StringComparer.Ordinal).ToArray();
        var localIndex = Index(root, "HEAD", "src/Avaron.UI.Reactor", types);
        var referenceIndex = Index(upstream, locked, "src", types);
        var output = Path.GetFullPath(args[4]);
        Directory.CreateDirectory(output);
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        using var csv = new StreamWriter(Path.Combine(output, "record-property-evidence.csv"), false, new UTF8Encoding(true));
        csv.WriteLine("Contract,Status,Source assessment,Behavior,Enum metadata,Wpf source,Wpf shape,Wpf code,WinUI source,WinUI shape,WinUI code");
        static IEnumerable<string> Behavior(Probe p) => p.Observations.Where(s => !s.StartsWith("enum:", StringComparison.Ordinal));
        static string EnumInfo(Probe? p) => p?.Observations.FirstOrDefault(s => s.StartsWith("enum:", StringComparison.Ordinal)) ?? "";
        foreach (var row in rows)
        {
            string type = ownerPattern.Match(row.Entry.Owner).Groups["type"].Value;
            string name = propertyPattern.Match(row.Entry.Signature).Groups["name"].Value;
            string key = "record " + type + " | " + row.Entry.Signature;
            var lp = wpf.GetValueOrDefault(key);
            var rp = winui.GetValueOrDefault(key);
            Source? a = null, b = null;
            string left = "not-probed", right = "not-probed";
            if (lp is not null || rp is not null)
            {
                a = Find(localIndex, type + "." + name, out left);
                b = Find(referenceIndex, type + "." + name, out right);
            }
            string source = lp is null && rp is null ? "not-probed"
                : left == "ambiguous" || right == "ambiguous" ? "ambiguous"
                : a is null || b is null ? "missing"
                : left == "partial-implementation" || right == "partial-implementation" ? "mapped-partial"
                : left is not ("auto-init" or "positional") || right is not ("auto-init" or "positional") ? "custom"
                : left == right ? "same-auto" : "mapped-auto";
            string behavior = lp is null || rp is null || lp.State != "observed" || rp.State != "observed" ? "unavailable"
                : Behavior(lp).SequenceEqual(Behavior(rp), StringComparer.Ordinal) ? "same-observed" : "different-observed";
            string enums = EnumInfo(lp) == "" || EnumInfo(rp) == "" ? "unavailable"
                : EnumInfo(lp) == EnumInfo(rp) ? "same" : "different";
            counts[source + "/" + behavior] = counts.GetValueOrDefault(source + "/" + behavior) + 1;
            csv.WriteLine(string.Join(",", new[]
            {
                Cell(row.Entry.Key), Cell(row.Status), Cell(source), Cell(behavior), Cell(enums),
                Cell(a is null ? "" : a.Path + ":" + a.Line.ToString(CultureInfo.InvariantCulture)), Cell(left), Cell(a?.Code),
                Cell(b is null ? "" : b.Path + ":" + b.Line.ToString(CultureInfo.InvariantCulture)), Cell(right), Cell(b?.Code)
            }));
        }
        csv.Flush();
        var summary = new { localCommit = commit, upstreamCommit = locked, reportCommit = report.Commit, reportDirty = report.Dirty,
            reportMatchesSource = report.Commit == commit && !report.Dirty,
            inputs = args.Skip(1).Take(3).Select(p => new { path = Path.GetFullPath(p), sha256 = Hash(p) }), counts,
            note = "Source shapes and sampled behavior are evidence only. No acceptance decisions are created." };
        File.WriteAllText(Path.Combine(output, "record-property-summary.json"), JsonSerializer.Serialize(summary,
            new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine(JsonSerializer.Serialize(counts));
        return 0;
    }
}
