using System;

namespace Avaron.UI.Reactor.Core.V1Protocol;

internal static class RegDecorator<TElement, THandler>
    where TElement : Element
    where THandler : IDecoratorElementHandler<TElement>, new()
{
    // Explicit (empty) static constructor — disables `beforefieldinit` so
    // Init() runs precisely on the first read of Done (the factory touch),
    // not earlier. See Reg<>.cctor for the full rationale.
    static RegDecorator() { }

    internal static readonly byte Done = Init();

    private static byte Init()
    {
        // STATIC-LAMBDA MANDATE — same rationale as
        // Reg<TElement,TControl,THandler>.Init. No closure object is
        // allocated; the trimmer's static-reference graph from the call
        // site reaches THandler through exactly one frame (this Init),
        // keeping the rooted-iff-reachable property crisp.
        ControlRegistry.RegisterDecorator<TElement>(static () => new THandler());
        return 1;
    }
}
