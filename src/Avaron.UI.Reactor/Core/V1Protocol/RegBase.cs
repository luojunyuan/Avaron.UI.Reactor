using System;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

internal static class RegBase<TBase, TControl, THandler>
    where TBase : Element
    where TControl : FrameworkElement
    where THandler : IElementHandler<TBase, TControl>, new()
{
    // Explicit (empty) static constructor — disables `beforefieldinit` so
    // Init() runs precisely on the first read of Done (the factory touch),
    // not earlier. See Reg<>.cctor for the full rationale.
    static RegBase() { }

    internal static readonly byte Done = Init();

    private static byte Init()
    {
        // STATIC-LAMBDA MANDATE — same rationale as Reg<>.Init.
        ControlRegistry.RegisterForDerivedTypes<TBase, TControl>(static () => new THandler());
        return 1;
    }
}
