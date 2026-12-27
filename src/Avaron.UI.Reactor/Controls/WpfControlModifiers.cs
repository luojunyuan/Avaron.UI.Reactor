using System.Windows;

namespace Avaron.UI.Reactor;

/// <summary>Small fluent modifiers that map WinUI input properties to WPF descriptors.</summary>
public static partial class ElementExtensions
{
    public static RadioButtonElement GroupName(this RadioButtonElement element, string? groupName) =>
        element with { GroupName = groupName };

    public static RadioButtonElement IsChecked(this RadioButtonElement element, bool checkedValue = true) =>
        element with { IsChecked = checkedValue };

    public static RadioButtonsElement ItemElements(this RadioButtonsElement element, params Element[] items) =>
        element with { ItemElements = items ?? [] };

    public static ListBoxElement ItemElements(this ListBoxElement element, params Element[] items) =>
        element with { ItemElements = items ?? [] };

    public static ComboBoxElement ItemElements(this ComboBoxElement element, params Element[] items) =>
        element with { ItemElements = items ?? [] };

    public static ToggleSwitchElement OnContent(this ToggleSwitchElement element, string? content) =>
        element with { OnContent = content };

    public static ToggleSwitchElement OffContent(this ToggleSwitchElement element, string? content) =>
        element with { OffContent = content };

    public static ToggleSwitchElement IsOn(this ToggleSwitchElement element, bool isOn = true) =>
        element with { IsOn = isOn };

    public static AutoSuggestBoxElement Suggestions(this AutoSuggestBoxElement element, params string[] suggestions) =>
        element with { Suggestions = suggestions ?? [] };

    public static AutoSuggestBoxElement QueryIcon(this AutoSuggestBoxElement element, IconData? icon) =>
        element with { QueryIcon = icon };

    public static TimePickerElement MinuteIncrement(this TimePickerElement element, int increment) =>
        element with { MinuteIncrement = increment };

    public static TimePickerElement ClockIdentifier(this TimePickerElement element, int identifier) =>
        element with { ClockIdentifier = identifier };

    public static DatePickerElement DayVisible(this DatePickerElement element, bool visible = true) =>
        element with { DayVisible = visible };

    public static DatePickerElement MonthVisible(this DatePickerElement element, bool visible = true) =>
        element with { MonthVisible = visible };

    public static DatePickerElement YearVisible(this DatePickerElement element, bool visible = true) =>
        element with { YearVisible = visible };

    public static CalendarViewElement IsGroupLabelVisible(this CalendarViewElement element, bool visible = true) =>
        element with { IsGroupLabelVisible = visible };

    public static CalendarViewElement IsOutOfScopeEnabled(this CalendarViewElement element, bool enabled = true) =>
        element with { IsOutOfScopeEnabled = enabled };

    public static CalendarViewElement CalendarIdentifier(this CalendarViewElement element, string identifier) =>
        element with { CalendarIdentifier = identifier };

    public static CalendarViewElement Language(this CalendarViewElement element, string language) =>
        element with { Language = language };

    public static DatePickerElement IsTodayHighlighted(this DatePickerElement element, bool highlighted = true) =>
        element with { IsTodayHighlighted = highlighted };

    public static DatePickerElement IsCalendarOpen(this DatePickerElement element, bool open = true) =>
        element with { IsCalendarOpen = open };

    public static DatePickerElement IsGroupLabelVisible(this DatePickerElement element, bool visible = true) =>
        element with { IsGroupLabelVisible = visible };

}
