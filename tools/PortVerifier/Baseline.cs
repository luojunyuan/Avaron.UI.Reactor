using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PortVerifier;

internal record Pin(string Tag, string Commit, string IndexBlob);
internal record Baseline(string Repository, Pin Previous, Pin Target)
{
    internal const string Submodule = "upstream/Microsoft.UI.Reactor";
    internal const string Index = "skills/reactor.api.txt";

    internal static string Git(params string[] args)
    {
        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        string result = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed. Initialize the submodule and fetch both tags (see README).");
        return result.TrimEnd('\r', '\n');
    }

    internal static string Upstream(params string[] args) => Git(["-C", Submodule, .. args]);

    internal static Pin Resolve(string tag)
    {
        if (!Regex.IsMatch(tag, @"^v[0-9]+\.[0-9]+\.[0-9]+(?:-[a-zA-Z0-9.-]+)?$"))
            throw new InvalidDataException($"Invalid Reactor release tag: {tag}");
        var commit = Upstream("rev-parse", "--verify", $"refs/tags/{tag}^{{commit}}");
        return new Pin(tag, commit, Upstream("rev-parse", $"{commit}:{Index}"));
    }

    internal void Validate()
    {
        if (Repository != Git("config", "-f", ".gitmodules", "--get", $"submodule.{Submodule}.url"))
            throw new InvalidDataException("Upstream URL differs from .gitmodules.");
        if (Resolve(Target.Tag) != Target || Resolve(Previous.Tag) != Previous || Target.Commit == Previous.Commit)
            throw new InvalidDataException("Tag, commit or API blob differs from the approved pair.");
        if (Upstream("rev-parse", "HEAD") != Target.Commit ||
            !Git("ls-files", "--stage", "--", Submodule).StartsWith($"160000 {Target.Commit} 0\t", StringComparison.Ordinal))
            throw new InvalidDataException("The submodule checkout and Git index must both match the locked commit.");
        if (Upstream("status", "--porcelain", "--untracked-files=normal").Length != 0)
            throw new InvalidDataException("Uncommitted files in the reference checkout invalidate the baseline.");
    }

    internal string[] Changes() =>
        Upstream("diff", "--name-status", "--no-renames", Previous.Commit, Target.Commit)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    internal static List<Entry> Read(Pin pin)
    {
        var rows = new List<Entry>();
        var lines = Upstream("show", $"{pin.Commit}:{Index}").ReplaceLineEndings("\n").Split('\n');
        string section = "", owner = "";
        for (var i = 0; i < lines.Length; ++i)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("## "))
            {
                section = line[3..].Split(" (")[0];
                owner = "";
            }
            else if (line.StartsWith("### "))
            {
                owner = line[4..];
                rows.Add(new Entry(section, "", owner, Index, i + 1));
            }
            else if (line.Length != 0 && !line.StartsWith('#'))
            {
                if (section.Length == 0)
                    throw new InvalidDataException($"Unscoped upstream entry at line {i + 1}.");
                rows.Add(new Entry(section, owner, line, Index, i + 1));
            }
        }

        foreach (string file in Upstream("ls-tree", "-r", "--name-only", pin.Commit, "--", "src", "tests", "docs/specs")
                     .Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var area = file switch
            {
                _ when file.StartsWith("docs/specs/") && file.EndsWith(".md") => "Specifications",
                _ when file.StartsWith("src/") && (file.EndsWith(".csproj") || file == "src/vscode-reactor/package.json") => "Projects",
                _ when file.StartsWith("tests/") && file.EndsWith(".csproj") => "Test projects",
                _ => null
            };
            if (area is not null)
                rows.Add(new Entry(area, "", file, file, 1));
        }

        foreach (var required in new[] { "Factories", "Modifiers", "Hooks", "Public types", "Advanced factories",
                     "Advanced public types", "Projects", "Specifications", "Test projects" })
            if (!rows.Any(r => r.Section == required))
                throw new InvalidDataException($"Missing upstream section: {required}.");
        return rows;
    }
}

internal record Entry(string Section, string Owner, string Signature, string Path, int Line)
{
    public string Key => string.Join(" | ", new[] { Section, Owner, Signature }.Where(s => s.Length > 0));
}
