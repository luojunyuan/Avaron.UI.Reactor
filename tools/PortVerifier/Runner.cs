using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace PortVerifier;

internal sealed record Check(string Name, bool Passed, string Detail);

internal sealed class Runner(string output)
{
    internal List<Check> Checks { get; } = [];

    private bool Run(string name, TimeSpan timeout, params string[] args)
    {
        Console.WriteLine($"--- {name}");
        var info = new ProcessStartInfo("dotnet") { UseShellExecute = false };
        foreach (var arg in args)
            info.ArgumentList.Add(arg);
        using var process = Process.Start(info)!;
        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            Checks.Add(new(name, false, $"Timeout after {timeout}"));
            return false;
        }
        bool success = process.ExitCode == 0;
        Checks.Add(new(name, success, $"Exit {process.ExitCode}"));
        return success;
    }

    internal void Regressions()
    {
        foreach (string project in new[] { "Core", "Generators", "Analyzers", "Gallery", "Wpf" })
            Run(project, TimeSpan.FromMinutes(2), "run", "--no-build", "--project", $"tests/Avaron.UI.Reactor.{project}.Tests");
    }

    internal Dictionary<string, string[]>? Trace(string platform)
    {
        string path = Path.GetFullPath(Path.Combine(output, platform + ".json"));
        File.Delete(path);
        string arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "ARM64" : "x64";
        string project = $"tests/Compatibility.{platform}";
        var properties = platform == "WinUI" ? new[] { $"-p:Platform={arch}" } : Array.Empty<string>();
        if (platform == "WinUI" && !Run("WinUI build", TimeSpan.FromMinutes(12), "build", project, "-v:q", properties[0]))
            return null;
        string[] args = ["run", "--no-build", "--project", project, .. properties, "--", path];
        if (!Run(platform + " trace", TimeSpan.FromSeconds(60), args))
            return null;
        if (!File.Exists(path))
        {
            Checks.Add(new(platform, false, "No trace was written"));
            return null;
        }
        return Contracts.Read<Dictionary<string, string[]>>(path);
    }
}
