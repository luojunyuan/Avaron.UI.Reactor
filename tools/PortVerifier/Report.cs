using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace PortVerifier;

internal record Row(Entry Entry, string Delta, string Shape, string[] Candidates, string? Native,
    string? TaskId, string Status);

internal static class Report
{
    private sealed record GapGroup(string Priority, string Category, string Finding, string Action,
        int[] Different, int[] Missing);
    private sealed record GapMap(string Commit, string IndexBlob, GapGroup[] Groups);

    // Review notes describe the pinned upstream lines. They never affect matching or acceptance.
    private static Dictionary<(int Line, string Shape), GapGroup> ReadGapGroups(Pin target)
    {
        var map = Contracts.Read<GapMap>("compatibility/signature-triage.json");
        var groups = new Dictionary<(int, string), GapGroup>();
        if (map.Commit != target.Commit || map.IndexBlob != target.IndexBlob) return groups;
        foreach (var group in map.Groups)
        {
            foreach (int line in group.Different) groups.Add((line, "different"), group);
            foreach (int line in group.Missing) groups.Add((line, "missing"), group);
        }
        return groups;
    }

    // Keep one row per active declaration, including overloads. The source index
    // is versioned upstream data, so quote spreadsheet cells and guard formulas.
    private static void WriteSignatureGaps(string path, IEnumerable<Row> current, Pin target)
    {
        static string Cell(string? value)
        {
            value ??= "";
            if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        var groups = ReadGapGroups(target);
        using var csv = new StreamWriter(path, false, new UTF8Encoding(true));
        csv.WriteLine("Section,Status,Owner,Upstream signature,WPF candidates,Source,Line,Task,Priority,Category,Finding,Action");
        foreach (var row in current.Where(r => r.Shape is "missing" or "different"))
        {
            var e = row.Entry;
            var group = e.Path == Baseline.Index ? groups.GetValueOrDefault((e.Line, row.Shape)) : null;
            csv.WriteLine(string.Join(",", Cell(e.Section), Cell(row.Shape), Cell(e.Owner),
                Cell(e.Signature), Cell(string.Join(" / ", row.Candidates)), Cell(e.Path),
                e.Line.ToString(System.Globalization.CultureInfo.InvariantCulture), Cell(row.TaskId),
                Cell(group?.Priority ?? "unclassified"), Cell(group?.Category), Cell(group?.Finding), Cell(group?.Action)));
        }
    }

    // Multiset diff: an identical line on a different declaring type is a different contract.
    private static IEnumerable<(Entry Entry, bool New)> TagChanges(List<Entry> current, List<Entry> old)
    {
        var counts = old.CountBy(x => x.Key).ToDictionary();
        foreach (var row in current)
        {
            int remaining = counts.GetValueOrDefault(row.Key);
            if (remaining > 0) counts[row.Key] = remaining - 1;
            yield return (row, remaining == 0);
        }
    }

    internal static List<Row> Build(List<Entry> current, List<Entry> old, WorkItem[] tasks,
        ExceptionDecision[] exceptions, Observation[] observations, bool checksPassed, Surface surface)
    {
        var byContract = tasks.SelectMany(t => t.Contracts.Select(c => (c, t))).ToDictionary(x => x.c, x => x.t);
        var excluded = exceptions.Select(x => x.Contract).ToHashSet();
        var observed = observations.ToDictionary(x => x.Id, x => x.Status);
        var result = new List<Row>();
        foreach (var (entry, added) in TagChanges(current, old))
        {
            var (shape, matches, native) = surface.Match(entry);
            var task = byContract.GetValueOrDefault(entry.Key);
            string status = "unassigned";
            if (excluded.Contains(entry.Key))
                status = "exception";
            else if (task != null)
            {
                var states = task.Observations.Select(id => observed[id]).ToArray();
                status = task.ReviewKind == "scope" && task.Review != null && shape == "unassessed"
                    ? "accepted-scope"
                    : states.Length == 0
                    ? task.ReviewKind == "signature" && task.Review != null && checksPassed && shape == "match"
                        ? "accepted-signature" : "needs-scenario"
                    : states.Contains("failed") || shape is "missing" or "different" ? "failed"
                    : states.Contains("pending") ? "pending"
                    : states.Contains("wpf") ? "wpf"
                    : task.Review != null && checksPassed && shape == "match" ? "accepted" : "both";
            }
            result.Add(new(entry, added ? "added" : "same", shape, matches, native, task?.Id, status));
        }
        foreach (var (entry, removed) in TagChanges(old, current))
            if (removed) result.Add(new(entry, "removed", "unassessed", [], null, null, "removed"));
        return result;
    }

    internal static void Write(string output, Baseline baseline, string mode, List<Row> rows,
        WorkItem[] tasks, ExceptionDecision[] exceptions, List<Check> checks, Observation[] observations)
    {
        static bool Completed(string status) => status is "accepted" or "accepted-signature" or "accepted-scope" or "exception";

        var current = rows.Where(r => r.Delta != "removed").ToList();
        int pending = current.Count(r => !Completed(r.Status));
        var commit = Baseline.Git("rev-parse", "HEAD");
        var dirty = Baseline.Git("status", "--porcelain").Length > 0;
        var changedFiles = baseline.Changes();
        var result = new
        {
            baseline, mode, commit, dirty, generated = DateTimeOffset.UtcNow, pending,
            checks, observations, tasks, exceptions, rows, changedFiles
        };
        string json = JsonSerializer.Serialize(result, Contracts.Json);
        File.WriteAllText(Path.Combine(output, "report.json"), json);
        WriteSignatureGaps(Path.Combine(output, "signature-gaps.csv"), current, baseline.Target);
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PortVerifier.Dashboard.html")!;
        using var reader = new StreamReader(stream);
        var page = reader.ReadToEnd().Replace("<!--REPORT-->", json)
            .Replace("<!--LICENSE-->", System.Net.WebUtility.HtmlEncode(File.ReadAllText("third-party-licenses/Microsoft.UI.Reactor.MIT.txt")));
        File.WriteAllText(Path.Combine(output, "index.html"), page);

        var summary = new StringBuilder();
        summary.AppendLine($"## Avaron · {baseline.Target.Tag} · {mode}");
        summary.AppendLine();
        summary.AppendLine($"Source `{commit[..10]}`{(dirty ? " (working tree)" : "")} · upstream `{baseline.Target.Commit[..10]}`");
        summary.AppendLine();
        summary.AppendLine($"Open entries: **{pending}** / {current.Count}. Exceptions: {exceptions.Length}. Files changed upstream: {changedFiles.Length}.");
        summary.AppendLine();
        summary.AppendLine("| Check | Result |");
        summary.AppendLine("| --- | --- |");
        foreach (var check in checks) summary.AppendLine($"| {check.Name} | {(check.Passed ? "pass" : check.Detail)} |");
        foreach (var check in observations) summary.AppendLine($"| {check.Id} | {check.Status} |");
        summary.AppendLine();
        summary.AppendLine("| Section | Entries | Added | Removed | Signature matches | Accepted | Signature reviewed | Scope reviewed |");
        summary.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var group in rows.GroupBy(r => r.Entry.Section))
            summary.AppendLine($"| {group.Key} | {group.Count(r => r.Delta != "removed")} | {group.Count(r => r.Delta == "added")} | {group.Count(r => r.Delta == "removed")} | {group.Count(r => r.Shape == "match")} | {group.Count(r => r.Status == "accepted")} | {group.Count(r => r.Status == "accepted-signature")} | {group.Count(r => r.Status == "accepted-scope")} |");
        File.WriteAllText(Path.Combine(output, "summary.md"), summary.ToString());
        Console.WriteLine($"{current.Count} entries, {pending} open, {exceptions.Length} exceptions. Report: {output}/index.html");
    }
}
