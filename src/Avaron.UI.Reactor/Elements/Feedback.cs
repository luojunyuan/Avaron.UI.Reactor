using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using static Avaron.UI.Reactor.Factories;

namespace Avaron.UI.Reactor;

public sealed record ProgressRingElement(double? Value = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public double Minimum { get; init; }
    public double Maximum { get; init; } = 100;
    public bool IsActive { get; init; } = true;
    public bool IsIndeterminate => Value is null;
    internal override FrameworkElement Create() => new Ring();
    internal override void Patch(FrameworkElement control, Element? previous) => ((Ring)control).Update(this);
    internal override void Release(FrameworkElement control) => ((Ring)control).Stop();

    internal sealed class Ring : Control
    {
        internal ProgressRingElement State { get; private set; } = new();
        private double _fraction;
        private readonly RotateTransform _spin = new();
        private bool _spinning;
        protected override Size MeasureOverride(Size constraint) => new(32, 32);
        internal void Stop()
        {
            _spin.BeginAnimation(RotateTransform.AngleProperty, null);
            _spin.Angle = 0;
            _spinning = false;
        }
        internal void Update(ProgressRingElement state)
        {
            State = state;
            _fraction = !state.IsActive ? 0 : state.Value is not double value ? 0.72 :
                Math.Clamp((value - state.Minimum) / Math.Max(0.001, state.Maximum - state.Minimum), 0, 1);
            var spin = state.IsActive && state.IsIndeterminate && SystemParameters.ClientAreaAnimation;
            if (spin != _spinning)
            {
                Stop();
                if (spin)
                {
                    _spinning = true;
                    _spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1))
                        { RepeatBehavior = RepeatBehavior.Forever });
                }
            }
            AutomationProperties.SetItemStatus(this, state.IsIndeterminate ? "Busy" : $"{_fraction:P0}");
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double radius = Math.Min(ActualWidth, ActualHeight) / 2 - 2;
            if (radius <= 0 || _fraction <= 0) return;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            var pen = new Pen(Foreground, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            if (_fraction == 1) { dc.DrawEllipse(null, pen, center, radius, radius); return; }
            _spin.CenterX = center.X;
            _spin.CenterY = center.Y;
            var path = new StreamGeometry();
            using (var g = path.Open())
            {
                var angle = Math.Tau * _fraction;
                g.BeginFigure(new Point(center.X, center.Y - radius), false, false);
                g.ArcTo(new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle)),
                    new Size(radius, radius), 0, _fraction > 0.5, SweepDirection.Clockwise, true, false);
            }
            dc.PushTransform(_spin);
            dc.DrawGeometry(null, pen, path);
            dc.Pop();
        }
    }
}

public sealed record InfoBadgeElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public int? Value { get; init; }
    public string? Icon { get; init; }
    public override IReadOnlyList<Element> Children => Icon is { } symbol ? [Factories.Icon(symbol)] :
        Value is { } number ? [Caption(number.ToString()).Foreground(Brushes.White)] : [];
    internal override FrameworkElement Create() => new Border { CornerRadius = new(14), Background = SystemColors.HighlightBrush };
    internal override void Patch(FrameworkElement control, Element? previous) =>
        ((Border)control).Padding = new Thickness(5, Value is null && Icon is null ? 5 : 1, 5, Value is null && Icon is null ? 5 : 1);
}

public sealed record PersonPictureElement : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public string? DisplayName { get; init; }
    public string? Initials { get; init; }
    public string? ProfilePicture { get; init; }
    public bool IsGroup { get; init; }
    public int BadgeNumber { get; init; }
    public override IReadOnlyList<Element> Children
    {
        get
        {
            var text = Initials ?? string.Concat((DisplayName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Select(word => char.ToUpperInvariant(word[0])));
            Element person = ProfilePicture is not null ? Ellipse().Fill(new ImageBrush(new BitmapImage(new Uri(ProfilePicture, UriKind.RelativeOrAbsolute)))
                { Stretch = Stretch.UniformToFill }) : (IsGroup || text.Length == 0 ? (Element)Icon(IsGroup ? "People" : "Contact") : BodyStrong(text)).Center();
            return [Grid(new[] { GridSize.Star() }, new[] { GridSize.Star() }, person,
                BadgeNumber > 0 ? InfoBadge(BadgeNumber).HAlign(HorizontalAlignment.Right).VAlign(VerticalAlignment.Bottom) : null)];
        }
    }
    internal override FrameworkElement Create() => new Border { Background = SystemColors.ControlBrush, CornerRadius = new(1000) };
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (Modifiers.Width is null) control.Width = 48;
        if (Modifiers.Height is null) control.Height = 48;
        AutomationProperties.SetName(control, DisplayName ?? Initials ?? "");
    }
}

public enum InfoBarSeverity { Informational, Success, Warning, Error }
public sealed record InfoBarElement(string? Title = null, string? Message = null) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public InfoBarSeverity Severity { get; init; }
    public bool IsOpen { get; init; } = true;
    public bool IsClosable { get; init; } = true;
    public Element? Content { get; init; }
    public IconData? IconSource { get; init; }
    public string? ActionButtonContent { get; init; }
    public Action? OnActionButtonClick { get; init; }
    public Action? OnClosed { get; init; }
    internal sealed class Notice : Border
    {
        internal bool Dismissed;
        internal Action? Callback;
        internal void Dismiss()
        {
            if (Dismissed) return;
            Dismissed = true;
            Visibility = Visibility.Collapsed;
            Callback?.Invoke();
        }
    }

    public override IReadOnlyList<Element> Children => [Grid([GridSize.Star(), GridSize.Auto], [GridSize.Auto],
        VStack(4, HStack(6, IconSource is null ? null : Icon(IconSource), Title is null ? null : BodyStrong(Title)),
            Message is null ? null : Body(Message).TextWrapping(), Content,
            ActionButtonContent is null ? null : Button(ActionButtonContent, OnActionButtonClick)),
        IsClosable ? Button("×").AutomationName("Close").Grid(column: 1).VAlign(VerticalAlignment.Top)
            .Set(b => { b.Click -= Dismiss; b.Click += Dismiss; }) : null)];
    private static void Dismiss(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Parent is Grid { Parent: Notice n }) n.Dismiss();
    }
    internal override FrameworkElement Create() => new Notice { Padding = new Thickness(12), CornerRadius = new(6) };
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        var notice = (Notice)control;
        if (previous is not InfoBarElement old || old.IsOpen != IsOpen) notice.Dismissed = false;
        notice.Callback = OnClosed;
        notice.Visibility = IsOpen && !notice.Dismissed ? Modifiers.Visibility ?? Visibility.Visible : Visibility.Collapsed;
        notice.Background = (Severity switch
        {
            InfoBarSeverity.Error => Theme.SystemCriticalBackground,
            InfoBarSeverity.Warning => Theme.SystemCautionBackground,
            InfoBarSeverity.Success => Theme.SystemSuccessBackground,
            _ => Theme.SystemAttentionBackground
        }).Resolve(notice);
    }
    internal override void Release(FrameworkElement control) => ((Notice)control).Callback = null;
}

public static partial class Factories
{
    public static ProgressRingElement ProgressRing() => new();
    public static ProgressRingElement ProgressRing(double value) => new(value);
    public static InfoBarElement InfoBar(string? title = null, string? message = null) => new(title, message);
    public static InfoBadgeElement InfoBadge() => new();
    public static InfoBadgeElement InfoBadge(int value) => new() { Value = value };
    public static PersonPictureElement PersonPicture() => new();
}
public static partial class ElementExtensions
{
    public static ProgressRingElement IsActive(this ProgressRingElement el, bool active = true) => el with { IsActive = active };
    public static InfoBarElement Severity(this InfoBarElement el, InfoBarSeverity severity) => el with { Severity = severity };
    public static InfoBarElement Error(this InfoBarElement el) => el.Severity(InfoBarSeverity.Error);
    public static InfoBarElement Warning(this InfoBarElement el) => el.Severity(InfoBarSeverity.Warning);
    public static InfoBarElement Success(this InfoBarElement el) => el.Severity(InfoBarSeverity.Success);
    public static InfoBarElement Informational(this InfoBarElement el) => el.Severity(InfoBarSeverity.Informational);
    public static InfoBarElement IsClosable(this InfoBarElement el, bool closable = true) => el with { IsClosable = closable };
    public static InfoBarElement IconSource(this InfoBarElement el, IconData icon) => el with { IconSource = icon };
    public static InfoBarElement Content(this InfoBarElement el, Element content) => el with { Content = content };
    public static InfoBarElement ActionButtonClick(this InfoBarElement el, Action handler) => el with { OnActionButtonClick = handler };
    public static InfoBarElement Closed(this InfoBarElement el, Action handler) => el with { OnClosed = handler };
    public static PersonPictureElement DisplayName(this PersonPictureElement el, string name) => el with { DisplayName = name };
    public static PersonPictureElement Initials(this PersonPictureElement el, string initials) => el with { Initials = initials };
    public static PersonPictureElement ProfilePicture(this PersonPictureElement el, string uri) => el with { ProfilePicture = uri };
}
