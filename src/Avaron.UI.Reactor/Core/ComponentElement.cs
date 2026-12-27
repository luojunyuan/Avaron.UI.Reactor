namespace Avaron.UI.Reactor;

/// <summary>An element boundary for a class component.</summary>
public record ComponentElement(Type ComponentType, object? Props = null) : Element
{
    internal Func<Component>? ComponentFactory { get; init; }

    internal Component CreateInstance() =>
        ComponentFactory is not null
            ? ComponentFactory()
            : (Component?)Activator.CreateInstance(ComponentType)
                ?? throw new InvalidOperationException(
                    $"Component type '{ComponentType.FullName}' could not be constructed.");
}

/// <summary>A component element whose props remain strongly typed for callers.</summary>
public record ComponentElement<TProps>(Type ComponentType, TProps Props)
    : ComponentElement(ComponentType, Props)
{
    public new TProps Props
    {
        get => (TProps)base.Props!;
        init => base.Props = value;
    }
}
