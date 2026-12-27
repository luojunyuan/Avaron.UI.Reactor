using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static System.Windows.Input.InputScopeNameValue;

namespace Avaron.UI.Reactor;

public static partial class ElementExtensions
{
    public static ButtonElement Click(this ButtonElement el, Action handler) => el with { OnClick = handler };
    public static ButtonElement AccentButton(this ButtonElement el) =>
        el.Background(SystemColors.HighlightBrush).Foreground(SystemColors.HighlightTextBrush);
    public static ButtonElement SubtleButton(this ButtonElement el) =>
        el.Background(Brushes.Transparent).BorderThickness(0);
    public static ButtonElement TextLink(this ButtonElement el) =>
        el.SubtleButton().Foreground(SystemColors.HotTrackBrush).Local(FrameworkElement.CursorProperty, Cursors.Hand);
    public static CheckBoxElement CheckedStateChanged(this CheckBoxElement el, Action<bool?> handler) =>
        el with { OnCheckedStateChanged = handler };
    public static CheckBoxElement IsCheckedChanged(this CheckBoxElement el, Action<bool> handler) =>
        el with { OnIsCheckedChanged = handler };
    public static SliderElement ValueChanged(this SliderElement el, Action<double> handler) => el with { OnValueChanged = handler };
    public static SliderElement Orientation(this SliderElement el, Orientation orientation) => el.Local(Slider.OrientationProperty, orientation);
    public static SliderElement TickPlacement(this SliderElement el, TickPlacement placement) => el.Local(Slider.TickPlacementProperty, placement);
    public static SliderElement StepFrequency(this SliderElement el, double step) =>
        el.Local(RangeBase.SmallChangeProperty, step).Local(Slider.TickFrequencyProperty, step).Local(Slider.IsSnapToTickEnabledProperty, true);
    public static SliderElement TickFrequency(this SliderElement el, double frequency) => el.Local(Slider.TickFrequencyProperty, frequency);
    public static SliderElement ThumbToolTip(this SliderElement el, bool enabled = true) =>
        el.Local(Slider.AutoToolTipPlacementProperty, enabled ? AutoToolTipPlacement.TopLeft : AutoToolTipPlacement.None);
    public static SliderElement Header(this SliderElement el, string header) => el.AutomationName(header);

    public static TextBlockElement Bold(this TextBlockElement el) => el with { Weight = FontWeights.Bold };
    public static TextBlockElement SemiBold(this TextBlockElement el) => el with { Weight = FontWeights.SemiBold };
    public static TextBlockElement FontSize(this TextBlockElement el, double size) => el with { FontSize = size };
    public static TextBlockElement FontFamily(this TextBlockElement el, FontFamily family) =>
        el.Local(TextBlock.FontFamilyProperty, family);
    public static TextBlockElement FontFamily(this TextBlockElement el, string family) => el.FontFamily(new FontFamily(family));
    public static TextBlockElement FontStyle(this TextBlockElement el, FontStyle style) => el.Local(TextBlock.FontStyleProperty, style);
    public static TextBlockElement TextAlignment(this TextBlockElement el, TextAlignment alignment) => el with { TextAlignment = alignment };
    public static TextBlockElement TextWrapping(this TextBlockElement el, TextWrapping wrapping = System.Windows.TextWrapping.Wrap) =>
        el with { TextWrapping = wrapping };
    public static TextBlockElement TextTrimming(this TextBlockElement el, TextTrimming trimming) => el.Local(TextBlock.TextTrimmingProperty, trimming);
    public static TextBlockElement LineHeight(this TextBlockElement el, double height) => el.Local(TextBlock.LineHeightProperty, height);

    public static TextBoxElement Changed(this TextBoxElement el, Action<string> handler) => el with { OnChanged = handler };
    public static TextBoxElement PlaceholderText(this TextBoxElement el, string text) => el with { PlaceholderText = text };
    public static TextBoxElement Header(this TextBoxElement el, string header) => el with { Header = header };
    public static TextBoxElement Description(this TextBoxElement el, string description) => el.HelpText(description);
    public static TextBoxElement IsReadOnly(this TextBoxElement el, bool readOnly = true) => el with { IsReadOnly = readOnly };
    public static TextBoxElement AcceptsReturn(this TextBoxElement el, bool accepts = true) => el.Local(TextBoxBase.AcceptsReturnProperty, accepts);
    public static TextBoxElement MaxLength(this TextBoxElement el, int maxLength) => el.Local(TextBox.MaxLengthProperty, maxLength);
    public static TextBoxElement CharacterCasing(this TextBoxElement el, CharacterCasing casing) => el.Local(TextBox.CharacterCasingProperty, casing);
    public static TextBoxElement TextAlignment(this TextBoxElement el, TextAlignment alignment) => el.Local(TextBox.TextAlignmentProperty, alignment);
    public static TextBoxElement TextWrapping(this TextBoxElement el, TextWrapping wrapping = System.Windows.TextWrapping.Wrap) =>
        el.Local(TextBox.TextWrappingProperty, wrapping);
    public static TextBoxElement IsSpellCheckEnabled(this TextBoxElement el, bool enabled = true) => el.Local(SpellCheck.IsEnabledProperty, enabled);
    public static TextBoxElement SelectionChanged(this TextBoxElement el, Action<string, int, int> handler) =>
        el.Listen(TextBoxBase.SelectionChangedEvent, new RoutedEventHandler((sender, _) =>
        {
            var box = (TextBox)sender;
            handler(box.SelectedText, box.SelectionStart, box.SelectionLength);
        }));
    public static TextBoxElement InputScope(this TextBoxElement el, InputScopeNameValue scope)
    {
        var value = new InputScope();
        value.Names.Add(new InputScopeName(scope));
        return el.Local(FrameworkElement.InputScopeProperty, value);
    }
    public static TextBoxElement EmailInput(this TextBoxElement el) => el.InputScope(EmailSmtpAddress);
    public static TextBoxElement NumericInput(this TextBoxElement el) => el.InputScope(Number);
    public static TextBoxElement PhoneInput(this TextBoxElement el) => el.InputScope(TelephoneNumber);
    public static TextBoxElement UrlInput(this TextBoxElement el) => el.InputScope(Url);
    // WPF has no search input scope. Leave full text input enabled and avoid spelling suggestions.
    public static TextBoxElement SearchInput(this TextBoxElement el) => el.InputScope(Default).IsSpellCheckEnabled(false);
}
