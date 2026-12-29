using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor;

// The WPF port does not have WinUI's descriptor generator. These small
// descriptors keep one event subscription per native control and let the
// reconciler replace the immutable record while the control stays mounted.
internal sealed class WpfControlState
{
    private readonly List<Action> _detach = [];

    internal object? Current { get; set; }
    internal bool IsPatching { get; set; }

    internal void AddDetach(Action action) => _detach.Add(action);

    internal void Detach()
    {
        foreach (var action in _detach)
        {
            action();
        }

        _detach.Clear();
        Current = null;
    }
}

internal static class WpfControlStateStore
{
    private static readonly ConditionalWeakTable<FrameworkElement, WpfControlState> States = new();

    internal static WpfControlState Attach(FrameworkElement control) =>
        States.GetValue(control, static _ => new WpfControlState());

    internal static WpfControlState Get(FrameworkElement control) =>
        States.GetValue(control, static _ => new WpfControlState());

    internal static void Remove(FrameworkElement control) => States.Remove(control);
}

public abstract record WpfControlElement<TControl> : WpfElement
    where TControl : FrameworkElement, new()
{
    internal sealed override FrameworkElement Create()
    {
        var control = new TControl();
        var state = WpfControlStateStore.Attach(control);
        AttachEvents(control, state);
        return control;
    }

    internal sealed override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is not TControl typed)
        {
            throw new InvalidOperationException(
                $"WPF element '{GetType().Name}' was mounted on '{control.GetType().Name}'.");
        }

        var state = WpfControlStateStore.Get(control);
        state.Current = this;
        state.IsPatching = true;
        try
        {
            PatchControl(typed, previous, state);
        }
        finally
        {
            state.IsPatching = false;
        }
    }

    internal sealed override void Release(FrameworkElement control)
    {
        if (control is not TControl)
        {
            return;
        }

        var state = WpfControlStateStore.Get(control);
        state.Detach();
        WpfControlStateStore.Remove(control);
    }

    private protected abstract void AttachEvents(TControl control, WpfControlState state);

    private protected abstract void PatchControl(TControl control, Element? previous, WpfControlState state);

    protected static void Set<T>(T current, T next, Action<T> setter)
    {
        if (!EqualityComparer<T>.Default.Equals(current, next))
        {
            setter(next);
        }
    }

    protected static void ApplyHintAndHeader(
        FrameworkElement control,
        string? hint,
        string? previousHint,
        string? header,
        string? previousHeader)
    {
        if (!StringComparer.Ordinal.Equals(hint, previousHint))
        {
            if (hint is null)
            {
                control.ClearValue(FrameworkElement.ToolTipProperty);
                control.ClearValue(AutomationProperties.HelpTextProperty);
            }
            else
            {
                control.ToolTip = hint;
                AutomationProperties.SetHelpText(control, hint);
            }
        }

        if (!StringComparer.Ordinal.Equals(header, previousHeader))
        {
            if (header is null)
            {
                control.ClearValue(AutomationProperties.NameProperty);
            }
            else
            {
                AutomationProperties.SetName(control, header);
            }
        }
    }

    protected static IReadOnlyList<Element> StringItems(string[] items) =>
        items.Select(static item => (Element)new TextBlockElement(item)).ToArray();

    protected static DateTime? ToDateTime(DateTimeOffset? value) => value?.DateTime;

    protected static DateTimeOffset? ToDateTimeOffset(DateTime? value) =>
        value is { } date ? new DateTimeOffset(date) : null;
}

/// <summary>WPF ComboBox equivalent of WinUI's ComboBoxElement.</summary>
public sealed record ComboBoxElement(
    string[] Items,
    Optional<int> SelectedIndex = default,
    Action<int>? OnSelectedIndexChanged = null) : WpfControlElement<ComboBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? PlaceholderText { get; init; }
    public string? Header { get; init; }
    public bool IsEditable { get; init; }
    public Element[]? ItemElements { get; init; }
    public double MaxDropDownHeight { get; init; } = double.NaN;
    public string? Description { get; init; }
    public Action? OnDropDownOpened { get; init; }
    public Action? OnDropDownClosed { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ItemElements is { } custom ? custom : StringItems(Items);

    private protected override void AttachEvents(ComboBox control, WpfControlState state)
    {
        SelectionChangedEventHandler selectionChanged = (_, _) =>
        {
            if (!state.IsPatching && state.Current is ComboBoxElement element)
            {
                element.OnSelectedIndexChanged?.Invoke(control.SelectedIndex);
            }
        };
        control.SelectionChanged += selectionChanged;
        state.AddDetach(() => control.SelectionChanged -= selectionChanged);

        EventHandler dropDownOpened = (_, _) =>
        {
            if (!state.IsPatching && state.Current is ComboBoxElement element)
            {
                element.OnDropDownOpened?.Invoke();
            }
        };
        control.DropDownOpened += dropDownOpened;
        state.AddDetach(() => control.DropDownOpened -= dropDownOpened);

        EventHandler dropDownClosed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is ComboBoxElement element)
            {
                element.OnDropDownClosed?.Invoke();
            }
        };
        control.DropDownClosed += dropDownClosed;
        state.AddDetach(() => control.DropDownClosed -= dropDownClosed);
    }

    private protected override void PatchControl(ComboBox control, Element? previous, WpfControlState state)
    {
        var old = previous as ComboBoxElement;
        Set(control.IsEditable, IsEditable, value => control.IsEditable = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (!double.IsNaN(MaxDropDownHeight))
        {
            Set(control.MaxDropDownHeight, MaxDropDownHeight, value => control.MaxDropDownHeight = value);
        }
        else if (old is not null && !double.IsNaN(old.MaxDropDownHeight))
        {
            control.ClearValue(ComboBox.MaxDropDownHeightProperty);
        }

        var hint = Description ?? PlaceholderText;
        var oldHint = old is null ? null : old.Description ?? old.PlaceholderText;
        ApplyHintAndHeader(control, hint, oldHint, Header, old?.Header);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var combo = (ComboBox)control;
        if (SelectedIndex.HasValue)
        {
            var state = WpfControlStateStore.Get(combo);
            state.IsPatching = true;
            try
            {
                Set(combo.SelectedIndex, SelectedIndex.Value, value => combo.SelectedIndex = value);
            }
            finally
            {
                state.IsPatching = false;
            }
        }
    }
}

/// <summary>WPF ListBox equivalent of WinUI's ListBoxElement.</summary>
public sealed record ListBoxElement(string[] Items) : WpfControlElement<ListBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Optional<int> SelectedIndex { get; init; }
    public Action<int>? OnSelectedIndexChanged { get; init; }
    public Action<IReadOnlyList<int>>? OnSelectionChanged { get; init; }
    public Element[]? ItemElements { get; init; }
    public SelectionMode SelectionMode { get; init; } = SelectionMode.Single;
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ItemElements is { } custom ? custom : StringItems(Items);

    private protected override void AttachEvents(ListBox control, WpfControlState state)
    {
        SelectionChangedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not ListBoxElement element)
            {
                return;
            }

            element.OnSelectedIndexChanged?.Invoke(control.SelectedIndex);
            if (element.OnSelectionChanged is { } callback)
            {
                callback(control.SelectedItems.Cast<object>()
                    .Select(item => control.Items.IndexOf(item))
                    .Where(index => index >= 0)
                    .ToArray());
            }
        };
        control.SelectionChanged += changed;
        state.AddDetach(() => control.SelectionChanged -= changed);
    }

    private protected override void PatchControl(ListBox control, Element? previous, WpfControlState state)
    {
        var old = previous as ListBoxElement;
        Set(control.SelectionMode, SelectionMode, value => control.SelectionMode = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (SelectedIndex.HasValue && old?.SelectedIndex != SelectedIndex)
        {
            // Item children are synchronized after Patch; the selected index is
            // assigned in AfterChildren once the item controls exist.
        }
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var list = (ListBox)control;
        if (!SelectedIndex.HasValue)
        {
            return;
        }

        var state = WpfControlStateStore.Get(list);
        state.IsPatching = true;
        try
        {
            Set(list.SelectedIndex, SelectedIndex.Value, value => list.SelectedIndex = value);
        }
        finally
        {
            state.IsPatching = false;
        }
    }
}

/// <summary>WPF RadioButton equivalent of WinUI's RadioButtonElement.</summary>
public sealed record RadioButtonElement(
    string Label,
    Optional<bool> IsChecked = default,
    Action<bool>? OnIsCheckedChanged = null,
    string? GroupName = null) : WpfControlElement<System.Windows.Controls.RadioButton>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Element? ContentElement { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ContentElement is { } content ? [content] : Array.Empty<Element>();

    private protected override void AttachEvents(System.Windows.Controls.RadioButton control, WpfControlState state)
    {
        RoutedEventHandler changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is RadioButtonElement element)
            {
                element.OnIsCheckedChanged?.Invoke(control.IsChecked == true);
            }
        };
        control.Checked += changed;
        control.Unchecked += changed;
        state.AddDetach(() => control.Checked -= changed);
        state.AddDetach(() => control.Unchecked -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.RadioButton control, Element? previous, WpfControlState state)
    {
        var old = previous as RadioButtonElement;
        Set(control.Content as string, Label, value => control.Content = value);
        Set(control.GroupName, GroupName ?? string.Empty, value => control.GroupName = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (IsChecked.HasValue)
        {
            Set(control.IsChecked, (bool?)IsChecked.Value, value => control.IsChecked = value);
        }

        // ContentElement is assigned by the reconciler after children are
        // mounted. If it is removed, restore the text label in AfterChildren.
        _ = old;
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var radio = (System.Windows.Controls.RadioButton)control;
        if (ContentElement is null && !StringComparer.Ordinal.Equals(radio.Content as string, Label))
        {
            radio.Content = Label;
        }
    }
}

/// <summary>A collection of mutually exclusive WPF radio-style items.</summary>
public sealed record RadioButtonsElement(
    string[] Items,
    Optional<int> SelectedIndex = default,
    Action<int>? OnSelectedIndexChanged = null) : WpfControlElement<ListBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? Header { get; init; }
    public Element[]? ItemElements { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ItemElements is { } custom ? custom : StringItems(Items);

    private protected override void AttachEvents(ListBox control, WpfControlState state)
    {
        SelectionChangedEventHandler changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is RadioButtonsElement element)
            {
                element.OnSelectedIndexChanged?.Invoke(control.SelectedIndex);
            }
        };
        control.SelectionChanged += changed;
        state.AddDetach(() => control.SelectionChanged -= changed);
    }

    private protected override void PatchControl(ListBox control, Element? previous, WpfControlState state)
    {
        var old = previous as RadioButtonsElement;
        Set(control.SelectionMode, SelectionMode.Single, value => control.SelectionMode = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        ApplyHintAndHeader(control, null, null, Header, old?.Header);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var list = (ListBox)control;
        if (!SelectedIndex.HasValue)
        {
            return;
        }

        var state = WpfControlStateStore.Get(list);
        state.IsPatching = true;
        try
        {
            Set(list.SelectedIndex, SelectedIndex.Value, value => list.SelectedIndex = value);
        }
        finally
        {
            state.IsPatching = false;
        }
    }
}

/// <summary>WPF PasswordBox equivalent of WinUI's PasswordBoxElement.</summary>
public sealed record PasswordBoxElement(
    Optional<string> Password = default,
    Action<string>? OnPasswordChanged = null,
    string? PlaceholderText = null) : WpfControlElement<System.Windows.Controls.PasswordBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public int MaxLength { get; init; }
    public string? Header { get; init; }
    public PasswordRevealMode PasswordRevealMode { get; init; } = PasswordRevealMode.Peek;
    public string? PasswordChar { get; init; }
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(System.Windows.Controls.PasswordBox control, WpfControlState state)
    {
        RoutedEventHandler changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is PasswordBoxElement element)
            {
                element.OnPasswordChanged?.Invoke(control.Password);
            }
        };
        control.PasswordChanged += changed;
        state.AddDetach(() => control.PasswordChanged -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.PasswordBox control, Element? previous, WpfControlState state)
    {
        var old = previous as PasswordBoxElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (MaxLength >= 0)
        {
            Set(control.MaxLength, MaxLength, value => control.MaxLength = value);
        }

        var passwordChar = PasswordChar is { Length: 1 } value ? value[0] : '\u25CF';
        Set(control.PasswordChar, passwordChar, value => control.PasswordChar = value);

        if (Password.HasValue)
        {
            var password = Password.GetValueOrDefault() ?? string.Empty;
            if (!StringComparer.Ordinal.Equals(control.Password, password))
            {
                control.Password = password;
            }
        }

        ApplyHintAndHeader(control, PlaceholderText, old?.PlaceholderText, Header, old?.Header);
    }
}

/// <summary>Validation policy used by the WPF NumberBox text adapter.</summary>
public enum NumberBoxValidationMode
{
    InvalidInputOverwritten,
    Disabled,
}

/// <summary>Spin-button placement metadata retained by the WPF NumberBox adapter.</summary>
public enum NumberBoxSpinButtonPlacementMode
{
    Hidden,
    Compact,
    Inline,
}

/// <summary>
/// NumberBox adapter. WPF has no native NumberBox; this descriptor keeps a
/// native TextBox body and reports valid numeric edits through OnValueChanged.
/// </summary>
public sealed record NumberBoxElement(
    Optional<double> Value = default,
    Action<double>? OnValueChanged = null,
    string? Header = null) : WpfControlElement<TextBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public INumberFormatter2? NumberFormatter { get; init; }
    public double Minimum { get; init; } = double.MinValue;
    public double Maximum { get; init; } = double.MaxValue;
    public string? PlaceholderText { get; init; }
    public NumberBoxSpinButtonPlacementMode SpinButtonPlacement { get; init; }
    public double SmallChange { get; init; } = 1;
    public double LargeChange { get; init; } = 10;
    public bool AcceptsExpression { get; init; }
    public NumberBoxValidationMode ValidationMode { get; init; } = NumberBoxValidationMode.InvalidInputOverwritten;
    public string? Description { get; init; }
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(TextBox control, WpfControlState state)
    {
        TextChangedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not NumberBoxElement element ||
                element.OnValueChanged is null)
            {
                return;
            }

            if (TryParse(control.Text, out var value) &&
                value >= element.Minimum && value <= element.Maximum)
            {
                element.OnValueChanged(value);
            }
        };
        control.TextChanged += changed;
        state.AddDetach(() => control.TextChanged -= changed);
    }

    private protected override void PatchControl(TextBox control, Element? previous, WpfControlState state)
    {
        var old = previous as NumberBoxElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (Value.HasValue)
        {
            var value = Value.Value;
            var text = NumberFormatter?.Format(value) ?? value.ToString(CultureInfo.CurrentCulture);
            if (!StringComparer.Ordinal.Equals(control.Text, text))
            {
                control.Text = text;
            }
        }

        ApplyHintAndHeader(control, Description ?? PlaceholderText,
            old is null ? null : old.Description ?? old.PlaceholderText,
            Header, old?.Header);
    }

    private static bool TryParse(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}

/// <summary>WPF DatePicker equivalent of WinUI's DatePickerElement.</summary>
public sealed record DatePickerElement(
    Optional<DateTimeOffset> Date = default,
    Action<DateTimeOffset>? OnDateChanged = null) : WpfControlElement<System.Windows.Controls.DatePicker>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? Header { get; init; }
    public DateTimeOffset? MinYear { get; init; }
    public DateTimeOffset? MaxYear { get; init; }
    public bool DayVisible { get; init; } = true;
    public bool MonthVisible { get; init; } = true;
    public bool YearVisible { get; init; } = true;
    public string? DayFormat { get; init; }
    public string? MonthFormat { get; init; }
    public string? YearFormat { get; init; }
    public Orientation Orientation { get; init; } = Orientation.Horizontal;
    // DatePicker exposes these calendar controls in WinUI.  WPF has the
    // corresponding IsTodayHighlighted and IsDropDownOpen properties on the
    // DatePicker itself; IsGroupLabelVisible is retained as descriptor state
    // for source compatibility because WPF has no equivalent visual.
    public bool IsTodayHighlighted { get; init; } = true;
    public bool IsCalendarOpen { get; init; }
    public bool IsGroupLabelVisible { get; init; } = true;
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(System.Windows.Controls.DatePicker control, WpfControlState state)
    {
        EventHandler<SelectionChangedEventArgs> changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is DatePickerElement element &&
                ToDateTimeOffset(control.SelectedDate) is { } date)
            {
                element.OnDateChanged?.Invoke(date);
            }
        };
        control.SelectedDateChanged += changed;
        state.AddDetach(() => control.SelectedDateChanged -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.DatePicker control, Element? previous, WpfControlState state)
    {
        var old = previous as DatePickerElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        Set(control.IsTodayHighlighted, IsTodayHighlighted, value => control.IsTodayHighlighted = value);
        Set(control.IsDropDownOpen, IsCalendarOpen, value => control.IsDropDownOpen = value);
        if (MinYear is { } min)
            Set(control.DisplayDateStart, (DateTime?)min.DateTime, value => control.DisplayDateStart = value);
        else if (old?.MinYear is not null)
            control.ClearValue(System.Windows.Controls.DatePicker.DisplayDateStartProperty);
        if (MaxYear is { } max)
            Set(control.DisplayDateEnd, (DateTime?)max.DateTime, value => control.DisplayDateEnd = value);
        else if (old?.MaxYear is not null)
            control.ClearValue(System.Windows.Controls.DatePicker.DisplayDateEndProperty);

        if (Date.HasValue)
        {
            var date = Date.Value.DateTime;
            Set(control.SelectedDate, date, value => control.SelectedDate = value);
        }

        ApplyHintAndHeader(control, null, null, Header, old?.Header);
    }
}

/// <summary>WPF Calendar adapter with an optional controlled selected date.</summary>
public sealed record CalendarElement(
    Optional<DateTimeOffset?> Date = default,
    Action<DateTimeOffset?>? OnDateChanged = null) : WpfControlElement<System.Windows.Controls.Calendar>
{
    public DateTimeOffset? MinDate { get; init; }
    public DateTimeOffset? MaxDate { get; init; }
    public bool IsTodayHighlighted { get; init; } = true;
    public CalendarSelectionMode SelectionMode { get; init; } = CalendarSelectionMode.SingleDate;
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(System.Windows.Controls.Calendar control, WpfControlState state)
    {
        EventHandler<SelectionChangedEventArgs> changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is CalendarElement element)
            {
                element.OnDateChanged?.Invoke(ToDateTimeOffset(control.SelectedDate));
            }
        };
        control.SelectedDatesChanged += changed;
        state.AddDetach(() => control.SelectedDatesChanged -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.Calendar control, Element? previous, WpfControlState state)
    {
        var old = previous as CalendarElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        Set(control.IsTodayHighlighted, IsTodayHighlighted, value => control.IsTodayHighlighted = value);
        Set(control.SelectionMode, SelectionMode, value => control.SelectionMode = value);
        if (MinDate is { } min)
            Set(control.DisplayDateStart, (DateTime?)min.DateTime, value => control.DisplayDateStart = value);
        else if (old?.MinDate is not null)
            control.ClearValue(System.Windows.Controls.Calendar.DisplayDateStartProperty);
        if (MaxDate is { } max)
            Set(control.DisplayDateEnd, (DateTime?)max.DateTime, value => control.DisplayDateEnd = value);
        else if (old?.MaxDate is not null)
            control.ClearValue(System.Windows.Controls.Calendar.DisplayDateEndProperty);

        if (Date.HasValue)
        {
            var date = Date.Value;
            Set(control.SelectedDate, date?.DateTime, value => control.SelectedDate = value);
        }
    }
}

/// <summary>WPF CalendarDatePicker adapter (WPF uses DatePicker as its native body).</summary>
public sealed record CalendarDatePickerElement(
    Optional<DateTimeOffset?> Date = default,
    Action<DateTimeOffset?>? OnDateChanged = null) : WpfControlElement<System.Windows.Controls.DatePicker>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? PlaceholderText { get; init; }
    public string? Header { get; init; }
    public DateTimeOffset? MinDate { get; init; }
    public DateTimeOffset? MaxDate { get; init; }
    public string? DateFormat { get; init; }
    public bool IsTodayHighlighted { get; init; } = true;
    public bool IsCalendarOpen { get; init; }
    public bool IsGroupLabelVisible { get; init; } = true;
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(System.Windows.Controls.DatePicker control, WpfControlState state)
    {
        EventHandler<SelectionChangedEventArgs> changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is CalendarDatePickerElement element)
            {
                element.OnDateChanged?.Invoke(ToDateTimeOffset(control.SelectedDate));
            }
        };
        control.SelectedDateChanged += changed;
        state.AddDetach(() => control.SelectedDateChanged -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.DatePicker control, Element? previous, WpfControlState state)
    {
        var old = previous as CalendarDatePickerElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (MinDate is { } min)
            Set(control.DisplayDateStart, (DateTime?)min.DateTime, value => control.DisplayDateStart = value);
        else if (old?.MinDate is not null)
            control.ClearValue(System.Windows.Controls.DatePicker.DisplayDateStartProperty);
        if (MaxDate is { } max)
            Set(control.DisplayDateEnd, (DateTime?)max.DateTime, value => control.DisplayDateEnd = value);
        else if (old?.MaxDate is not null)
            control.ClearValue(System.Windows.Controls.DatePicker.DisplayDateEndProperty);
        if (Date.HasValue)
        {
            var date = Date.Value?.DateTime;
            Set(control.SelectedDate, date, value => control.SelectedDate = value);
        }

        // WPF DatePicker has no direct WinUI DateFormat or group-label
        // property. Its popup can still be controlled through IsDropDownOpen,
        // and the placeholder remains native tooltip/help text.
        Set(control.IsTodayHighlighted, IsTodayHighlighted,
            value => control.IsTodayHighlighted = value);
        Set(control.IsDropDownOpen, IsCalendarOpen, value => control.IsDropDownOpen = value);
        ApplyHintAndHeader(control, PlaceholderText, old?.PlaceholderText, Header, old?.Header);
    }
}

/// <summary>WPF Expander equivalent of WinUI's ExpanderElement.</summary>
public sealed record ExpanderElement(
    string Header,
    Element Content,
    Optional<bool> IsExpanded = default,
    Action<bool>? OnIsExpandedChanged = null) : WpfControlElement<Expander>, IChildPresenter
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public new TransitionCollection? ContentTransitions
    {
        get => base.ContentTransitions;
        init => base.ContentTransitions = value;
    }
    public ExpandDirection ExpandDirection { get; init; } = ExpandDirection.Down;
    public bool IsEnabled { get; init; } = true;
    /// <summary>Custom Element content assigned to the native Expander header.</summary>
    public Element? HeaderContent { get; init; }

    // Kept as a source-compatible alias for the original WPF adapter name.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public Element? HeaderElement
    {
        get => HeaderContent;
        init => HeaderContent = value;
    }

    public override IReadOnlyList<Element> Children => HeaderContent is { } header ? [header, Content] : [Content];

    private protected override void AttachEvents(Expander control, WpfControlState state)
    {
        RoutedEventHandler changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is ExpanderElement element)
            {
                element.OnIsExpandedChanged?.Invoke(control.IsExpanded);
            }
        };
        control.Expanded += changed;
        control.Collapsed += changed;
        state.AddDetach(() => control.Expanded -= changed);
        state.AddDetach(() => control.Collapsed -= changed);
    }

    private protected override void PatchControl(Expander control, Element? previous, WpfControlState state)
    {
        if (HeaderContent is null)
            Set(control.Header as string, Header, value => control.Header = value);
        Set(control.ExpandDirection, ExpandDirection, value => control.ExpandDirection = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (IsExpanded.HasValue)
        {
            Set(control.IsExpanded, IsExpanded.Value, value => control.IsExpanded = value);
        }
    }

    void IChildPresenter.Present(FrameworkElement control, IReadOnlyList<FrameworkElement> children)
    {
        var expander = (Expander)control;
        if (HeaderContent is { } && children.Count > 0)
            expander.Header = children[0];
        var contentIndex = HeaderContent is null ? 0 : 1;
        if (children.Count > contentIndex)
            expander.Content = children[contentIndex];
    }
}

/// <summary>WPF RepeatButton equivalent of WinUI's RepeatButtonElement.</summary>
public sealed record RepeatButtonElement(string Label, Action? OnClick = null) : WpfControlElement<System.Windows.Controls.Primitives.RepeatButton>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Command? Command { get; init; }
    public int Delay { get; init; } = 250;
    public int Interval { get; init; } = 50;
    public Element? ContentElement { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ContentElement is { } content ? [content] : Array.Empty<Element>();

    private protected override void AttachEvents(System.Windows.Controls.Primitives.RepeatButton control, WpfControlState state)
    {
        RoutedEventHandler clicked = (_, _) =>
        {
            if (!state.IsPatching && state.Current is RepeatButtonElement element)
            {
                if (element.Command is { } command)
                    Factories.InvokeCommand(command);
                else
                    element.OnClick?.Invoke();
            }
        };
        control.Click += clicked;
        state.AddDetach(() => control.Click -= clicked);
    }

    private protected override void PatchControl(System.Windows.Controls.Primitives.RepeatButton control, Element? previous, WpfControlState state)
    {
        Set(control.Delay, Delay, value => control.Delay = Math.Max(0, value));
        Set(control.Interval, Interval, value => control.Interval = Math.Max(0, value));
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var repeat = (System.Windows.Controls.Primitives.RepeatButton)control;
        if (ContentElement is null && !StringComparer.Ordinal.Equals(repeat.Content as string, Label))
        {
            repeat.Content = Label;
        }
    }
}

/// <summary>WPF ToggleButton equivalent of WinUI's ToggleButtonElement.</summary>
public sealed record ToggleButtonElement(
    string Label,
    bool IsChecked = false,
    Action<bool>? OnIsCheckedChanged = null) : WpfControlElement<System.Windows.Controls.Primitives.ToggleButton>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Command? Command { get; init; }
    public bool IsThreeState { get; init; }
    public bool? CheckedState { get; init; }
    public Action<bool?>? OnCheckedStateChanged { get; init; }
    public Element? ContentElement { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ContentElement is { } content ? [content] : Array.Empty<Element>();

    private protected override void AttachEvents(System.Windows.Controls.Primitives.ToggleButton control, WpfControlState state)
    {
        RoutedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not ToggleButtonElement element)
            {
                return;
            }

            if (element.Command is { } command)
                Factories.InvokeCommand(command);
            else
            {
                element.OnIsCheckedChanged?.Invoke(control.IsChecked ?? false);
                element.OnCheckedStateChanged?.Invoke(control.IsChecked);
            }
        };
        control.Checked += changed;
        control.Unchecked += changed;
        control.Indeterminate += changed;
        state.AddDetach(() => control.Checked -= changed);
        state.AddDetach(() => control.Unchecked -= changed);
        state.AddDetach(() => control.Indeterminate -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.Primitives.ToggleButton control, Element? previous, WpfControlState state)
    {
        Set(control.IsThreeState, IsThreeState, value => control.IsThreeState = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        var next = IsThreeState ? CheckedState : IsChecked;
        Set(control.IsChecked, next, value => control.IsChecked = value);
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var toggle = (System.Windows.Controls.Primitives.ToggleButton)control;
        if (ContentElement is null && !StringComparer.Ordinal.Equals(toggle.Content as string, Label))
        {
            toggle.Content = Label;
        }
    }
}

/// <summary>WPF approximation of WinUI ToggleSwitch using a native ToggleButton body.</summary>
public sealed record ToggleSwitchElement(
    Optional<bool> IsOn = default,
    Action<bool>? OnIsOnChanged = null,
    string? OnContent = null,
    string? OffContent = null) : WpfControlElement<System.Windows.Controls.Primitives.ToggleButton>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? Header { get; init; }
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(System.Windows.Controls.Primitives.ToggleButton control, WpfControlState state)
    {
        RoutedEventHandler changed = (_, _) =>
        {
            if (!state.IsPatching && state.Current is ToggleSwitchElement element)
            {
                var isOn = control.IsChecked == true;
                control.Content = isOn ? element.OnContent : element.OffContent;
                element.OnIsOnChanged?.Invoke(isOn);
            }
        };
        control.Checked += changed;
        control.Unchecked += changed;
        state.AddDetach(() => control.Checked -= changed);
        state.AddDetach(() => control.Unchecked -= changed);
    }

    private protected override void PatchControl(System.Windows.Controls.Primitives.ToggleButton control, Element? previous, WpfControlState state)
    {
        var old = previous as ToggleSwitchElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (IsOn.HasValue)
        {
            Set(control.IsChecked, (bool?)IsOn.Value, value => control.IsChecked = value);
        }

        control.Content = control.IsChecked == true ? OnContent : OffContent;
        ApplyHintAndHeader(control, null, null, Header, old?.Header);
    }
}

/// <summary>
/// WPF approximation of WinUI's AutoSuggestBox. WPF has no equivalent
/// control, so an editable ComboBox supplies the text box and suggestion list.
/// </summary>
public sealed record AutoSuggestBoxElement(
    Optional<string> Text = default,
    Action<string>? OnTextChanged = null,
    Action<string>? OnQuerySubmitted = null,
    Action<string>? OnSuggestionChosen = null) : WpfControlElement<ComboBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string[] Suggestions { get; init; } = [];
    public string? PlaceholderText { get; init; }
    public string? Header { get; init; }
    public IconData? QueryIcon { get; init; }
    public bool IsSuggestionListOpen { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children => StringItems(Suggestions);

    private protected override void AttachEvents(ComboBox control, WpfControlState state)
    {
        KeyEventHandler textChanged = (_, _) =>
        {
            if (!state.IsPatching && state.Current is AutoSuggestBoxElement element)
            {
                element.OnTextChanged?.Invoke(control.Text);
            }
        };
        control.KeyUp += textChanged;
        state.AddDetach(() => control.KeyUp -= textChanged);

        SelectionChangedEventHandler suggestionChosen = (_, _) =>
        {
            if (!state.IsPatching && state.Current is AutoSuggestBoxElement element &&
                control.SelectedItem is not null)
            {
                var suggestion = control.SelectedItem switch
                {
                    TextBlock textBlock => textBlock.Text,
                    ContentControl { Content: string text } => text,
                    _ => control.Text,
                };
                element.OnSuggestionChosen?.Invoke(suggestion);
            }
        };
        control.SelectionChanged += suggestionChosen;
        state.AddDetach(() => control.SelectionChanged -= suggestionChosen);

        KeyEventHandler querySubmitted = (_, args) =>
        {
            if (!state.IsPatching && args.Key == System.Windows.Input.Key.Enter &&
                state.Current is AutoSuggestBoxElement element)
            {
                element.OnQuerySubmitted?.Invoke(control.Text);
            }
        };
        control.KeyDown += querySubmitted;
        state.AddDetach(() => control.KeyDown -= querySubmitted);
    }

    private protected override void PatchControl(ComboBox control, Element? previous, WpfControlState state)
    {
        var old = previous as AutoSuggestBoxElement;
        Set(control.IsEditable, true, value => control.IsEditable = value);
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        Set(control.IsDropDownOpen, IsSuggestionListOpen,
            value => control.IsDropDownOpen = value);
        if (Text.HasValue)
        {
            var text = Text.GetValueOrDefault() ?? string.Empty;
            Set(control.Text, text, value => control.Text = value);
        }

        ApplyHintAndHeader(control, PlaceholderText, old?.PlaceholderText, Header, old?.Header);
    }
}

/// <summary>
/// WPF time input adapter. WPF has no native TimePicker, so this descriptor
/// uses a TextBox and accepts the current culture's standard TimeSpan syntax.
/// </summary>
public sealed record TimePickerElement(
    Optional<TimeSpan> Time = default,
    Action<TimeSpan>? OnTimeChanged = null) : WpfControlElement<TextBox>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? Header { get; init; }
    public int MinuteIncrement { get; init; } = 1;
    public int ClockIdentifier { get; init; } = 12;
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(TextBox control, WpfControlState state)
    {
        TextChangedEventHandler changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not TimePickerElement element ||
                !TimeSpan.TryParse(control.Text, CultureInfo.CurrentCulture, out var value))
            {
                return;
            }

            element.OnTimeChanged?.Invoke(value);
        };
        control.TextChanged += changed;
        state.AddDetach(() => control.TextChanged -= changed);
    }

    private protected override void PatchControl(TextBox control, Element? previous, WpfControlState state)
    {
        var old = previous as TimePickerElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (Time.HasValue)
        {
            var text = Time.Value.ToString(@"hh\:mm", CultureInfo.CurrentCulture);
            Set(control.Text, text, value => control.Text = value);
        }

        ApplyHintAndHeader(control, null, null, Header, old?.Header);
    }
}

/// <summary>Selection mode used by the CalendarView adapter.</summary>
public enum CalendarViewSelectionMode
{
    Single,
    Multiple,
}

/// <summary>Initial display mode used by the CalendarView adapter.</summary>
public enum CalendarViewDisplayMode
{
    Month,
    Year,
    Decade,
}

/// <summary>
/// CalendarView adapter. WPF Calendar supplies the native calendar surface;
/// WinUI-only display and language properties remain descriptor metadata.
/// </summary>
public sealed record CalendarViewElement() : WpfControlElement<System.Windows.Controls.Calendar>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public CalendarViewSelectionMode SelectionMode { get; init; } = CalendarViewSelectionMode.Single;
    public bool IsGroupLabelVisible { get; init; } = true;
    public bool IsOutOfScopeEnabled { get; init; } = true;
    public string? CalendarIdentifier { get; init; }
    public string? Language { get; init; }
    public DateTimeOffset? MinDate { get; init; }
    public DateTimeOffset? MaxDate { get; init; }
    public DayOfWeek? FirstDayOfWeek { get; init; }
    public int NumberOfWeeksInView { get; init; } = 6;
    public CalendarViewDisplayMode DisplayMode { get; init; } = CalendarViewDisplayMode.Month;
    public IReadOnlyList<DateTimeOffset>? SelectedDates { get; init; }
    public Action<IReadOnlyList<DateTimeOffset>>? OnSelectedDatesChanged { get; init; }
    public bool IsEnabled { get; init; } = true;

    private protected override void AttachEvents(System.Windows.Controls.Calendar control, WpfControlState state)
    {
        EventHandler<SelectionChangedEventArgs> changed = (_, _) =>
        {
            if (state.IsPatching || state.Current is not CalendarViewElement element)
            {
                return;
            }

            element.OnSelectedDatesChanged?.Invoke(control.SelectedDates
                .Cast<DateTime>()
                .Select(static date => new DateTimeOffset(date))
                .ToArray());
        };
        control.SelectedDatesChanged += changed;
        state.AddDetach(() => control.SelectedDatesChanged -= changed);
    }

    private protected override void PatchControl(
        System.Windows.Controls.Calendar control,
        Element? previous,
        WpfControlState state)
    {
        var old = previous as CalendarViewElement;
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        var selectionMode = SelectionMode == CalendarViewSelectionMode.Multiple
            ? CalendarSelectionMode.MultipleRange
            : CalendarSelectionMode.SingleDate;
        Set(control.SelectionMode, selectionMode, value => control.SelectionMode = value);
        Set(control.DisplayMode, DisplayMode switch
        {
            CalendarViewDisplayMode.Year => CalendarMode.Year,
            CalendarViewDisplayMode.Decade => CalendarMode.Decade,
            _ => CalendarMode.Month,
        }, value => control.DisplayMode = value);
        if (MinDate is { } min)
            Set(control.DisplayDateStart, (DateTime?)min.DateTime,
                value => control.DisplayDateStart = value);
        else if (old?.MinDate is not null)
            control.ClearValue(System.Windows.Controls.Calendar.DisplayDateStartProperty);
        if (MaxDate is { } max)
            Set(control.DisplayDateEnd, (DateTime?)max.DateTime,
                value => control.DisplayDateEnd = value);
        else if (old?.MaxDate is not null)
            control.ClearValue(System.Windows.Controls.Calendar.DisplayDateEndProperty);
        if (FirstDayOfWeek is { } first)
            Set(control.FirstDayOfWeek, first, value => control.FirstDayOfWeek = value);
        else if (old?.FirstDayOfWeek is not null)
            control.ClearValue(System.Windows.Controls.Calendar.FirstDayOfWeekProperty);
        if (SelectedDates is { } dates)
        {
            control.SelectedDates.Clear();
            foreach (var date in dates)
            {
                control.SelectedDates.Add(date.DateTime);
            }
        }
    }
}

/// <summary>WPF Button approximation of WinUI's HyperlinkButton.</summary>
public sealed record HyperlinkButtonElement(
    string Content,
    Uri? NavigateUri = null,
    Action? OnClick = null) : WpfControlElement<Button>
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Command? Command { get; init; }
    public Element? ContentElement { get; init; }
    public bool IsEnabled { get; init; } = true;

    public override IReadOnlyList<Element> Children =>
        ContentElement is { } content ? [content] : Array.Empty<Element>();

    private protected override void AttachEvents(Button control, WpfControlState state)
    {
        RoutedEventHandler clicked = (_, _) =>
        {
            if (!state.IsPatching && state.Current is HyperlinkButtonElement element)
            {
                if (element.Command is { } command)
                    Factories.InvokeCommand(command);
                else
                    element.OnClick?.Invoke();
            }
        };
        control.Click += clicked;
        state.AddDetach(() => control.Click -= clicked);
    }

    private protected override void PatchControl(Button control, Element? previous, WpfControlState state)
    {
        Set(control.IsEnabled, IsEnabled, value => control.IsEnabled = value);
        if (ContentElement is null)
        {
            Set(control.Content as string, Content, value => control.Content = value);
        }
    }

    internal override void AfterChildren(FrameworkElement control)
    {
        var button = (Button)control;
        if (ContentElement is null && !StringComparer.Ordinal.Equals(button.Content as string, Content))
        {
            button.Content = Content;
        }
    }
}

public static partial class Factories
{
    public static HyperlinkButtonElement HyperlinkButton(
        string content,
        Uri? navigateUri = null,
        Action? onClick = null) =>
        new(content, navigateUri, onClick);

    public static HyperlinkButtonElement HyperlinkButton(
        Element content,
        Uri? navigateUri = null,
        Action? onClick = null) =>
        new(string.Empty, navigateUri, onClick) { ContentElement = content };

    public static RepeatButtonElement RepeatButton(string label, Action? onClick = null) => new(label, onClick);

    public static RepeatButtonElement RepeatButton(Element content, Action? onClick = null) =>
        new(string.Empty, onClick) { ContentElement = content };

    public static ToggleButtonElement ToggleButton(
        string label,
        bool isChecked = false,
        Action<bool>? onIsCheckedChanged = null) =>
        new(label, isChecked, onIsCheckedChanged);

    public static ToggleButtonElement ToggleButton(
        Element content,
        bool isChecked = false,
        Action<bool>? onIsCheckedChanged = null) =>
        new(string.Empty, isChecked, onIsCheckedChanged) { ContentElement = content };

    public static ToggleButtonElement ThreeStateToggleButton(
        string label,
        bool? checkedState = null,
        Action<bool?>? onCheckedStateChanged = null) =>
        new(label, checkedState == true)
        {
            IsThreeState = true,
            CheckedState = checkedState,
            OnCheckedStateChanged = onCheckedStateChanged,
        };

    public static ToggleButtonElement ThreeStateToggleButton(
        Element content,
        bool? checkedState = null,
        Action<bool?>? onCheckedStateChanged = null) =>
        new(string.Empty, checkedState == true)
        {
            ContentElement = content,
            IsThreeState = true,
            CheckedState = checkedState,
            OnCheckedStateChanged = onCheckedStateChanged,
        };

    public static PasswordBoxElement PasswordBox(
        Optional<string> password = default,
        Action<string>? onPasswordChanged = null,
        string? placeholderText = null) =>
        new(password, onPasswordChanged, placeholderText);

    public static NumberBoxElement NumberBox(
        Optional<double> value = default,
        Action<double>? onValueChanged = null,
        string? header = null) =>
        new(value, onValueChanged, header);

    public static RadioButtonElement RadioButton(
        string label,
        Optional<bool> isChecked = default,
        Action<bool>? onIsCheckedChanged = null,
        string? groupName = null) =>
        new(label, isChecked, onIsCheckedChanged, groupName);

    public static RadioButtonElement RadioButton(
        Element content,
        Optional<bool> isChecked = default,
        Action<bool>? onIsCheckedChanged = null,
        string? groupName = null) =>
        new(string.Empty, isChecked, onIsCheckedChanged, groupName) { ContentElement = content };

    public static RadioButtonsElement RadioButtons(
        string[] items,
        Optional<int> selectedIndex = default,
        Action<int>? onSelectedIndexChanged = null) =>
        new(items, selectedIndex, onSelectedIndexChanged);

    public static ListBoxElement ListBox(
        string[] items,
        Optional<int> selectedIndex = default,
        Action<int>? onSelectedIndexChanged = null) =>
        new(items)
        {
            SelectedIndex = selectedIndex,
            OnSelectedIndexChanged = onSelectedIndexChanged,
        };

    public static ComboBoxElement ComboBox(
        string[] items,
        Optional<int> selectedIndex = default,
        Action<int>? onSelectedIndexChanged = null) =>
        new(items, selectedIndex, onSelectedIndexChanged);

    public static ComboBoxElement ComboBox(
        Element[] itemElements,
        Optional<int> selectedIndex,
        Action<int>? onSelectedIndexChanged) =>
        new([], selectedIndex, onSelectedIndexChanged) { ItemElements = itemElements };

    public static ToggleSwitchElement ToggleSwitch(
        Optional<bool> isOn = default,
        Action<bool>? onIsOnChanged = null,
        string? onContent = null,
        string? offContent = null,
        string? header = null) =>
        new(isOn, onIsOnChanged, onContent, offContent) { Header = header };

    public static DatePickerElement DatePicker(
        Optional<DateTimeOffset> date = default,
        Action<DateTimeOffset>? onDateChanged = null) =>
        new(date, onDateChanged);

    public static CalendarElement Calendar(
        Optional<DateTimeOffset?> date = default,
        Action<DateTimeOffset?>? onDateChanged = null) =>
        new(date, onDateChanged);

    public static CalendarDatePickerElement CalendarDatePicker(
        Optional<DateTimeOffset?> date = default,
        Action<DateTimeOffset?>? onDateChanged = null) =>
        new(date, onDateChanged);

    public static AutoSuggestBoxElement AutoSuggestBox(
        Optional<string> text = default,
        Action<string>? onTextChanged = null,
        Action<string>? onQuerySubmitted = null) =>
        new(text, onTextChanged, onQuerySubmitted);

    public static TimePickerElement TimePicker(
        Optional<TimeSpan> time = default,
        Action<TimeSpan>? onTimeChanged = null) =>
        new(time, onTimeChanged);

    public static CalendarViewElement CalendarView() => new();

    public static ExpanderElement Expander(
        string header,
        Element content,
        Optional<bool> isExpanded = default,
        Action<bool>? onIsExpandedChanged = null) =>
        new(header, content, isExpanded, onIsExpandedChanged);
}

public static partial class ElementExtensions
{
    public static HyperlinkButtonElement Click(this HyperlinkButtonElement element, Action? handler) =>
        element with { OnClick = handler };

    public static HyperlinkButtonElement NavigateUri(this HyperlinkButtonElement element, Uri uri) =>
        element with { NavigateUri = uri };

    public static HyperlinkButtonElement IsEnabled(this HyperlinkButtonElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static HyperlinkButtonElement Set(this HyperlinkButtonElement element, Action<Button> configure) =>
        element.ConfigureNative(control => configure((Button)control));

    public static AutoSuggestBoxElement TextChanged(this AutoSuggestBoxElement element, Action<string>? handler) =>
        element with { OnTextChanged = handler };

    public static AutoSuggestBoxElement QuerySubmitted(this AutoSuggestBoxElement element, Action<string>? handler) =>
        element with { OnQuerySubmitted = handler };

    public static AutoSuggestBoxElement SuggestionChosen(this AutoSuggestBoxElement element, Action<string>? handler) =>
        element with { OnSuggestionChosen = handler };

    public static AutoSuggestBoxElement PlaceholderText(this AutoSuggestBoxElement element, string text) =>
        element with { PlaceholderText = text };

    public static AutoSuggestBoxElement Header(this AutoSuggestBoxElement element, string header) =>
        element with { Header = header };

    public static AutoSuggestBoxElement IsSuggestionListOpen(this AutoSuggestBoxElement element, bool open = true) =>
        element with { IsSuggestionListOpen = open };

    public static AutoSuggestBoxElement IsEnabled(this AutoSuggestBoxElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static AutoSuggestBoxElement Set(this AutoSuggestBoxElement element, Action<ComboBox> configure) =>
        element.ConfigureNative(control => configure((ComboBox)control));

    public static TimePickerElement TimeChanged(this TimePickerElement element, Action<TimeSpan>? handler) =>
        element with { OnTimeChanged = handler };

    public static TimePickerElement Header(this TimePickerElement element, string header) =>
        element with { Header = header };

    public static TimePickerElement IsEnabled(this TimePickerElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static TimePickerElement Set(this TimePickerElement element, Action<TextBox> configure) =>
        element.ConfigureNative(control => configure((TextBox)control));

    public static CalendarViewElement SelectedDatesChanged(
        this CalendarViewElement element,
        Action<IReadOnlyList<DateTimeOffset>>? handler) =>
        element with { OnSelectedDatesChanged = handler };

    public static CalendarViewElement SelectedDates(
        this CalendarViewElement element,
        IReadOnlyList<DateTimeOffset>? dates) =>
        element with { SelectedDates = dates };

    public static CalendarViewElement MinDate(this CalendarViewElement element, DateTimeOffset date) =>
        element with { MinDate = date };

    public static CalendarViewElement MaxDate(this CalendarViewElement element, DateTimeOffset date) =>
        element with { MaxDate = date };

    public static CalendarViewElement FirstDayOfWeek(this CalendarViewElement element, DayOfWeek day) =>
        element with { FirstDayOfWeek = day };

    public static CalendarViewElement NumberOfWeeksInView(this CalendarViewElement element, int weeks) =>
        element with { NumberOfWeeksInView = weeks };

    public static CalendarViewElement DisplayMode(this CalendarViewElement element, CalendarViewDisplayMode mode) =>
        element with { DisplayMode = mode };

    public static CalendarViewElement SelectionMode(
        this CalendarViewElement element,
        CalendarViewSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static CalendarViewElement IsEnabled(this CalendarViewElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static CalendarViewElement Set(this CalendarViewElement element, Action<System.Windows.Controls.Calendar> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.Calendar)control));

    public static ComboBoxElement IsEnabled(this ComboBoxElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static ListBoxElement IsEnabled(this ListBoxElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static RadioButtonElement IsEnabled(this RadioButtonElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static RadioButtonsElement IsEnabled(this RadioButtonsElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static PasswordBoxElement IsEnabled(this PasswordBoxElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static NumberBoxElement IsEnabled(this NumberBoxElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static DatePickerElement IsEnabled(this DatePickerElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static CalendarElement IsEnabled(this CalendarElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static CalendarDatePickerElement IsEnabled(this CalendarDatePickerElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static ExpanderElement IsEnabled(this ExpanderElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static RepeatButtonElement IsEnabled(this RepeatButtonElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static ToggleButtonElement IsEnabled(this ToggleButtonElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static ToggleSwitchElement IsEnabled(this ToggleSwitchElement element, bool enabled = true) =>
        element with { IsEnabled = enabled };

    public static RepeatButtonElement Click(this RepeatButtonElement element, Action? handler) =>
        element with { OnClick = handler };

    public static RepeatButtonElement Delay(this RepeatButtonElement element, int delay) =>
        element with { Delay = delay };

    public static RepeatButtonElement Interval(this RepeatButtonElement element, int interval) =>
        element with { Interval = interval };

    public static ToggleButtonElement IsCheckedChanged(this ToggleButtonElement element, Action<bool>? handler) =>
        element with { OnIsCheckedChanged = handler };

    public static ToggleButtonElement CheckedStateChanged(this ToggleButtonElement element, Action<bool?>? handler) =>
        element with { OnCheckedStateChanged = handler };

    public static ToggleButtonElement IsThreeState(this ToggleButtonElement element, bool isThreeState = true) =>
        element with { IsThreeState = isThreeState };

    public static ToggleButtonElement CheckedState(this ToggleButtonElement element, bool? state) =>
        element with { IsThreeState = true, CheckedState = state };

    public static PasswordBoxElement PasswordChanged(this PasswordBoxElement element, Action<string>? handler) =>
        element with { OnPasswordChanged = handler };

    public static PasswordBoxElement PlaceholderText(this PasswordBoxElement element, string text) =>
        element with { PlaceholderText = text };

    public static PasswordBoxElement MaxLength(this PasswordBoxElement element, int maxLength) =>
        element with { MaxLength = maxLength };

    public static PasswordBoxElement Header(this PasswordBoxElement element, string header) =>
        element with { Header = header };

    public static PasswordBoxElement Set(this PasswordBoxElement element, Action<PasswordBox> configure) =>
        element.ConfigureNative(control => configure((PasswordBox)control));

    public static NumberBoxElement ValueChanged(this NumberBoxElement element, Action<double>? handler) =>
        element with { OnValueChanged = handler };

    public static NumberBoxElement PlaceholderText(this NumberBoxElement element, string text) =>
        element with { PlaceholderText = text };

    public static NumberBoxElement Range(this NumberBoxElement element, double min, double max) =>
        element with { Minimum = min, Maximum = max };

    public static NumberBoxElement Description(this NumberBoxElement element, string description) =>
        element with { Description = description };

    public static NumberBoxElement SpinButtons(
        this NumberBoxElement element,
        NumberBoxSpinButtonPlacementMode placement = NumberBoxSpinButtonPlacementMode.Inline) =>
        element with { SpinButtonPlacement = placement };

    public static NumberBoxElement AcceptsExpression(this NumberBoxElement element, bool accepts = true) =>
        element with { AcceptsExpression = accepts };

    public static NumberBoxElement ValidationMode(
        this NumberBoxElement element,
        NumberBoxValidationMode mode) =>
        element with { ValidationMode = mode };

    public static NumberBoxElement Set(this NumberBoxElement element, Action<TextBox> configure) =>
        element.ConfigureNative(control => configure((TextBox)control));

    public static RadioButtonElement IsCheckedChanged(this RadioButtonElement element, Action<bool>? handler) =>
        element with { OnIsCheckedChanged = handler };

    public static RadioButtonsElement SelectedIndexChanged(this RadioButtonsElement element, Action<int>? handler) =>
        element with { OnSelectedIndexChanged = handler };

    public static ComboBoxElement SelectedIndexChanged(this ComboBoxElement element, Action<int>? handler) =>
        element with { OnSelectedIndexChanged = handler };

    public static ComboBoxElement DropDownOpened(this ComboBoxElement element, Action? handler) =>
        element with { OnDropDownOpened = handler };

    public static ComboBoxElement DropDownClosed(this ComboBoxElement element, Action? handler) =>
        element with { OnDropDownClosed = handler };

    public static ComboBoxElement PlaceholderText(this ComboBoxElement element, string text) =>
        element with { PlaceholderText = text };

    public static ComboBoxElement IsEditable(this ComboBoxElement element, bool editable = true) =>
        element with { IsEditable = editable };

    public static ComboBoxElement Header(this ComboBoxElement element, string header) =>
        element with { Header = header };

    public static ComboBoxElement MaxDropDownHeight(this ComboBoxElement element, double height) =>
        element with { MaxDropDownHeight = height };

    public static ComboBoxElement Description(this ComboBoxElement element, string description) =>
        element with { Description = description };

    public static ComboBoxElement Set(this ComboBoxElement element, Action<ComboBox> configure) =>
        element.ConfigureNative(control => configure((ComboBox)control));

    public static ListBoxElement SelectedIndexChanged(this ListBoxElement element, Action<int>? handler) =>
        element with { OnSelectedIndexChanged = handler };

    public static ListBoxElement SelectionChanged(this ListBoxElement element, Action<IReadOnlyList<int>>? handler) =>
        element with { OnSelectionChanged = handler };

    public static ListBoxElement SelectionMode(
        this ListBoxElement element,
        System.Windows.Controls.SelectionMode mode) =>
        element with { SelectionMode = mode };

    public static ListBoxElement Set(this ListBoxElement element, Action<ListBox> configure) =>
        element.ConfigureNative(control => configure((ListBox)control));

    public static RadioButtonsElement Header(this RadioButtonsElement element, string header) =>
        element with { Header = header };

    public static RadioButtonsElement Set(this RadioButtonsElement element, Action<ListBox> configure) =>
        element.ConfigureNative(control => configure((ListBox)control));

    public static ToggleSwitchElement IsOnChanged(this ToggleSwitchElement element, Action<bool>? handler) =>
        element with { OnIsOnChanged = handler };

    public static ToggleSwitchElement Header(this ToggleSwitchElement element, string header) =>
        element with { Header = header };

    public static ToggleSwitchElement Set(
        this ToggleSwitchElement element,
        Action<System.Windows.Controls.Primitives.ToggleButton> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.Primitives.ToggleButton)control));

    public static DatePickerElement DateChanged(this DatePickerElement element, Action<DateTimeOffset>? handler) =>
        element with { OnDateChanged = handler };

    public static DatePickerElement DayFormat(this DatePickerElement element, string format) =>
        element with { DayFormat = format };

    public static DatePickerElement MonthFormat(this DatePickerElement element, string format) =>
        element with { MonthFormat = format };

    public static DatePickerElement YearFormat(this DatePickerElement element, string format) =>
        element with { YearFormat = format };

    public static DatePickerElement Orientation(this DatePickerElement element, Orientation orientation) =>
        element with { Orientation = orientation };

    public static DatePickerElement MinYear(this DatePickerElement element, DateTimeOffset year) =>
        element with { MinYear = year };

    public static DatePickerElement MaxYear(this DatePickerElement element, DateTimeOffset year) =>
        element with { MaxYear = year };

    public static DatePickerElement Set(this DatePickerElement element, Action<System.Windows.Controls.DatePicker> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.DatePicker)control));

    public static CalendarElement DateChanged(this CalendarElement element, Action<DateTimeOffset?>? handler) =>
        element with { OnDateChanged = handler };

    public static CalendarElement MinDate(this CalendarElement element, DateTimeOffset date) =>
        element with { MinDate = date };

    public static CalendarElement MaxDate(this CalendarElement element, DateTimeOffset date) =>
        element with { MaxDate = date };

    public static CalendarElement IsTodayHighlighted(this CalendarElement element, bool highlighted = true) =>
        element with { IsTodayHighlighted = highlighted };

    public static CalendarElement SelectionMode(
        this CalendarElement element,
        CalendarSelectionMode mode) =>
        element with { SelectionMode = mode };

    public static CalendarElement Set(this CalendarElement element, Action<System.Windows.Controls.Calendar> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.Calendar)control));

    public static CalendarDatePickerElement DateChanged(this CalendarDatePickerElement element, Action<DateTimeOffset?>? handler) =>
        element with { OnDateChanged = handler };

    public static CalendarDatePickerElement PlaceholderText(this CalendarDatePickerElement element, string text) =>
        element with { PlaceholderText = text };

    public static CalendarDatePickerElement Header(this CalendarDatePickerElement element, string header) =>
        element with { Header = header };

    public static CalendarDatePickerElement MinDate(this CalendarDatePickerElement element, DateTimeOffset date) =>
        element with { MinDate = date };

    public static CalendarDatePickerElement MaxDate(this CalendarDatePickerElement element, DateTimeOffset date) =>
        element with { MaxDate = date };

    public static CalendarDatePickerElement DateFormat(this CalendarDatePickerElement element, string format) =>
        element with { DateFormat = format };

    public static CalendarDatePickerElement IsTodayHighlighted(this CalendarDatePickerElement element, bool highlighted = true) =>
        element with { IsTodayHighlighted = highlighted };

    public static CalendarDatePickerElement IsCalendarOpen(this CalendarDatePickerElement element, bool open = true) =>
        element with { IsCalendarOpen = open };

    public static CalendarDatePickerElement IsGroupLabelVisible(this CalendarDatePickerElement element, bool visible = true) =>
        element with { IsGroupLabelVisible = visible };

    public static CalendarDatePickerElement Set(this CalendarDatePickerElement element, Action<System.Windows.Controls.DatePicker> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.DatePicker)control));

    public static ExpanderElement IsExpandedChanged(this ExpanderElement element, Action<bool>? handler) =>
        element with { OnIsExpandedChanged = handler };

    public static ExpanderElement Direction(this ExpanderElement element, ExpandDirection dir) =>
        element with { ExpandDirection = dir };

    public static ExpanderElement Set(this ExpanderElement element, Action<Expander> configure) =>
        element.ConfigureNative(control => configure((Expander)control));

    public static RepeatButtonElement Set(this RepeatButtonElement element, Action<System.Windows.Controls.Primitives.RepeatButton> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.Primitives.RepeatButton)control));

    public static ToggleButtonElement Set(this ToggleButtonElement element, Action<System.Windows.Controls.Primitives.ToggleButton> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.Primitives.ToggleButton)control));

    public static RadioButtonElement Set(this RadioButtonElement element, Action<System.Windows.Controls.RadioButton> configure) =>
        element.ConfigureNative(control => configure((System.Windows.Controls.RadioButton)control));
}
