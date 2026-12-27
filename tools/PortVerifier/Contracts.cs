using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PortVerifier;

internal record WorkItem(string Id, string Goal, string Source, string[] Scope,
    string[] Contracts, string[] Observations, string Limits, string? Review = null);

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

    internal static T Read<T>(string file) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json) ?? throw new InvalidDataException(file);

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
            foreach (var key in task.Contracts)
            {
                if (!known.Contains(key) || !assigned.Add(key))
                    throw new InvalidDataException($"Unknown or multiply assigned contract: {key}");
            }
            foreach (var id in task.Observations)
            {
                if (!expected.TryGetValue(id, out var values) || values.Length == 0)
                    throw new InvalidDataException($"Missing expectation: {id}");
                covered.Add(id);
            }
            if (task.Review != null && (task.Observations.Length == 0 ||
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
        string text = File.ReadAllText(Path.Combine("compatibility/decisions", review));
        return text.Contains(commit, StringComparison.Ordinal) && text.Contains(subject, StringComparison.Ordinal);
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
