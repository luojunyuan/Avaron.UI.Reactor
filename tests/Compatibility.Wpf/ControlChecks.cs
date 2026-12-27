using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

/// <summary>
/// Small WPF-only checks for the controls that are represented by descriptors
/// in <c>WpfInputControls.cs</c>.  The checks intentionally exercise the
/// mounted native control and its routed event rather than only record shape.
/// </summary>
internal static class ControlChecks
{
    private sealed class SingleElement : Component
    {
        private readonly Element _element;

        internal SingleElement(Element element) => _element = element;

        public override Element Render() => _element;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var comboSelection = -1;
        var combo = await Mount<ComboBox>(host,
            ComboBox(["one", "two"], 0, index => comboSelection = index)
                .Header("Choice")
                .Description("Choose one"));
        Require(combo.Items.Count == 2 && combo.SelectedIndex == 0,
            "ComboBox items and controlled selection were not mounted.");
        Require(AutomationProperties.GetName(combo) == "Choice",
            "ComboBox header was not exposed as its automation name.");
        combo.SelectedIndex = 1;
        Require(comboSelection == 1, "ComboBox selection callback did not fire.");

        var listSelection = -1;
        var list = await Mount<ListBox>(host,
            ListBox(["a", "b", "c"], 0, index => listSelection = index) with
            {
                SelectionMode = SelectionMode.Multiple,
            });
        Require(list.SelectionMode == SelectionMode.Multiple && list.SelectedIndex == 0,
            "ListBox selection mode or controlled selection was not mounted.");
        list.SelectedIndex = 2;
        Require(listSelection == 2, "ListBox selection callback did not fire.");

        var radioValue = false;
        var radio = await Mount<RadioButton>(host,
            RadioButton("Radio", false, value => radioValue = value, "checks"));
        radio.IsChecked = true;
        Require(radioValue, "RadioButton checked callback did not fire.");
        Require(radio.GroupName == "checks" && Equals(radio.Content, "Radio"),
            "RadioButton properties were not patched.");

        var radiosSelection = -1;
        var radios = await Mount<ListBox>(host,
            RadioButtons(["low", "high"], 1, index => radiosSelection = index)
                .Header("Priority"));
        Require(radios.SelectionMode == SelectionMode.Single && radios.SelectedIndex == 1,
            "RadioButtons did not mount as a single-selection WPF list.");
        Require(AutomationProperties.GetName(radios) == "Priority",
            "RadioButtons header was not exposed as its automation name.");
        radios.SelectedIndex = 0;
        Require(radiosSelection == 0, "RadioButtons selection callback did not fire.");

        var passwordValue = string.Empty;
        var password = await Mount<PasswordBox>(host,
            PasswordBox("initial", value => passwordValue = value));
        password.Password = "changed";
        Require(passwordValue == "changed", "PasswordBox callback did not fire.");

        var numberValue = double.NaN;
        var number = await Mount<TextBox>(host,
            NumberBox(onValueChanged: value => numberValue = value).Range(0, 10));
        number.Text = "3.5";
        Require(Math.Abs(numberValue - 3.5) < 0.0001,
            "NumberBox numeric callback did not fire.");

        var date = new DateTimeOffset(2025, 1, 2, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset? selectedDate = null;
        var datePicker = await Mount<DatePicker>(host,
            DatePicker(onDateChanged: value => selectedDate = value)
                .MinYear(date.AddYears(-1))
                .MaxYear(date.AddYears(1)));
        datePicker.SelectedDate = date.DateTime;
        Require(selectedDate?.Date == date.Date,
            "DatePicker date callback did not fire.");
        Require(datePicker.DisplayDateStart == date.AddYears(-1).DateTime &&
                datePicker.DisplayDateEnd == date.AddYears(1).DateTime,
            "DatePicker year bounds were not patched.");

        DateTimeOffset? calendarDate = null;
        var calendar = await Mount<Calendar>(host,
            Calendar(onDateChanged: value => calendarDate = value));
        calendar.SelectedDate = date.DateTime;
        Require(calendarDate?.Date == date.Date,
            "Calendar date callback did not fire.");

        DateTimeOffset? calendarPickerDate = null;
        var calendarPicker = await Mount<DatePicker>(host,
            CalendarDatePicker(onDateChanged: value => calendarPickerDate = value)
                .PlaceholderText("Pick a date")
                .IsCalendarOpen());
        calendarPicker.SelectedDate = date.DateTime;
        Require(calendarPickerDate?.Date == date.Date && calendarPicker.IsDropDownOpen,
            "CalendarDatePicker adapter did not patch its date or popup state.");

        var expandedValue = false;
        var expander = await Mount<Expander>(host,
            Expander("Details", TextBlock("body"), true, value => expandedValue = value));
        Require(expander.IsExpanded && Equals(expander.Header, "Details") &&
                expander.Content is TextBlock { Text: "body" },
            "Expander content or state was not mounted.");
        expander.IsExpanded = false;
        Require(!expandedValue, "Expander collapsed callback did not fire.");

        var repeatClicks = 0;
        var repeat = await Mount<RepeatButton>(host,
            RepeatButton("Repeat", () => repeatClicks++));
        repeat.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Require(repeatClicks == 1 && Equals(repeat.Content, "Repeat"),
            "RepeatButton click callback did not fire.");

        var toggleValue = false;
        var toggle = await Mount<ToggleButton>(host,
            ToggleButton("Toggle", false, value => toggleValue = value));
        toggle.IsChecked = true;
        Require(toggleValue && Equals(toggle.Content, "Toggle"),
            "ToggleButton checked callback did not fire.");

        var switchValue = false;
        var toggleSwitch = await Mount<ToggleButton>(host,
            ToggleSwitch(false, value => switchValue = value, "On", "Off"));
        toggleSwitch.IsChecked = true;
        Require(switchValue && Equals(toggleSwitch.Content, "On"),
            "ToggleSwitch adapter did not update its native ToggleButton.");

        var hyperlinkClicks = 0;
        var hyperlink = await Mount<Button>(host,
            HyperlinkButton("Open", new Uri("https://example.test"), () => hyperlinkClicks++));
        hyperlink.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Require(hyperlinkClicks == 1 && Equals(hyperlink.Content, "Open"),
            "HyperlinkButton click callback did not fire.");

        var suggestion = string.Empty;
        var autoSuggest = await Mount<ComboBox>(host,
            AutoSuggestBox().SuggestionChosen(value => suggestion = value) with
            {
                Suggestions = ["first", "second"],
                IsSuggestionListOpen = true,
            });
        Require(autoSuggest.IsEditable && autoSuggest.Items.Count == 2 &&
                autoSuggest.IsDropDownOpen,
            "AutoSuggestBox adapter did not mount its editable suggestion list.");
        autoSuggest.SelectedIndex = 1;
        Require(suggestion == "second", "AutoSuggestBox suggestion callback did not fire.");

        TimeSpan? selectedTime = null;
        var timePicker = await Mount<TextBox>(host,
            TimePicker(onTimeChanged: value => selectedTime = value));
        timePicker.Text = "09:30";
        Require(selectedTime == new TimeSpan(9, 30, 0),
            "TimePicker time callback did not fire.");

        IReadOnlyList<DateTimeOffset>? selectedDates = null;
        var calendarView = await Mount<Calendar>(host,
            CalendarView().SelectedDatesChanged(values => selectedDates = values));
        calendarView.SelectedDates.Add(date.DateTime);
        Require(selectedDates is { Count: 1 } && selectedDates[0].Date == date.Date,
            "CalendarView selected-date callback did not fire.");

        Color pickedValue = default;
        var picker = await Mount<TextBox>(host,
            ColorPicker(Color.FromRgb(0x11, 0x22, 0x33), value => pickedValue = value).AlphaEnabled());
        Require(picker.Text == "#FF112233" && picker.MaxLength == 9,
            "ColorPicker did not mount its controlled hexadecimal color.");
        picker.Text = "#FF445566";
        Require(pickedValue == Color.FromRgb(0x44, 0x55, 0x66),
            "ColorPicker color callback did not parse the native text.");

        var ratingValue = double.NaN;
        var rating = await Mount<Slider>(host,
            RatingControl(3, value => ratingValue = value).MaxRating(7));
        Require(rating.Maximum == 7 && Math.Abs(rating.Value - 3) < .001,
            "RatingControl did not map its value and maximum to WPF.");
        rating.Value = 5;
        Require(Math.Abs(ratingValue - 5) < .001, "RatingControl callback did not fire.");

        var richValue = string.Empty;
        var rich = await Mount<RichTextBox>(host,
            RichEditBox(onTextChanged: value => richValue = value).PlaceholderText("Write").MaxLength(20));
        new TextRange(rich.Document.ContentStart, rich.Document.ContentEnd).Text = "edited";
        Require(richValue == "edited", "RichEditBox text callback did not read its document.");

        var annotated = await Mount<ScrollBar>(host,
            AnnotatedScrollBar().Orientation(Orientation.Horizontal).Minimum(2).Maximum(20).Value(8));
        Require(annotated.Orientation == Orientation.Horizontal && annotated.Minimum == 2 &&
                annotated.Maximum == 20 && annotated.Value == 8,
            "AnnotatedScrollBar did not map its scrolling properties.");

        var gestureButton = await Mount<Button>(host,
            Button("gesture")
                .OnPan(_ => { })
                .OnPinch(_ => { })
                .OnRotate(_ => { })
                .OnLongPress(_ => { }, TimeSpan.FromMilliseconds(20))
                .OnDragStart(() => "payload")
                .OnDrop((string _) => { })
                .OnDragEnter(_ => { })
                .OnDragOver(_ => { })
                .OnDragLeave(_ => { }));
        Require(gestureButton.AllowDrop, "Gesture drop modifiers did not enable WPF AllowDrop.");
    }

    private static async Task<T> Mount<T>(ReactorHost host, Element element)
        where T : class
    {
        host.Mount(new SingleElement(element));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        return host.Content as T ?? throw new Exception(
            $"Expected mounted control of type {typeof(T).Name}, got {host.Content?.GetType().Name ?? "null"}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
