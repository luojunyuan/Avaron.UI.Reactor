namespace Avaron.UI.Reactor.Core.Internal;

public interface IItemViewSource
{
    int ItemCount { get; }
    Element BuildItemView(int index);
}

public interface IKeyedItemSource : IItemViewSource
{
    string GetKeyAt(int index);
}
