namespace Avaron.UI.Reactor;

public record FuncElement(Func<RenderContext, Element> RenderFunc)
    : ComponentElement(typeof(InlineRenderer), new InlineProps(RenderFunc, null, AlwaysRender: true))
{
    public new bool Equals(Element? other) => Equals((object?)other);
}

public sealed record MemoElement(Func<RenderContext, Element> RenderFunc, object?[]? Dependencies = null)
    : ComponentElement(typeof(InlineRenderer), new InlineProps(RenderFunc, Dependencies))
{
    public new bool Equals(Element? other) => Equals((object?)other);
}

public sealed record KeyedMemoElement(object MemoKey, Func<Element> Factory)
    : ComponentElement(typeof(InlineRenderer), new InlineProps(_ => Factory(), [MemoKey]))
{
    public new bool Equals(Element? other) => Equals((object?)other);
}

internal sealed record InlineProps(Func<RenderContext, Element> Render, object?[]? Dependencies,
    bool AlwaysRender = false);

internal sealed class InlineRenderer : Component<InlineProps>
{
    public override Element Render() => Props.Render(HookContext);
    protected internal override bool ShouldUpdate(InlineProps? oldProps, InlineProps? newProps) =>
        oldProps is null || newProps is null || oldProps.AlwaysRender || newProps.AlwaysRender ||
        (oldProps.Dependencies, newProps.Dependencies) switch
        {
            (null, null) => false,
            (null, _) or (_, null) => true,
            ({ } oldDeps, { } nextDeps) => !oldDeps.SequenceEqual(nextDeps)
        };
}

public sealed record ErrorBoundaryElement(Element Child, Func<Exception, Element> Fallback) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public override IReadOnlyList<Element> Children => [Child];
    internal override System.Windows.FrameworkElement Create() => new System.Windows.Controls.Border();
    internal override void Patch(System.Windows.FrameworkElement control, Element? previous) => control.ClipToBounds = false;
}

public static partial class Factories
{
    public static FuncElement RenderEachTime(Func<RenderContext, Element> render) => new(render);
    public static MemoElement Memo(Func<RenderContext, Element> render, params object?[] dependencies) =>
        new(render ?? throw new ArgumentNullException(nameof(render)),
            dependencies.Length == 0 ? null : dependencies.ToArray());
    public static KeyedMemoElement Memo<TKey>(TKey key, Func<Element> factory) =>
        new(key ?? throw new ArgumentNullException(nameof(key)), factory ?? throw new ArgumentNullException(nameof(factory)));
    public static ErrorBoundaryElement ErrorBoundary(Element child, Func<Exception, Element> fallback) => new(child, fallback);
    public static ErrorBoundaryElement ErrorBoundary(Element child, Element fallback) => new(child, _ => fallback);
}
