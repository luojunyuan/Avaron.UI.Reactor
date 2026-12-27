using System.Windows;

namespace Avaron.UI.Reactor;

internal interface IChildPresenter
{
    void Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children);
}

/// <summary>A descriptor that owns a native WPF control and participates in keyed reconciliation.</summary>
public abstract record WpfElement : Element
{
    internal abstract FrameworkElement Create();
    internal abstract void Patch(FrameworkElement control, Element? previous);
    internal virtual void AfterChildren(FrameworkElement control) { }
    internal virtual void Release(FrameworkElement control) { }
    internal virtual bool OwnsVisualChildren => false;
}
