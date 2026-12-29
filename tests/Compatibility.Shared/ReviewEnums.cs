using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PortVerifier;

namespace Compatibility;

// CLR enum behavior is determined by the underlying type, constants, and
// attributes. Exercise the operations as well as recording that metadata.
internal static class ReviewEnums
{
    private sealed record Probe(string State, string[] Observations, string[] Operations);
    private static readonly Lazy<SortedDictionary<string, Probe>> Results = new(Capture);

    private static Probe Exercise(Type type)
    {
        try
        {
            var fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
            var operations = new List<string>();
            var declared = new List<string>();
            foreach (var field in fields)
            {
                var value = field.GetValue(null)!;
                string number = Enum.Format(type, value, "D");
                declared.Add(field.Name + "=" + number);
                string lower = field.Name.ToLowerInvariant();
                bool parsed = Enum.TryParse(type, field.Name, false, out var exact);
                bool insensitive = Enum.TryParse(type, lower, true, out var folded);
                bool numeric = Enum.TryParse(type, number, false, out var fromNumber);
                operations.Add(field.Name + ":" + parsed + "/" + insensitive + "/" + numeric + "/" +
                    Equals(value, exact) + "/" + Equals(value, folded) + "/" + Equals(value, fromNumber) + "/" +
                    Enum.IsDefined(type, value) + "/" +
                    string.Join("/", new[] { "G", "D", "X", "F" }.Select(f => Enum.Format(type, value, f))));
            }
            var all = Enum.GetValues(type).Cast<object>().ToArray();
            operations.Add("names:" + string.Join("/", Enum.GetNames(type)));
            operations.Add("values:" + string.Join("/", all.Select(v => Enum.Format(type, v, "D"))));
            if (all.Length > 0)
            {
                var first = (Enum)all[0];
                foreach (var value in all.Cast<Enum>())
                    operations.Add("has:" + Enum.Format(type, value, "D") + ":" + first.HasFlag(value) + "/" + value.HasFlag(first));
            }
            foreach (ulong bits in new ulong[] { 0, 1, 3, 0x7fffffff, ulong.MaxValue })
            {
                var value = Enum.ToObject(type, bits);
                operations.Add("bits:" + bits.ToString(CultureInfo.InvariantCulture) + ":" + Enum.IsDefined(type, value) + "/" +
                    string.Join("/", new[] { "G", "D", "X", "F" }.Select(f => Enum.Format(type, value, f))));
            }
            operations.Add("invalid:" + Enum.TryParse(type, "__not_an_enum_member__", true, out _));
            if (fields.Length > 1)
            {
                bool combined = Enum.TryParse(type, fields[0].Name + ", " + fields[1].Name, false, out var pair);
                operations.Add("combined:" + combined + "/" + (combined ? Enum.Format(type, pair!, "D") : "-"));
            }
            string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", operations))));
            return new("observed",
            [
                "underlying:" + Enum.GetUnderlyingType(type).FullName,
                "flags:" + type.IsDefined(typeof(FlagsAttribute), false),
                "declared:" + string.Join("/", declared),
                "operations-sha256:" + digest
            ], operations.ToArray());
        }
        catch (Exception ex) { return new("error:" + ex.GetType().Name, [], []); }
    }

    private static SortedDictionary<string, Probe> Capture()
    {
        var result = new SortedDictionary<string, Probe>(StringComparer.Ordinal);
        var assemblies = new[] { typeof(Element).Assembly, typeof(LinearScale).Assembly }.Distinct();
        var groups = assemblies.SelectMany(a => a.GetExportedTypes())
            .Where(t => t.IsEnum && !Surface.ReviewObsolete(t)).GroupBy(t =>
                t.Name + " { " + string.Join(", ", t.GetFields(System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.Static).Select(f => f.Name)) + " }", StringComparer.Ordinal);
        foreach (var group in groups)
            result.Add(group.Key, group.Count() == 1 ? Exercise(group.Single()) : new("ambiguous", [], []));
        return result;
    }

    internal static string[] Observe(string[] signatures)
    {
        var results = Results.Value;
        return signatures.Select(signature => signature + " => " +
            (results.TryGetValue(signature, out var probe)
                ? probe.State + " | " + string.Join(" | ", probe.Observations) : "missing")).ToArray();
    }

    internal static void Write(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(Results.Value, new JsonSerializerOptions { WriteIndented = true }));
}
