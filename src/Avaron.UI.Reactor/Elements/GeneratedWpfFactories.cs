using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Avaron.UI.Reactor.Layout;

namespace Avaron.UI.Reactor;

/// <summary>
/// Marker class for generated WPF control factories. The generator discovers
/// dependency properties and routed-event signatures from each native control.
/// </summary>
[GenerateWpfControlFactory(typeof(Button), "WpfButton",
    Events = new[] { nameof(ButtonBase.Click) },
    IncludeProperties = new[] { "Content", "Background", "BorderBrush", "BorderThickness", "Foreground", "FontFamily", "FontSize", "FontWeight", "Padding", "IsEnabled", "HorizontalContentAlignment", "VerticalContentAlignment", "ToolTip" })]
[GenerateWpfControlFactory(typeof(CheckBox), "WpfCheckBox",
    Events = new[] { nameof(ToggleButton.Checked), nameof(ToggleButton.Unchecked) },
    IncludeProperties = new[] { "Content", "IsChecked", "IsThreeState", "IsEnabled", "Padding", "Foreground", "FontSize" })]
[GenerateWpfControlFactory(typeof(RadioButton), "WpfRadioButton",
    Events = new[] { nameof(ToggleButton.Checked), nameof(ToggleButton.Unchecked) },
    IncludeProperties = new[] { "Content", "GroupName", "IsChecked", "IsEnabled", "Padding", "Foreground" })]
[GenerateWpfControlFactory(typeof(TextBox), "WpfTextBox",
    Events = new[] { nameof(TextBox.TextChanged) },
    IncludeProperties = new[] { "Text", "AcceptsReturn", "IsReadOnly", "MaxLength", "TextWrapping", "Background", "Foreground", "Padding", "FontSize", "VerticalScrollBarVisibility", "HorizontalScrollBarVisibility", "ToolTip", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(PasswordBox), "WpfPasswordBox",
    Events = new[] { nameof(PasswordBox.PasswordChanged) },
    IncludeProperties = new[] { "MaxLength", "PasswordChar", "Background", "Foreground", "Padding", "ToolTip" })]
[GenerateWpfControlFactory(typeof(ComboBox), "WpfComboBox",
    Events = new[] { nameof(Selector.SelectionChanged) },
    IncludeProperties = new[] { "ItemsSource", "SelectedItem", "SelectedIndex", "SelectedValue", "DisplayMemberPath", "IsEditable", "IsEnabled", "IsReadOnly", "Text", "Background", "Foreground", "Padding", "MinWidth" })]
[GenerateWpfControlFactory(typeof(ListBox), "WpfListBox",
    Events = new[] { nameof(Selector.SelectionChanged) },
    IncludeProperties = new[] { "ItemsSource", "SelectedItem", "SelectedIndex", "SelectionMode", "IsEnabled", "Background", "BorderBrush", "BorderThickness", "Padding" })]
[GenerateWpfControlFactory(typeof(ListView), "WpfListView",
    Events = new[] { nameof(Selector.SelectionChanged) },
    IncludeProperties = new[] { "ItemsSource", "SelectedItem", "SelectedIndex", "SelectionMode", "IsEnabled", "Background", "BorderBrush", "BorderThickness", "Padding" })]
[GenerateWpfControlFactory(typeof(DataGrid), "WpfDataGrid",
    Events = new[] { nameof(Selector.SelectionChanged), nameof(DataGrid.RowEditEnding) },
    IncludeProperties = new[] { "ItemsSource", "SelectedItem", "SelectedIndex", "SelectionMode", "SelectionUnit", "IsReadOnly", "AutoGenerateColumns", "CanUserAddRows", "CanUserDeleteRows", "CanUserReorderColumns", "CanUserResizeColumns", "CanUserSortColumns", "HeadersVisibility", "GridLinesVisibility", "RowHeaderWidth", "MinColumnWidth", "AlternationCount", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(TreeView), "WpfTreeView",
    Events = new[] { nameof(TreeView.SelectedItemChanged) },
    IncludeProperties = new[] { "SelectedItem", "IsEnabled", "Background", "BorderBrush", "BorderThickness", "Padding" })]
[GenerateWpfControlFactory(typeof(TreeViewItem), "WpfTreeViewItem",
    Events = new[] { nameof(TreeViewItem.Expanded), nameof(TreeViewItem.Collapsed) },
    IncludeProperties = new[] { "Header", "Tag", "IsExpanded", "IsSelected", "IsEnabled", "IsCheckable", "IsChecked", "Foreground", "Background", "FontSize", "FontWeight", "Padding" })]
[GenerateWpfControlFactory(typeof(Calendar), "WpfCalendar",
    Events = new[] { nameof(Calendar.SelectedDatesChanged), nameof(Calendar.DisplayDateChanged) },
    IncludeProperties = new[] { "SelectedDate", "DisplayDate", "DisplayMode", "SelectionMode", "IsTodayHighlighted", "FirstDayOfWeek", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(DatePicker), "WpfDatePicker",
    Events = new[] { nameof(DatePicker.SelectedDateChanged), nameof(DatePicker.CalendarOpened), nameof(DatePicker.CalendarClosed) },
    IncludeProperties = new[] { "SelectedDate", "DisplayDate", "IsDropDownOpen", "SelectedDateFormat", "Text", "IsTodayHighlighted", "FirstDayOfWeek", "Background", "Foreground", "Padding" })]
[GenerateWpfControlFactory(typeof(Border), "WpfBorder",
    IncludeProperties = new[] { "Background", "BorderBrush", "BorderThickness", "CornerRadius", "Padding" })]
[GenerateWpfControlFactory(typeof(Expander), "WpfExpander",
    Events = new[] { nameof(Expander.Expanded), nameof(Expander.Collapsed) },
    IncludeProperties = new[] { "Header", "IsExpanded", "ExpandDirection", "IsEnabled", "Background", "Foreground", "Padding" })]
[GenerateWpfControlFactory(typeof(GridSplitter), "WpfGridSplitter",
    IncludeProperties = new[] { "ResizeDirection", "ResizeBehavior", "ShowsPreview", "PreviewStyle", "Background", "HorizontalAlignment", "VerticalAlignment", "Width", "Height" })]
[GenerateWpfControlFactory(typeof(ResizeGrip), "WpfResizeGrip",
    IncludeProperties = new[] { "Background", "Foreground", "IsEnabled", "Cursor", "Width", "Height", "HorizontalAlignment", "VerticalAlignment" })]
[GenerateWpfControlFactory(typeof(GroupBox), "WpfGroupBox",
    IncludeProperties = new[] { "Header", "BorderBrush", "BorderThickness", "Padding", "Foreground" })]
[GenerateWpfControlFactory(typeof(StackPanel), "WpfStackPanel",
    IncludeProperties = new[] { "Orientation", "Background", "FlowDirection" })]
[GenerateWpfControlFactory(typeof(WrapPanel), "WpfWrapPanel",
    IncludeProperties = new[] { "Orientation", "ItemWidth", "ItemHeight", "Background" })]
[GenerateWpfControlFactory(typeof(Canvas), "WpfCanvas",
    IncludeProperties = new[] { "Background" })]
[GenerateWpfControlFactory(typeof(Image), "WpfImage",
    IncludeProperties = new[] { "Source", "Stretch", "StretchDirection" })]
[GenerateWpfControlFactory(typeof(Frame), "WpfFrame",
    Events = new[] { nameof(Frame.Navigated), nameof(Frame.NavigationFailed), nameof(Frame.Navigating) },
    IncludeProperties = new[] { "NavigationUIVisibility", "JournalOwnership", "Source", "Content", "CanGoBack", "CanGoForward" })]
[GenerateWpfControlFactory(typeof(Menu), "WpfMenu",
    IncludeProperties = new[] { "Background", "Foreground", "IsMainMenu" })]
[GenerateWpfControlFactory(typeof(MenuItem), "WpfMenuItem",
    Events = new[] { nameof(MenuItem.Click), nameof(MenuItem.SubmenuOpened), nameof(MenuItem.SubmenuClosed) },
    IncludeProperties = new[] { "Header", "IsCheckable", "IsChecked", "IsEnabled", "Command", "CommandParameter", "InputGestureText" })]
[GenerateWpfControlFactory(typeof(TabControl), "WpfTabControl",
    Events = new[] { nameof(Selector.SelectionChanged) },
    IncludeProperties = new[] { "ItemsSource", "SelectedItem", "SelectedIndex", "TabStripPlacement", "Background", "BorderBrush", "BorderThickness", "Padding", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(TabItem), "WpfTabItem",
    IncludeProperties = new[] { "Header", "IsSelected", "IsEnabled", "Foreground", "Padding" })]
[GenerateWpfControlFactory(typeof(ProgressBar), "WpfProgressBar",
    IncludeProperties = new[] { "Minimum", "Maximum", "Value", "IsIndeterminate", "Orientation", "Foreground", "Background", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(ToolTip), "WpfToolTip",
    IncludeProperties = new[] { "Content", "IsOpen", "Placement", "PlacementTarget", "StaysOpen", "HasDropShadow" })]
[GenerateWpfControlFactory(typeof(Label), "WpfLabel",
    IncludeProperties = new[] { "Content", "Target", "Foreground", "Background", "Padding", "HorizontalContentAlignment", "VerticalContentAlignment" })]
[GenerateWpfControlFactory(typeof(RichTextBox), "WpfRichTextBox",
    Events = new[] { nameof(RichTextBox.TextChanged) },
    IncludeProperties = new[] { "Document", "IsReadOnly", "IsDocumentEnabled", "VerticalScrollBarVisibility", "HorizontalScrollBarVisibility", "Background", "Foreground", "Padding", "FontSize", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(TextBlock), "WpfTextBlock",
    IncludeProperties = new[] { "Text", "FontFamily", "FontSize", "FontStretch", "FontStyle", "FontWeight", "Foreground", "Background", "TextAlignment", "TextWrapping", "TextTrimming", "LineHeight", "LineStackingStrategy", "Padding", "Height", "Width" })]
[GenerateWpfControlFactory(typeof(ScrollViewer), "WpfScrollViewer",
    Events = new[] { nameof(ScrollViewer.ScrollChanged) },
    IncludeProperties = new[] { "HorizontalScrollBarVisibility", "VerticalScrollBarVisibility", "CanContentScroll", "HorizontalScrollOffset", "VerticalScrollOffset", "PanningMode", "Zoom", "IsDeferredScrollingEnabled" })]
[GenerateWpfControlFactory(typeof(Slider), "WpfSlider",
    Events = new[] { nameof(RangeBase.ValueChanged) },
    IncludeProperties = new[] { "Minimum", "Maximum", "Value", "TickFrequency", "TickPlacement", "IsSnapToTickEnabled", "Orientation", "IsSelectionRangeEnabled", "SelectionStart", "SelectionEnd", "IsEnabled" })]
[GenerateWpfControlFactory(typeof(Separator), "WpfSeparator",
    IncludeProperties = new[] { "Background", "BorderBrush", "BorderThickness", "Margin" })]
[GenerateWpfControlFactory(typeof(ContentControl), "WpfContentControl",
    IncludeProperties = new[] { "Content", "Background", "BorderBrush", "BorderThickness", "Padding", "HorizontalContentAlignment", "VerticalContentAlignment", "IsEnabled" })]
[GenerateWpfControlFactory(typeof(ItemsControl), "WpfItemsControl",
    IncludeProperties = new[] { "ItemsSource", "DisplayMemberPath", "IsEnabled", "Background", "BorderBrush", "BorderThickness", "Padding" })]
[GenerateWpfControlFactory(typeof(Viewbox), "WpfViewbox",
    IncludeProperties = new[] { "Stretch", "StretchDirection" })]
[GenerateWpfControlFactory(typeof(Path), "WpfPath",
    IncludeProperties = new[] { "Data", "Fill", "Stretch", "Stroke", "StrokeThickness" })]
[GenerateWpfControlFactory(typeof(FlexPanel), "WpfFlexPanel",
    IncludeProperties = new[] { "Direction", "JustifyContent", "AlignItems", "AlignContent", "Wrap", "LayoutDirection", "ColumnGap", "RowGap", "FlexPadding" })]
public static partial class GeneratedWpfFactories { }
