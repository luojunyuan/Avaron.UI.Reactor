using System.IO;
using System.Text.Json;
using PortVerifier;

const string output = "artifacts/compatibility";
try
{
    string mode = args.FirstOrDefault() ?? "inventory";
    if (mode is not ("inventory" or "wpf" or "full" or "release" or "task" or "compare" or "upgrade"))
        throw new ArgumentException("Expected inventory, task [ID], wpf, full, release, compare <WPF.json> <WinUI.json> or upgrade <tag>.");

    if (mode is "inventory" or "wpf" or "full" or "release")
    {
        Directory.CreateDirectory(output);
        foreach (var file in new[] { "report.json", "index.html", "summary.md", "Wpf.json", "WinUI.json",
            "signature-gaps.csv", "signature-baseline.next.json" })
            File.Delete(Path.Combine(output, file));
    }
    var baseline = Contracts.Read<Baseline>("compatibility/upstream.lock.json");
    baseline.Validate();
    if (mode == "upgrade")
    {
        var proposal = new Baseline(baseline.Repository, baseline.Target, Baseline.Resolve(args.Skip(1).Single()));
        var oldKeys = Baseline.Read(proposal.Previous).Select(x => x.Key).ToList();
        var newKeys = Baseline.Read(proposal.Target).Select(x => x.Key).ToList();
        Directory.CreateDirectory(output);
        File.WriteAllText($"{output}/upgrade.json", JsonSerializer.Serialize(new
        {
            proposal, added = newKeys.Except(oldKeys), removed = oldKeys.Except(newKeys), files = proposal.Changes()
        }, Contracts.Json));
        Console.WriteLine($"Review {output}/upgrade.json. The locked baseline has not changed.");
        return 0;
    }

    var current = Baseline.Read(baseline.Target);
    var tasks = Contracts.Read<WorkItem[]>("compatibility/tasks.json");
    var exceptions = Contracts.Read<ExceptionDecision[]>("compatibility/exceptions.json");
    var expected = Contracts.Read<Dictionary<string, string[]>>("compatibility/expected.json");
    Contracts.Validate(baseline, current, tasks, exceptions, expected);

    if (mode == "task")
    {
        if (args.Length == 1)
        {
            foreach (var item in tasks)
                Console.WriteLine($"{item.Id}  [{(item.Review != null ? "reviewed" : item.Observations.Length == 0 ? "needs scenarios" : "runnable")}]  {item.Goal}");
            return 0;
        }
        var task = tasks.Single(x => x.Id == args[1]);
        Console.WriteLine($"{task.Id} | {baseline.Target.Tag} @ {baseline.Target.Commit}\n{task.Goal}");
        Console.WriteLine($"Reference: {Baseline.Submodule}/{task.Source}");
        Console.WriteLine($"Scope: src/Avaron.UI.Reactor/  {string.Join(", ", task.Scope)}");
        foreach (var key in task.Contracts)
        {
            var entry = current.Single(r => r.Key == key);
            Console.WriteLine($"{entry.Path}:{entry.Line}  {key}");
        }
        foreach (var id in task.Observations)
            Console.WriteLine($"{id}: {JsonSerializer.Serialize(expected[id])}");
        Console.WriteLine(task.Observations.Length == 0 ? "Requires reviewer scenarios before implementation." :
            "Run ./verify.ps1 wpf during implementation, then ./verify.ps1 full. Do not edit acceptance files.");
        Console.WriteLine(task.Limits);
        return 0;
    }

    var runner = new Runner(output);
    Dictionary<string, string[]>? wpf = null, winui = null;
    bool both = mode is "full" or "release" or "compare";
    if (mode == "compare")
    {
        if (args.Length != 3) throw new ArgumentException("compare requires two JSON traces.");
        wpf = Contracts.Read<Dictionary<string, string[]>>(args[1]);
        winui = Contracts.Read<Dictionary<string, string[]>>(args[2]);
        var replay = Contracts.Compare(expected, wpf, winui, true, true);
        PrintFailures(replay);
        if (replay.Any(x => x.Status == "failed")) return 1;
        Console.WriteLine($"Matched {replay.Length} observations (replay only).");
        return 0;
    }

    if (mode != "inventory")
    {
        runner.Regressions();
        wpf = runner.Trace("Wpf");
        if (both) winui = runner.Trace("WinUI");
    }

    var observations = Contracts.Compare(expected, wpf, winui, mode != "inventory", both);
    PrintFailures(observations);
    // Every preview.19 factory, Hook and theme key must stay present, even where
    // a shared behavioral scenario has not been written. This never grants acceptance.
    var surface = new Surface();
    runner.Checks.Add(SignatureBaseline.CheckMatches(baseline.Target, current, surface, output));
    foreach (var section in new[] { "Factories", "Hooks", "Theme tokens", "Reference builders",
        "Advanced factories", "Advanced modifiers", "Advanced hooks" })
    {
        var missing = current.Where(e => e.Section == section && surface.Match(e).Shape != "match").ToList();
        foreach (var entry in missing) Console.Error.WriteLine($"Missing signature: {entry.Key}");
        runner.Checks.Add(new Check($"{section} signatures", missing.Count == 0, $"{missing.Count} missing or changed"));
    }
    var checksPassed = runner.Checks.All(x => x.Passed) && observations.All(x => x.Status != "failed");
    var rows = Report.Build(current, Baseline.Read(baseline.Previous), tasks, exceptions, observations, checksPassed, surface);
    Report.Write(output, baseline, mode, rows, tasks, exceptions, runner.Checks, observations);

    if (mode == "release" && (rows.Any(x => x.Status is not ("accepted" or "removed" or "exception")) ||
        Baseline.Git("status", "--porcelain").Length > 0))
    {
        Console.Error.WriteLine("Release blocked. See open entries in report.json and check for local modifications.");
        return 2;
    }
    return checksPassed && rows.All(r => r.Status != "failed") ? 0 : 1;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static void PrintFailures(IEnumerable<Observation> observations)
{
    foreach (var item in observations.Where(x => x.Status == "failed"))
        Console.Error.WriteLine(JsonSerializer.Serialize(item, Contracts.Json));
}
