using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace Avaron.UI.Reactor.WpfAdapters;

/// <summary>Live access to the WPF element used by a Reactor Set callback.</summary>
public abstract class ControlAdapter<T> where T : FrameworkElement
{
    internal ControlAdapter(T control) => Native = control;
    public T Native { get; }
    public double Width { get => Native.Width; set => Native.Width = value; }
    public double Height { get => Native.Height; set => Native.Height = value; }
    public bool IsEnabled { get => Native.IsEnabled; set => Native.IsEnabled = value; }
    public object Tag { get => Native.Tag; set => Native.Tag = value; }
    public Visibility Visibility { get => Native.Visibility; set => Native.Visibility = value; }
    public Thickness Margin { get => Native.Margin; set => Native.Margin = value; }
    public double Opacity { get => Native.Opacity; set => Native.Opacity = value; }
    public bool Focus() => Native.Focus();

    internal static TChild? Find<TChild>(DependencyObject? parent) where TChild : DependencyObject
    {
        if (parent is TChild match) return match;
        if (parent is null) return null;
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            if (Find<TChild>(child) is { } found) return found;
        return null;
    }
}

public abstract class SelectionAdapter<T> : ControlAdapter<T> where T : Selector
{
    internal SelectionAdapter(T control) : base(control) { }
    public ItemCollection Items => Native.Items;
    public int SelectedIndex { get => Native.SelectedIndex; set => Native.SelectedIndex = value; }
    public object? SelectedItem { get => Native.SelectedItem; set => Native.SelectedItem = value; }
    public event SelectionChangedEventHandler SelectionChanged
    {
        add => Native.SelectionChanged += value;
        remove => Native.SelectionChanged -= value;
    }
}

public sealed class AnnotatedScrollBar : ControlAdapter<ScrollBar>
{
    internal AnnotatedScrollBar(ScrollBar control) : base(control) { }
    public double Value { get => Native.Value; set => Native.Value = value; }
    public double Minimum { get => Native.Minimum; set => Native.Minimum = value; }
    public double Maximum { get => Native.Maximum; set => Native.Maximum = value; }
    public double ViewportSize { get => Native.ViewportSize; set => Native.ViewportSize = value; }
}

public sealed class AutoSuggestBox : SelectionAdapter<ComboBox>
{
    internal AutoSuggestBox(ComboBox control) : base(control) { }
    public string Text { get => Native.Text; set => Native.Text = value; }
    public bool IsSuggestionListOpen { get => Native.IsDropDownOpen; set => Native.IsDropDownOpen = value; }
}

public sealed class CalendarDatePicker : ControlAdapter<DatePicker>
{
    internal CalendarDatePicker(DatePicker control) : base(control) { }
    public DateTimeOffset? Date { get => Native.SelectedDate; set => Native.SelectedDate = value?.Date; }
    public bool IsCalendarOpen { get => Native.IsDropDownOpen; set => Native.IsDropDownOpen = value; }
}

public sealed class CalendarView : ControlAdapter<System.Windows.Controls.Calendar>
{
    internal CalendarView(System.Windows.Controls.Calendar control) : base(control) { }
    public SelectedDatesCollection SelectedDates => Native.SelectedDates;
    public void SetDisplayDate(DateTimeOffset date) => Native.DisplayDate = date.Date;
}

public sealed class ColorPicker : ControlAdapter<TextBox>
{
    internal ColorPicker(TextBox control) : base(control) { }
    public Color Color
    {
        get => ColorPickerElement.TryParseColor(Native.Text, Native.MaxLength == 9, out var color) ? color : Colors.Transparent;
        set => Native.Text = ColorPickerElement.FormatColor(value, Native.MaxLength == 9);
    }
}

public sealed class CommandBar : ControlAdapter<ToolBar>
{
    internal CommandBar(ToolBar control) : base(control) { }
    public ItemCollection Items => Native.Items;
    public bool IsOpen { get => Native.IsOverflowOpen; set => Native.IsOverflowOpen = value; }
}

public sealed class CommandBarFlyout : ControlAdapter<Border>
{
    internal CommandBarFlyout(Border control) : base(control) { }
    private FlyoutElement.Anchor Anchor => (FlyoutElement.Anchor)Native.Child;
    public ToolBar? CommandBar => Anchor.Surface.Child as ToolBar;
    public bool IsOpen => Anchor.Surface.IsOpen;
    public void Show() => Anchor.Show();
    public void Hide() => Anchor.Close();
}

public sealed class DropDownButton : ControlAdapter<Border>
{
    internal DropDownButton(Border control) : base(control) { }
    public Button? Button => Find<Button>(Native);
    public Popup? Flyout => Find<FlyoutElement.Anchor>(Native)?.Surface;
}

public sealed class FlipView : SelectionAdapter<TabControl>
{
    internal FlipView(TabControl control) : base(control) { }
    public object? CurrentItem => Native.SelectedItem;
}

public sealed class Flyout : ControlAdapter<Border>
{
    internal Flyout(Border control) : base(control) { }
    private FlyoutElement.Anchor Anchor => (FlyoutElement.Anchor)Native;
    public Popup Popup => Anchor.Surface;
    public ContextMenu? Menu => Anchor.Menu;
    public UIElement? Content => Menu ?? Popup.Child;
    public bool IsOpen => Menu?.IsOpen ?? Popup.IsOpen;
    public void Show() => Anchor.Show();
    public void Hide() => Anchor.Close();
}

public sealed class GridView : SelectionAdapter<ListView>
{
    internal GridView(ListView control) : base(control) { }
    public void ScrollIntoView(object item) => Native.ScrollIntoView(item);
    public System.Collections.IList SelectedItems => Native.SelectedItems;
}

public sealed class HyperlinkButton : ControlAdapter<Button>
{
    internal HyperlinkButton(Button control) : base(control) { }
    public object Content { get => Native.Content; set => Native.Content = value; }
    public event RoutedEventHandler Click { add => Native.Click += value; remove => Native.Click -= value; }
}

public sealed class IconElement : ControlAdapter<Viewbox>
{
    internal IconElement(Viewbox control) : base(control) { }
    public UIElement Child => Native.Child;
    public Stretch Stretch { get => Native.Stretch; set => Native.Stretch = value; }
}

public sealed class InfoBadge : ControlAdapter<Border>
{
    internal InfoBadge(Border control) : base(control) { }
    public int Value
    {
        get => Native.Child is TextBlock label && int.TryParse(label.Text, out var count) ? count : -1;
        set
        {
            if (Native.Child is TextBlock label) label.Text = value.ToString();
            else Native.Child = new TextBlock { Text = value.ToString(), Foreground = Brushes.White };
        }
    }
}

public sealed class InfoBar : ControlAdapter<Border>
{
    internal InfoBar(Border control) : base(control) { }
    public bool IsOpen
    {
        get => Native.Visibility == Visibility.Visible;
        set
        {
            var notice = (InfoBarElement.Notice)Native;
            if (!value) notice.Dismiss();
            else
            {
                notice.Dismissed = false;
                notice.Visibility = Visibility.Visible;
            }
        }
    }
}

public sealed class ItemContainer : ControlAdapter<ContentControl>
{
    internal ItemContainer(ContentControl control) : base(control) { }
    public object Child { get => Native.Content; set => Native.Content = value; }
    public bool IsSelected { get => Selector.GetIsSelected(Native); set => Selector.SetIsSelected(Native, value); }
}

public sealed class ItemsView : SelectionAdapter<ListBox>
{
    internal ItemsView(ListBox control) : base(control) { }
    public void Select(int itemIndex) => Native.SelectedIndex = itemIndex;
    public void DeselectAll() => Native.UnselectAll();
}

public sealed class MediaPlayerElement : ControlAdapter<MediaElement>
{
    internal MediaPlayerElement(MediaElement control) : base(control) { }
    public Uri Source { get => Native.Source; set => Native.Source = value; }
    public double Volume { get => Native.Volume; set => Native.Volume = value; }
    public void Play() => Native.Play();
    public void Pause() => Native.Pause();
}

public sealed class MenuBar : ControlAdapter<Menu>
{
    internal MenuBar(Menu control) : base(control) { }
    public ItemCollection Items => Native.Items;
}

public sealed class MenuFlyout : ControlAdapter<ContentControl>
{
    internal MenuFlyout(ContentControl control) : base(control) { }
    public ContextMenu Menu => Native.ContextMenu;
    public ItemCollection Items => Menu.Items;
    public bool IsOpen => Menu.IsOpen;
    public void Hide() => Menu.IsOpen = false;
}

public sealed class NumberBox : ControlAdapter<TextBox>
{
    internal NumberBox(TextBox control) : base(control) { }
    public string Text { get => Native.Text; set => Native.Text = value; }
    public double Value
    {
        get => double.TryParse(Text, out var number) ? number : double.NaN;
        set => Text = double.IsNaN(value) ? string.Empty : value.ToString(System.Globalization.CultureInfo.CurrentCulture);
    }
}

public sealed class PersonPicture : ControlAdapter<Border>
{
    internal PersonPicture(Border control) : base(control) { }
    public string DisplayName
    {
        get => AutomationProperties.GetName(Native);
        set => AutomationProperties.SetName(Native, value);
    }
    public TextBlock? InitialsLabel => Find<TextBlock>(Native);
}

public sealed class Pivot : SelectionAdapter<TabControl>
{
    internal Pivot(TabControl control) : base(control) { }
    public int SelectedPage { get => SelectedIndex; set => SelectedIndex = value; }
}

public sealed class ProgressRing : ControlAdapter<Control>
{
    internal ProgressRing(Control control) : base(control) { }
    private ProgressRingElement.Ring Ring => (ProgressRingElement.Ring)Native;
    public bool IsActive { get => Ring.State.IsActive; set => Ring.Update(Ring.State with { IsActive = value }); }
    public double Value { get => Ring.State.Value ?? 0; set => Ring.Update(Ring.State with { Value = value }); }
    public bool IsIndeterminate
    {
        get => Ring.State.IsIndeterminate;
        set => Ring.Update(Ring.State with { Value = value ? null : Value });
    }
}

public sealed class RadioButtons : SelectionAdapter<ListBox>
{
    internal RadioButtons(ListBox control) : base(control) { }
    public ItemContainerGenerator ItemContainerGenerator => Native.ItemContainerGenerator;
}

public sealed class RatingControl : ControlAdapter<Slider>
{
    internal RatingControl(Slider control) : base(control) { }
    public double Value { get => Native.Value; set => Native.Value = value; }
    public int MaxRating { get => (int)Native.Maximum; set => Native.Maximum = value; }
}

public sealed class RichEditBox : ControlAdapter<RichTextBox>
{
    internal RichEditBox(RichTextBox control) : base(control) { }
    public FlowDocument Document { get => Native.Document; set => Native.Document = value; }
    public bool IsReadOnly { get => Native.IsReadOnly; set => Native.IsReadOnly = value; }
}

public sealed class RichTextBlock : ControlAdapter<TextBlock>
{
    internal RichTextBlock(TextBlock control) : base(control) { }
    public InlineCollection Inlines => Native.Inlines;
    public TextWrapping TextWrapping { get => Native.TextWrapping; set => Native.TextWrapping = value; }
}

public sealed class SplitButton : ControlAdapter<Border>
{
    internal SplitButton(Border control) : base(control) { }
    public Button? PrimaryButton => Find<Button>(Native);
    public Popup? Flyout => Find<FlyoutElement.Anchor>(Native)?.Surface;
}

public sealed class TabView : SelectionAdapter<TabControl>
{
    internal TabView(TabControl control) : base(control) { }
    public ItemCollection TabItems => Native.Items;
}

public sealed class TimePicker : ControlAdapter<TextBox>
{
    internal TimePicker(TextBox control) : base(control) { }
    public TimeSpan? SelectedTime
    {
        get => TimeSpan.TryParse(Native.Text, out var time) ? time : null;
        set => Native.Text = value?.ToString() ?? string.Empty;
    }
    public TimeSpan Time { get => SelectedTime ?? TimeSpan.Zero; set => SelectedTime = value; }
}

public sealed class ToggleSplitButton : ControlAdapter<Border>
{
    internal ToggleSplitButton(Border control) : base(control) { }
    public ToggleButton PrimaryButton => Find<ToggleButton>(Native) ?? throw new InvalidOperationException("Missing primary toggle.");
    public bool IsChecked { get => PrimaryButton.IsChecked == true; set => PrimaryButton.IsChecked = value; }
}

public sealed class ToggleSwitch : ControlAdapter<ToggleButton>
{
    internal ToggleSwitch(ToggleButton control) : base(control) { }
    public bool IsOn { get => Native.IsChecked == true; set => Native.IsChecked = value; }
    public object Content { get => Native.Content; set => Native.Content = value; }
}

public sealed class VariableSizedWrapGrid : ControlAdapter<WrapPanel>
{
    internal VariableSizedWrapGrid(WrapPanel control) : base(control) { }
    public double ItemWidth { get => Native.ItemWidth; set => Native.ItemWidth = value; }
    public double ItemHeight { get => Native.ItemHeight; set => Native.ItemHeight = value; }
    public Orientation Orientation { get => Native.Orientation; set => Native.Orientation = value; }
}
