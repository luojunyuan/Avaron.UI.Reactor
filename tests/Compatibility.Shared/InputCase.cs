namespace Compatibility;

// Linked, unmodified, into both executables. All platform dependencies live in IDriver.
internal sealed class InputCase : Component
{
    internal static readonly List<string> Events = [];
    internal static readonly List<string> Effects = [];

    public override Element Render()
    {
        var (step, advance) = UseState(0);
        Family.Log.Add($"root:{step}");
        UseEffect(() =>
        {
            Effects.Add($"start-{step}");
            Family.Log.Add($"root-commit:{step}");
            return () => Effects.Add($"stop-{step}");
        }, step);

        var value = step switch
        {
            0 => Optional<string>.Of("initial"),
            1 => Optional<string>.Of(""),
            2 => Optional<string>.Unset,
            _ => Optional<string>.Of("final")
        };

        return VStack(
            TextBox(onChanged: text => Events.Add($"a{step}={text}")),
            TextBox(value: value, onChanged: text => Events.Add($"b{step}={text}")),
            Button(label: "Next", onClick: () => advance(step + 1)),
            Component<Family>(),
            SharedControls.Build(step),
            Component<SharedNavigation>(),
            SharedFitParent.Build(step));
    }
}
