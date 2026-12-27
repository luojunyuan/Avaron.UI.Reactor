using System;

namespace Avaron.UI.Reactor.Core.V1Protocol;

internal static class RegBaseDecorator<TBase, THandler>
    where TBase : Element
    where THandler : IDecoratorElementHandler<TBase>, new()
{
    // Explicit (empty) static constructor — disables `beforefieldinit` so
    // Init() runs precisely on the first read of Done (the factory touch),
    // not earlier. See Reg<>.cctor for the full rationale.
    static RegBaseDecorator() { }

    internal static readonly byte Done = Init();

    private static byte Init()
    {
        // STATIC-LAMBDA MANDATE — same rationale as RegDecorator<>.Init.
        ControlRegistry.RegisterDecoratorForDerivedTypes<TBase>(static () => new THandler());
        return 1;
    }
}
