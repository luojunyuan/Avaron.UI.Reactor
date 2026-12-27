using System;
using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

internal static class Reg<TElement, TControl, THandler>
    where TElement : Element
    where TControl : FrameworkElement
    where THandler : IElementHandler<TElement, TControl>, new()
{
    // Explicit (empty) static constructor — disables the C# compiler's
    // `beforefieldinit` flag and binds initialization to "precise
    // before-first-use" semantics (ECMA-335 §I.8.9.5). Without this, the
    // CLR is free to run Init() at any time before the first read of
    // Done — including during the JIT of an unrelated method that merely
    // references this closed generic — which would weaken the documented
    // "first factory touch triggers registration" guarantee below.
    static Reg() { }

    internal static readonly byte Done = Init();

    private static byte Init()
    {
        // STATIC-LAMBDA MANDATE (spec §6 ¶ "The static keyword on the lambda
        // is mandatory"). Do NOT change this to a capturing lambda. The
        // static keyword guarantees:
        //   1. No closure object is allocated — the delegate is interned in
        //      a hidden static field on this generic type. Spec §9's
        //      per-factory cost claim (one field load + one already-jitted
        //      delegate call) depends on this.
        //   2. The trimmer's static-reference graph from the call site
        //      reaches THandler through exactly one frame (this Init()),
        //      keeping the rooted-iff-reachable property crisp. A
        //      capturing lambda inserts an opaque display-class frame the
        //      analyzer may not see through cleanly.
        ControlRegistry.Register<TElement, TControl>(static () => new THandler());
        return 1;
    }
}
