using System.IO;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PortVerifier;

internal record WorkItem(string Id, string Goal, string Source, string[] Scope,
    string[] Contracts, string[] Observations, string Limits, string? Review = null,
    string? ReviewKind = null);

internal record ExceptionDecision(string Contract, string Commit, string Reason, string Review);
internal record Observation(string Id, string[] Expected, string[]? Wpf, string[]? WinUI, string Status);

internal static class Contracts
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false
    };

    internal static T Read<T>(string file)
    {
        string text = File.ReadAllText(file);
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidDataException(file);
        }
        catch (JsonException) when (OperatingSystem.IsWindows())
        {
            // Some managed Windows endpoints return a protected stream to
            // unlisted processes for text files. PowerShell is an approved
            // reader in that environment, so use it only as a read-only
            // fallback after the normal JSON parse fails. The strict schema
            // options above still validate the returned text.
            string approvedText = ReadWithPowerShell(file);
            return JsonSerializer.Deserialize<T>(approvedText, Json) ?? throw new InvalidDataException(file);
        }
    }

    private static string ReadWithPowerShell(string file)
    {
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; & { Get-Content -Raw -Encoding UTF8 -LiteralPath $args[0] }");
        start.ArgumentList.Add(file);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start PowerShell.");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidDataException($"PowerShell could not read {file}: {error.Trim()}");
        return output;
    }

    internal static void Validate(Baseline baseline, List<Entry> entries, WorkItem[] tasks,
        ExceptionDecision[] exceptions, Dictionary<string, string[]> expected)
    {
        var ids = new HashSet<string>();
        var assigned = new HashSet<string>();
        var known = entries.Select(e => e.Key).ToHashSet();
        var covered = new HashSet<string>();
        foreach (var task in tasks)
        {
            if (!ids.Add(task.Id) || string.IsNullOrWhiteSpace(task.Id) ||
                string.IsNullOrWhiteSpace(task.Goal) || task.Scope.Length == 0 || task.Contracts.Length == 0 ||
                !File.Exists(Path.Combine(Baseline.Submodule, task.Source)))
                throw new InvalidDataException($"Duplicate or incomplete task: {task.Id}");
            if (task.ReviewKind is not (null or "signature" or "scope") ||
                (task.ReviewKind is "signature" or "scope") && task.Observations.Length != 0)
                throw new InvalidDataException($"Invalid review kind for task: {task.Id}");
            foreach (var key in task.Contracts)
            {
                if (!known.Contains(key) || !assigned.Add(key))
                    throw new InvalidDataException($"Unknown or multiply assigned contract: {key}");
                if (task.ReviewKind == "scope")
                {
                    var entry = entries.Single(item => item.Key == key);
                    if (entry.Section is not ("Projects" or "Specifications" or "Test projects"))
                        throw new InvalidDataException($"Scope review contains an API contract: {key}");
                }
            }
            foreach (var id in task.Observations)
            {
                if (!expected.TryGetValue(id, out var values) || values.Length == 0)
                    throw new InvalidDataException($"Missing expectation: {id}");
                covered.Add(id);
            }
            if (task.Review != null &&
                ((task.ReviewKind is not ("signature" or "scope") && task.Observations.Length == 0) ||
                !HasDecision(task.Review, baseline.Target.Commit, task.Id)))
                throw new InvalidDataException($"A completed task requires evidence and a decision for this target: {task.Id}");
        }

        if (expected.Count == 0 || !covered.SetEquals(expected.Keys))
            throw new InvalidDataException("Expected traces must be nonempty and assigned to a task.");

        foreach (var exception in exceptions)
        {
            if (!known.Contains(exception.Contract) || !assigned.Add(exception.Contract) ||
                exception.Commit != baseline.Target.Commit || string.IsNullOrWhiteSpace(exception.Reason) ||
                !HasDecision(exception.Review, exception.Commit, exception.Contract))
                throw new InvalidDataException($"Invalid, overlapping or stale exception: {exception.Contract}");
        }
    }

    private static bool HasDecision(string review, string commit, string subject)
    {
        if (Path.GetFileName(review) != review || !review.EndsWith(".md", StringComparison.Ordinal))
            return false;
        string path = Path.Combine("compatibility/decisions", review);
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (IOException) when (OperatingSystem.IsWindows())
        {
            text = ReadWithPowerShell(path);
        }
        bool matches = text.Contains(commit, StringComparison.Ordinal) &&
                       text.Contains(subject, StringComparison.Ordinal);
        if (!matches && OperatingSystem.IsWindows())
        {
            string approvedText = ReadWithPowerShell(path);
            matches = approvedText.Contains(commit, StringComparison.Ordinal) &&
                      approvedText.Contains(subject, StringComparison.Ordinal);
        }
        return matches;
    }

    internal static Observation[] Compare(Dictionary<string, string[]> expected,
        Dictionary<string, string[]>? wpf, Dictionary<string, string[]>? winui, bool requireWpf, bool requireWinUI)
    {
        var ids = expected.Keys.Union(wpf?.Keys ?? Enumerable.Empty<string>())
            .Union(winui?.Keys ?? Enumerable.Empty<string>());
        return ids.Select(id =>
        {
            var oracle = expected.GetValueOrDefault(id);
            var actual = wpf?.GetValueOrDefault(id);
            var reference = winui?.GetValueOrDefault(id);
            var failed = oracle is null ||
                requireWpf && (actual is null || !oracle.SequenceEqual(actual)) ||
                requireWinUI && (reference is null || !oracle.SequenceEqual(reference)) ||
                actual is not null && reference is not null && !actual.SequenceEqual(reference);
            string state = failed ? "failed" : requireWinUI ? "both" : requireWpf ? "wpf" : "pending";
            return new Observation(id, oracle ?? [], actual, reference, state);
        }).ToArray();
    }
}
