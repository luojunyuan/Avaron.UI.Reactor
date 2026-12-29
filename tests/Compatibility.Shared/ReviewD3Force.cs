using System.Globalization;

namespace Compatibility;

internal static class ReviewD3Force
{
    private static string N(params double[] values) =>
        string.Join(",", values.Select(v => v.ToString("G12", CultureInfo.InvariantCulture)));

    internal static string[] Observe()
    {
        var nodes = new[]
        {
            new ForceNode { Data = "first", Label = "A", X = 2, Y = 3, Vx = 0.5, Vy = -0.5, Fx = 2, Fy = 3 },
            new ForceNode { Data = "second", Label = "B", X = 12, Y = 8, Vx = -0.2, Vy = 0.3 },
            new ForceNode { Data = "third", Label = "C", X = -6, Y = 16 }
        };
        var simulation = new ForceSimulation { Alpha = 0.8, AlphaMin = 0.01, AlphaTarget = 0.05 };
        var results = new List<string> { "initial:" + N(simulation.Alpha, simulation.AlphaMin, simulation.AlphaTarget) };
        bool fluent = ReferenceEquals(simulation, simulation.SetNodes(nodes)
            .SetLinks(new ForceLink[] { new(0, 1, 0.7, 12), new(1, 2, 0.5, 8) })
            .Center(5, 6).CenterStrength(0.2).ChargeStrength(-12).LinkDistance(10)
            .LinkStrength(0.6).VelocityDecay(0.7).CollisionRadius(3).AlphaDecay(0.1));
        results.Add("settings:" + fluent + "/" + simulation.Nodes.Count + "/" + simulation.Links.Count + "/" +
            string.Join(",", simulation.Links.Select(l => l.Source + ":" + l.Target + ":" + N(l.Strength, l.Distance))));
        void Capture(string phase)
        {
            results.Add(phase + ":alpha=" + N(simulation.Alpha));
            foreach (var n in simulation.Nodes)
                results.Add("node:" + n.Index + "/" + n.Data + "/" + n.Label + "/" +
                    N(n.X, n.Y, n.Vx, n.Vy) + "/" + (n.Fx is double x ? N(x) : "-") + "/" +
                    (n.Fy is double y ? N(y) : "-"));
        }
        bool initialized = ReferenceEquals(simulation, simulation.InitializePositions());
        results.Add("initialize:" + initialized);
        Capture("initialized");
        simulation.Tick();
        Capture("tick");
        results.Add("run:" + ReferenceEquals(simulation, simulation.Run(3)));
        Capture("run");
        return results.ToArray();
    }
}
