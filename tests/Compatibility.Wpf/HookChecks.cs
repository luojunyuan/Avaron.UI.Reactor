using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Threading;
using ReactorComponent = Avaron.UI.Reactor.Component;
using WpfButton = System.Windows.Controls.Button;

namespace Compatibility;

/// <summary>
/// Small runtime checks for framework independent hooks. The checks intentionally
/// exercise the public Component surface because that is the compatibility path
/// used by applications; RenderContext receives the same calls through the
/// component-owned hook context.
/// </summary>
internal static class HookChecks
{
    private static readonly string PersistedKey =
        $"compatibility-hook-check-{Environment.ProcessId}";

    internal static async Task RunAsync(ReactorHost host)
    {
        await CheckTypedHooks(host);
        await CheckMemoCells(host);
        await CheckObservableHooks(host);
        await CheckExternalStore(host);
        await CheckPersistedState(host);
    }

    private static async Task CheckTypedHooks(ReactorHost host)
    {
        TypedCase.FactoryCalls = 0;
        host.Mount(new TypedCase());
        if (host.Content is not WpfButton { Content: "0:1:0" } button)
        {
            throw new Exception("Typed hook initial render mismatch.");
        }

        button.RaiseEvent(new System.Windows.RoutedEventArgs(WpfButton.ClickEvent));
        await Settle();
        if (host.Content is not WpfButton { Content: "1:2:0" })
        {
            throw new Exception("Typed UseMemo/UsePrevious hooks did not update.");
        }
    }

    private static async Task CheckMemoCells(ReactorHost host)
    {
        MemoCellsCase.Builds = 0;
        host.Mount(new MemoCellsCase());
        if (MemoCellsCase.Builds != 3)
        {
            throw new Exception($"UseMemoCells first render built {MemoCellsCase.Builds} cells.");
        }

        if (host.Content is not StackPanel { Children: { Count: 4 } children } ||
            children[3] is not WpfButton button)
        {
            throw new Exception("UseMemoCells did not produce the expected cell tree.");
        }

        button.RaiseEvent(new System.Windows.RoutedEventArgs(WpfButton.ClickEvent));
        await Settle();
        if (MemoCellsCase.Builds != 4)
        {
            throw new Exception($"UseMemoCellsByIndex rebuilt {MemoCellsCase.Builds - 3} cells instead of one.");
        }
    }

    private static async Task CheckObservableHooks(ReactorHost host)
    {
        var model = new ObservableModel { Value = "one" };
        host.Mount(new ObservableCase(model));
        if (host.Content is not TextBlock { Text: "one" })
        {
            throw new Exception("UseObservable initial value mismatch.");
        }

        model.Value = "two";
        await Settle();
        if (host.Content is not TextBlock { Text: "two" })
        {
            throw new Exception("UseObservable did not react to PropertyChanged.");
        }

        var tree = new ObservableTreeModel { Child = new ObservableModel { Value = "nested" } };
        host.Mount(new ObservableTreeCase(tree));
        tree.Child!.Value = "changed";
        await Settle();
        if (host.Content is not TextBlock { Text: "changed" })
        {
            throw new Exception("UseObservableTree did not react to nested PropertyChanged.");
        }

        var collection = new ObservableCollection<string> { "a" };
        host.Mount(new CollectionCase(collection));
        collection.Add("b");
        await Settle();
        if (host.Content is not TextBlock { Text: "2" })
        {
            throw new Exception("UseCollection did not react to CollectionChanged.");
        }
    }

    private static async Task CheckExternalStore(ReactorHost host)
    {
        var store = new ExternalStore();
        host.Mount(new ExternalStoreCase(store));
        if (host.Content is not TextBlock { Text: "0" })
        {
            throw new Exception("UseExternalStore initial snapshot mismatch.");
        }

        store.Publish(1);
        await Settle();
        if (host.Content is not TextBlock { Text: "1" })
        {
            throw new Exception("UseExternalStore did not react to a changed snapshot.");
        }

        store.Publish(1);
        await Settle();
        if (host.Content is not TextBlock { Text: "1" })
        {
            throw new Exception("UseExternalStore changed on an equal snapshot.");
        }
    }

    private static async Task CheckPersistedState(ReactorHost host)
    {
        ApplicationPersistedScope.Default.Remove(PersistedKey);
        host.Mount(new PersistedCase());
        if (host.Content is not WpfButton { Content: "0" } button)
        {
            throw new Exception("UsePersisted initial value mismatch.");
        }

        button.RaiseEvent(new System.Windows.RoutedEventArgs(WpfButton.ClickEvent));
        await Settle();
        if (host.Content is not WpfButton { Content: "1" })
        {
            throw new Exception("UsePersisted setter did not update the component.");
        }

        host.Mount(new TextBlockCase());
        host.Mount(new PersistedCase());
        if (host.Content is not WpfButton { Content: "1" })
        {
            throw new Exception("UsePersisted did not restore the value after unmount.");
        }
    }

    private static async Task Settle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    private sealed class TypedCase : ReactorComponent
    {
        internal static int FactoryCalls;

        public override Element Render()
        {
            var (value, setValue) = UseState(0);
            var memo = UseMemo(() => ++FactoryCalls, value);
            var previous = UsePrevious(value);
            var callback = UseCallback(() => setValue(value + 1), value);
            return Button($"{value}:{memo}:{previous}", callback);
        }
    }

    private sealed class MemoCellsCase : ReactorComponent
    {
        internal static int Builds;

        public override Element Render()
        {
            var (_, rerender) = UseReducer(0);
            var cells = UseMemoCellsByIndex(
                new[] { 1, 2, 3 },
                [1],
                (item, index) =>
                {
                    Builds++;
                    return TextBlock($"{item}:{index}");
                });
            return VStack([.. cells, Button("rerender", () => rerender(value => value + 1))]);
        }
    }

    private sealed class ObservableCase(ObservableModel model) : ReactorComponent
    {
        public override Element Render() => TextBlock(UseObservable(model).Value);
    }

    private sealed class ObservableTreeCase(ObservableTreeModel model) : ReactorComponent
    {
        public override Element Render() => TextBlock(UseObservableTree(model).Child!.Value);
    }

    private sealed class CollectionCase(ObservableCollection<string> collection) : ReactorComponent
    {
        public override Element Render() => TextBlock(UseCollection(collection).Count.ToString());
    }

    private sealed class ExternalStoreCase(ExternalStore store) : ReactorComponent
    {
        public override Element Render() => TextBlock(UseExternalStore(store.Subscribe, () => store.Value).ToString());
    }

    private sealed class PersistedCase : ReactorComponent
    {
        public override Element Render()
        {
            var (value, setValue) = UsePersisted(PersistedKey, 0);
            return Button(value.ToString(), () => setValue(value + 1));
        }
    }

    private sealed class TextBlockCase : ReactorComponent
    {
        public override Element Render() => TextBlock("temporary");
    }

    private sealed class ObservableModel : INotifyPropertyChanged
    {
        private string _value = string.Empty;

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value)
                {
                    return;
                }

                _value = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class ObservableTreeModel : INotifyPropertyChanged
    {
        private ObservableModel? _child;

        public ObservableModel? Child
        {
            get => _child;
            set
            {
                if (ReferenceEquals(_child, value))
                {
                    return;
                }

                _child = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Child)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class ExternalStore
    {
        public int Value { get; private set; }
        private event Action? Changed;

        public Action Subscribe(Action listener)
        {
            Changed += listener;
            return () => Changed -= listener;
        }

        public void Publish(int value)
        {
            Value = value;
            Changed?.Invoke();
        }
    }
}
