using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Avaron.UI.Reactor;

public static partial class ElementExtensions
{
    // Prefer existing WPF callbacks for untyped lambdas that work with both surfaces.
    [OverloadResolutionPriority(-1)]
    public static AnnotatedScrollBarElement Set(this AnnotatedScrollBarElement element, Action<WpfAdapters.AnnotatedScrollBar> configure) =>
        element.Set((ScrollBar control) => configure(new WpfAdapters.AnnotatedScrollBar(control)));

    [OverloadResolutionPriority(-1)]
    public static AutoSuggestBoxElement Set(this AutoSuggestBoxElement element, Action<WpfAdapters.AutoSuggestBox> configure) =>
        element.Set((ComboBox control) => configure(new WpfAdapters.AutoSuggestBox(control)));

    [OverloadResolutionPriority(-1)]
    public static CalendarDatePickerElement Set(this CalendarDatePickerElement element, Action<WpfAdapters.CalendarDatePicker> configure) =>
        element.Set((DatePicker control) => configure(new WpfAdapters.CalendarDatePicker(control)));

    [OverloadResolutionPriority(-1)]
    public static CalendarViewElement Set(this CalendarViewElement element, Action<WpfAdapters.CalendarView> configure) =>
        element.Set((System.Windows.Controls.Calendar control) => configure(new WpfAdapters.CalendarView(control)));

    [OverloadResolutionPriority(-1)]
    public static ColorPickerElement Set(this ColorPickerElement element, Action<WpfAdapters.ColorPicker> configure) =>
        element.Set((TextBox control) => configure(new WpfAdapters.ColorPicker(control)));

    [OverloadResolutionPriority(-1)]
    public static CommandBarElement Set(this CommandBarElement element, Action<WpfAdapters.CommandBar> configure) =>
        element.Set((ToolBar control) => configure(new WpfAdapters.CommandBar(control)));

    [OverloadResolutionPriority(-1)]
    public static CommandBarFlyoutElement Set(this CommandBarFlyoutElement element, Action<WpfAdapters.CommandBarFlyout> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.CommandBarFlyout(control)));

    [OverloadResolutionPriority(-1)]
    public static DropDownButtonElement Set(this DropDownButtonElement element, Action<WpfAdapters.DropDownButton> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.DropDownButton(control)));

    [OverloadResolutionPriority(-1)]
    public static FlipViewElement Set(this FlipViewElement element, Action<WpfAdapters.FlipView> configure) =>
        element.Set((TabControl control) => configure(new WpfAdapters.FlipView(control)));

    [OverloadResolutionPriority(-1)]
    public static FlyoutElement Set(this FlyoutElement element, Action<WpfAdapters.Flyout> configure) =>
        element.ConfigureNative(control => configure(new WpfAdapters.Flyout((Border)control)));

    [OverloadResolutionPriority(-1)]
    public static GridViewElement Set(this GridViewElement element, Action<WpfAdapters.GridView> configure) =>
        element.Set((ListView control) => configure(new WpfAdapters.GridView(control)));

    [OverloadResolutionPriority(-1)]
    public static HyperlinkButtonElement Set(this HyperlinkButtonElement element, Action<WpfAdapters.HyperlinkButton> configure) =>
        element.Set((Button control) => configure(new WpfAdapters.HyperlinkButton(control)));

    [OverloadResolutionPriority(-1)]
    public static IconElement Set(this IconElement element, Action<WpfAdapters.IconElement> configure) =>
        element.Set((Viewbox control) => configure(new WpfAdapters.IconElement(control)));

    [OverloadResolutionPriority(-1)]
    public static InfoBadgeElement Set(this InfoBadgeElement element, Action<WpfAdapters.InfoBadge> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.InfoBadge(control)));

    [OverloadResolutionPriority(-1)]
    public static InfoBarElement Set(this InfoBarElement element, Action<WpfAdapters.InfoBar> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.InfoBar(control)));

    [OverloadResolutionPriority(-1)]
    public static ItemContainerElement Set(this ItemContainerElement element, Action<WpfAdapters.ItemContainer> configure) =>
        element.Set((ContentControl control) => configure(new WpfAdapters.ItemContainer(control)));

    [OverloadResolutionPriority(-1)]
    public static ItemsViewElement<T> Set<T>(this ItemsViewElement<T> element, Action<WpfAdapters.ItemsView> configure) =>
        element.Set((ListBox control) => configure(new WpfAdapters.ItemsView(control)));

    [OverloadResolutionPriority(-1)]
    public static MediaPlayerElementElement Set(this MediaPlayerElementElement element, Action<WpfAdapters.MediaPlayerElement> configure) =>
        element.Set((MediaElement control) => configure(new WpfAdapters.MediaPlayerElement(control)));

    [OverloadResolutionPriority(-1)]
    public static MenuBarElement Set(this MenuBarElement element, Action<WpfAdapters.MenuBar> configure) =>
        element.Set((Menu control) => configure(new WpfAdapters.MenuBar(control)));

    [OverloadResolutionPriority(-1)]
    public static MenuFlyoutElement Set(this MenuFlyoutElement element, Action<WpfAdapters.MenuFlyout> configure) =>
        element.Set((ContentControl control) => configure(new WpfAdapters.MenuFlyout(control)));

    [OverloadResolutionPriority(-1)]
    public static NumberBoxElement Set(this NumberBoxElement element, Action<WpfAdapters.NumberBox> configure) =>
        element.Set((TextBox control) => configure(new WpfAdapters.NumberBox(control)));

    [OverloadResolutionPriority(-1)]
    public static PersonPictureElement Set(this PersonPictureElement element, Action<WpfAdapters.PersonPicture> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.PersonPicture(control)));

    [OverloadResolutionPriority(-1)]
    public static PivotElement Set(this PivotElement element, Action<WpfAdapters.Pivot> configure) =>
        element.Set((TabControl control) => configure(new WpfAdapters.Pivot(control)));

    [OverloadResolutionPriority(-1)]
    public static ProgressRingElement Set(this ProgressRingElement element, Action<WpfAdapters.ProgressRing> configure) =>
        element.Set((Control control) => configure(new WpfAdapters.ProgressRing(control)));

    [OverloadResolutionPriority(-1)]
    public static RadioButtonsElement Set(this RadioButtonsElement element, Action<WpfAdapters.RadioButtons> configure) =>
        element.Set((ListBox control) => configure(new WpfAdapters.RadioButtons(control)));

    [OverloadResolutionPriority(-1)]
    public static RatingControlElement Set(this RatingControlElement element, Action<WpfAdapters.RatingControl> configure) =>
        element.Set((Slider control) => configure(new WpfAdapters.RatingControl(control)));

    [OverloadResolutionPriority(-1)]
    public static RichEditBoxElement Set(this RichEditBoxElement element, Action<WpfAdapters.RichEditBox> configure) =>
        element.Set((RichTextBox control) => configure(new WpfAdapters.RichEditBox(control)));

    [OverloadResolutionPriority(-1)]
    public static RichTextBlockElement Set(this RichTextBlockElement element, Action<WpfAdapters.RichTextBlock> configure) =>
        element.Set((TextBlock control) => configure(new WpfAdapters.RichTextBlock(control)));

    [OverloadResolutionPriority(-1)]
    public static SplitButtonElement Set(this SplitButtonElement element, Action<WpfAdapters.SplitButton> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.SplitButton(control)));

    [OverloadResolutionPriority(-1)]
    public static TabViewElement Set(this TabViewElement element, Action<WpfAdapters.TabView> configure) =>
        element.Set((TabControl control) => configure(new WpfAdapters.TabView(control)));

    [OverloadResolutionPriority(-1)]
    public static TemplatedFlipViewElement<T> Set<T>(this TemplatedFlipViewElement<T> element, Action<WpfAdapters.FlipView> configure) =>
        element.Set((TabControl control) => configure(new WpfAdapters.FlipView(control)));

    [OverloadResolutionPriority(-1)]
    public static TemplatedGridViewElement<T> Set<T>(this TemplatedGridViewElement<T> element, Action<WpfAdapters.GridView> configure) =>
        element.Set((ListView control) => configure(new WpfAdapters.GridView(control)));

    [OverloadResolutionPriority(-1)]
    public static TimePickerElement Set(this TimePickerElement element, Action<WpfAdapters.TimePicker> configure) =>
        element.Set((TextBox control) => configure(new WpfAdapters.TimePicker(control)));

    [OverloadResolutionPriority(-1)]
    public static ToggleSplitButtonElement Set(this ToggleSplitButtonElement element, Action<WpfAdapters.ToggleSplitButton> configure) =>
        element.Set((Border control) => configure(new WpfAdapters.ToggleSplitButton(control)));

    [OverloadResolutionPriority(-1)]
    public static ToggleSwitchElement Set(this ToggleSwitchElement element, Action<WpfAdapters.ToggleSwitch> configure) =>
        element.Set((ToggleButton control) => configure(new WpfAdapters.ToggleSwitch(control)));

    [OverloadResolutionPriority(-1)]
    public static WrapGridElement Set(this WrapGridElement element, Action<WpfAdapters.VariableSizedWrapGrid> configure) =>
        element.Set((WrapPanel control) => configure(new WpfAdapters.VariableSizedWrapGrid(control)));
}
