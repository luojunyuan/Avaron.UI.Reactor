using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Avaron.UI.Reactor.Localization;

namespace Avaron.UI.Reactor;

/// <summary>State for an asynchronous auto-suggest search.</summary>
public enum SearchState
{
    Idle,
    Loading,
    Results,
    Empty,
    Error,
}

/// <summary>
/// A type-safe auto-suggest descriptor. WPF uses an editable ComboBox while
/// preserving the preview.19 selected-value and asynchronous search contract.
/// </summary>
public sealed record AutoSuggestElement<T>(
    T? Selected,
    Action<T?>? OnSelected = null,
    Func<string, CancellationToken, Task<IReadOnlyList<T>>>? Search = null,
    Func<T, string>? DisplayText = null,
    string? PlaceholderText = null) : WpfControlElement<ComboBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    /// <summary>Debounce delay in milliseconds before triggering a search.</summary>
    public int DebounceMs { get; init; } = 300;

    /// <summary>Custom template for rendering suggestion items.</summary>
    public Func<T, Element>? Template { get; init; }

    /// <summary>Suggestions supplied by the caller when no search is running.</summary>
    public IReadOnlyList<T> Suggestions { get; init; } = [];

    /// <summary>Error message used by hosts that expose an error state.</summary>
    public string ErrorMessage { get; init; } =
        ReactorStrings.Get(ReactorStringKeys.AutoSuggestError);

    /// <summary>Message used by hosts that expose an empty state.</summary>
    public string EmptyMessage { get; init; } =
        ReactorStrings.Get(ReactorStringKeys.AutoSuggestEmpty);

    public override IReadOnlyList<Element> Children => Suggestions.Select(item =>
        Template?.Invoke(item) ??
        new TextBlockElement(DisplayText?.Invoke(item) ??
            (item is null ? string.Empty : item.ToString() ?? string.Empty))).ToArray();

    // Search results are owned by the ComboBox runtime. The reconciler must not
    // replace those native items with the descriptor's initial Children list
    // after an asynchronous result arrives.
    internal override bool OwnsVisualChildren => true;

    private protected override void AttachEvents(ComboBox control, WpfControlState state)
    {
        var runtime = new AutoSuggestRuntime<T>(control);
        RuntimeStore.Add(control, runtime);

        SelectionChangedEventHandler selectionChanged = (_, _) =>
        {
            if (state.IsPatching || runtime.SuppressEvents ||
                state.Current is not AutoSuggestElement<T> element)
            {
                return;
            }

            if (control.SelectedItem is T selected)
            {
                element.OnSelected?.Invoke(selected);
            }
            else if (default(T) is null)
            {
                // The preview.19 callback is nullable for reference-type
                // values, so clearing a user selection reports null as well.
                element.OnSelected?.Invoke(default);
            }
        };
        control.SelectionChanged += selectionChanged;
        state.AddDetach(() => control.SelectionChanged -= selectionChanged);

        TextChangedEventHandler textChanged = (_, _) =>
        {
            if (state.IsPatching || runtime.SuppressEvents ||
                state.Current is not AutoSuggestElement<T>)
            {
                return;
            }

            runtime.Search(control.Text);
        };
        control.AddHandler(TextBoxBase.TextChangedEvent, textChanged);
        state.AddDetach(() => control.RemoveHandler(TextBoxBase.TextChangedEvent, textChanged));

        state.AddDetach(() =>
        {
            runtime.Dispose();
            RuntimeStore.Remove(control);
        });
    }

    private protected override void PatchControl(ComboBox control, Element? previous, WpfControlState state)
    {
        var old = previous as AutoSuggestElement<T>;
        Set(control.IsEditable, true, value => control.IsEditable = value);
        ApplyHintAndHeader(control, PlaceholderText, old?.PlaceholderText, null, null);

        if (!RuntimeStore.TryGetValue(control, out var runtime))
        {
            throw new InvalidOperationException("The AutoSuggest ComboBox runtime was not attached.");
        }

        if (runtime is not AutoSuggestRuntime<T> typedRuntime)
        {
            throw new InvalidOperationException("The AutoSuggest ComboBox runtime has a different value type.");
        }

        typedRuntime.Update(this);
    }

    private static readonly ConditionalWeakTable<ComboBox, AutoSuggestRuntimeBase> RuntimeStore = new();

    private abstract class AutoSuggestRuntimeBase : IDisposable
    {
        public abstract bool SuppressEvents { get; }
        public abstract void Dispose();
    }

    private sealed class AutoSuggestRuntime<TValue>(ComboBox control) : AutoSuggestRuntimeBase
    {
        private readonly ComboBox _control = control;
        private AutoSuggestElement<TValue>? _element;
        private SearchManager<TValue>? _manager;
        private Func<string, CancellationToken, Task<IReadOnlyList<TValue>>>? _search;
        private int _debounceMs;
        private bool _disposed;
        private bool _suppress;

        public override bool SuppressEvents => _suppress;

        public void Update(AutoSuggestElement<TValue> element)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var managerChanged = !Equals(_search, element.Search) || _debounceMs != element.DebounceMs;
            _element = element;

            if (managerChanged)
            {
                ReplaceManager(element.Search, element.DebounceMs);
            }

            ApplyCurrentItems();
        }

        public void Search(string query)
        {
            if (_disposed || _manager is null)
            {
                return;
            }

            _manager.Search(query);
            // Debouncing intentionally leaves the manager in its previous
            // state. Clear old results as soon as the user starts a new query
            // so stale suggestions cannot be selected during the delay.
            ApplyCurrentItems(clearWhileDebouncing: !string.IsNullOrEmpty(query));
        }

        private void ReplaceManager(
            Func<string, CancellationToken, Task<IReadOnlyList<TValue>>>? search,
            int debounceMs)
        {
            if (_manager is not null)
            {
                _manager.StateChanged -= OnStateChanged;
                _manager.Dispose();
                _manager = null;
            }

            _search = search;
            _debounceMs = debounceMs;
            if (search is not null)
            {
                _manager = new SearchManager<TValue>(search, debounceMs);
                _manager.StateChanged += OnStateChanged;
            }
        }

        private void OnStateChanged()
        {
            if (_disposed)
            {
                return;
            }

            if (!_control.Dispatcher.CheckAccess())
            {
                if (!_control.Dispatcher.HasShutdownStarted && !_control.Dispatcher.HasShutdownFinished)
                {
                    _ = _control.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind,
                        new Action(OnStateChanged));
                }

                return;
            }

            ApplyCurrentItems();
        }

        private void ApplyCurrentItems(bool clearWhileDebouncing = false)
        {
            if (_disposed || _element is not { } element)
            {
                return;
            }

            IReadOnlyList<TValue> values;
            if (clearWhileDebouncing && _manager is not null)
            {
                values = Array.Empty<TValue>();
            }
            else if (_manager is null || _manager.State == SearchState.Idle)
            {
                values = element.Suggestions;
            }
            else if (clearWhileDebouncing || _manager.State is SearchState.Loading or SearchState.Empty or SearchState.Error)
            {
                values = Array.Empty<TValue>();
            }
            else
            {
                values = _manager.Results;
            }

            ApplyItems(values, element);
        }

        private void ApplyItems(IReadOnlyList<TValue> values, AutoSuggestElement<TValue> element)
        {
            _suppress = true;
            try
            {
                _control.Items.Clear();
                foreach (var value in values)
                {
                    _control.Items.Add(value);
                }

                // Keep a controlled selection visible even when a fresh query
                // does not contain it yet.
                if (element.Selected is not null &&
                    !values.Any(value => EqualityComparer<TValue>.Default.Equals(value, element.Selected)))
                {
                    _control.Items.Insert(0, element.Selected);
                }

                SetItemTemplate(element);
                if (element.Selected is null)
                {
                    _control.SelectedItem = null;
                }
                else
                {
                    _control.SelectedItem = element.Selected;
                    if (element.DisplayText is not null)
                    {
                        _control.Text = element.DisplayText(element.Selected);
                    }
                }

                if (_manager?.State == SearchState.Results && _control.Items.Count > 0 &&
                    !string.IsNullOrEmpty(_control.Text))
                {
                    _control.IsDropDownOpen = true;
                }
                else if (_manager?.State is SearchState.Empty or SearchState.Error)
                {
                    _control.IsDropDownOpen = false;
                }
            }
            finally
            {
                _suppress = false;
            }
        }

        private void SetItemTemplate(AutoSuggestElement<TValue> element)
        {
            if (element.Template is null && element.DisplayText is null)
            {
                _control.ClearValue(ItemsControl.ItemTemplateProperty);
                return;
            }

            var factory = new FrameworkElementFactory(typeof(ContentControl));
            factory.SetBinding(ContentControl.ContentProperty, new Binding
            {
                Path = new PropertyPath("."),
                Converter = new SuggestionVisualConverter<TValue>(element.Template, element.DisplayText),
            });
            var template = new DataTemplate { VisualTree = factory };
            _control.ItemTemplate = template;
        }

        public override void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_manager is not null)
            {
                _manager.StateChanged -= OnStateChanged;
                _manager.Dispose();
                _manager = null;
            }
        }
    }

    private sealed class SuggestionVisualConverter<TValue>(
        Func<TValue, Element>? template,
        Func<TValue, string>? displayText) : IValueConverter
    {
        private readonly Func<TValue, Element>? _template = template;
        private readonly Func<TValue, string>? _displayText = displayText;

        public object? Convert(object value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not TValue typed)
            {
                return null;
            }

            if (_template?.Invoke(typed) is WpfElement element)
            {
                try
                {
                    var visual = element.Create();
                    element.Patch(visual, null);
                    return visual;
                }
                catch
                {
                    // Unsupported composite elements still get a useful text
                    // representation in WPF's item template.
                }
            }

            return new TextBlock
            {
                Text = _displayText?.Invoke(typed) ?? typed?.ToString() ?? string.Empty,
            };
        }

        public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

/// <summary>DSL factory for <see cref="AutoSuggestElement{T}"/>.</summary>
public static class AutoSuggestDsl
{
    public static AutoSuggestElement<T> AutoSuggest<T>(
        T? selected,
        Action<T?>? onSelected = null,
        Func<string, CancellationToken, Task<IReadOnlyList<T>>>? search = null,
        Func<T, string>? displayText = null,
        string? placeholderText = null,
        int debounceMs = 300,
        Func<T, Element>? template = null) =>
        new(selected, onSelected, search, displayText, placeholderText)
        {
            DebounceMs = debounceMs,
            Template = template,
        };
}

public static partial class ElementExtensions
{
    public static AutoSuggestElement<T> PlaceholderText<T>(this AutoSuggestElement<T> element, string text) =>
        element with { PlaceholderText = text };
}
