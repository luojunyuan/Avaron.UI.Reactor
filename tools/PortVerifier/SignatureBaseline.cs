using System.IO;
using System.Text.Json;

namespace PortVerifier;

// Line numbers only have meaning inside the exact, pinned reactor.api.txt blob.
// This guards already matched signatures, without granting behavioral acceptance.
internal sealed record SignatureBaseline(string IndexBlob, int[] Lines)
{
    internal static Check CheckMatches(Pin pin, List<Entry> entries, Surface surface, string output)
    {
        var api = entries.Where(e => e.Path == Baseline.Index).ToDictionary(e => e.Line);
        var matches = api.Values.Where(e => surface.Match(e).Shape == "match")
            .Select(e => e.Line).Order().ToArray();
        // Keep the diff local to each 20-line block of the reference file.
        var groups = matches.GroupBy(n => (n - 1) / 20).Select(block => string.Join(", ", block));
        File.WriteAllText(Path.Combine(output, "signature-baseline.next.json"),
            "{\n  \"indexBlob\": " + JsonSerializer.Serialize(pin.IndexBlob) +
            ",\n  \"lines\": [\n    " + string.Join(",\n    ", groups) + "\n  ]\n}\n");

        var previous = Contracts.Read<SignatureBaseline>("compatibility/signature-baseline.json");
        if (previous.IndexBlob != pin.IndexBlob || previous.Lines.Length == 0 ||
            !previous.Lines.SequenceEqual(previous.Lines.Distinct().Order()) ||
            previous.Lines.Any(line => !api.ContainsKey(line)))
            throw new InvalidDataException("Invalid or stale signature baseline. Review the pinned index before updating it.");

        var lost = previous.Lines.Except(matches).ToArray();
        foreach (var line in lost)
            Console.Error.WriteLine($"Lost signature {Baseline.Index}:{line} {api[line].Key}");
        return new Check("Previously matched signatures", lost.Length == 0,
            $"{previous.Lines.Length} protected, {lost.Length} lost");
    }
}
