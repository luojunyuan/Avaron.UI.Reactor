namespace Compatibility;

// A propless parent with two independently stateful children. Keep the actual
// Render calls in the trace so that an extra ancestor pass cannot go unnoticed.
internal sealed class Family : Component
{
    internal static readonly List<string> Log = [];

    public override Element Render()
    {
        var (phase, setPhase) = UseState(0);
        Log.Add($"family:{phase}");
        UseEffect(() => { Log.Add($"commit:{phase}"); }, phase);
        var a = Component<Child, string>("a").WithKey("a");
        var b = Component<Child, string>(phase < 2 ? "b" : "B").WithKey("b");
        var next = Button("Reorder", () => setPhase(phase + 1));
        return phase switch
        {
            0 => VStack(next, a, b),
            1 => VStack(next, b, a),
            2 => VStack(next, b),
            _ => VStack(next, b, a)
        };
    }
}

internal sealed class Child : Component<string>
{
    public override Element Render()
    {
        var (count, update) = UseState(0);
        var name = Props;
        Family.Log.Add($"{name}:{count}");
        UseEffect(() =>
        {
            Family.Log.Add($"mount:{name}");
            return () => Family.Log.Add($"unmount:{name}");
        }, Array.Empty<object>());
        return Button($"{name} {count}", () => update(count + 1));
    }
}
