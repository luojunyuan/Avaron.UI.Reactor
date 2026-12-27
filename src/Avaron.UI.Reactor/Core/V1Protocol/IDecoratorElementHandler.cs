using System.Windows;

namespace Avaron.UI.Reactor.Core.V1Protocol;

public enum V1UnmountDisposition
{
    CollectSelf,

    ContinueDefaultTraversal,

    SkipPool,
}

public interface IDecoratorElementHandler<TElement>
    where TElement : Element
{
    UIElement Mount(MountContext ctx, TElement element);

    UIElement Update(UpdateContext ctx, TElement oldEl, TElement newEl, UIElement control);

    V1UnmountDisposition Unmount(UnmountContext ctx, TElement? element, UIElement control);

    Element? GetSourceTarget(TElement element) => null;
}
