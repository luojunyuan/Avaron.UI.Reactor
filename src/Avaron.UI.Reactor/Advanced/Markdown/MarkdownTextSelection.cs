using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Advanced.Markdown;

/// <summary>Options for semantic Markdown text selection.</summary>
public sealed record MarkdownTextSelectionOptions
{
    /// <summary>Called after a copy operation with the copied text and success state.</summary>
    public Action<string, bool>? OnCopyResult { get; init; }
}

/// <summary>
/// Message-bounded, opt-in semantic text selection for Markdown and custom content.
///
/// <para>
/// WPF does not expose selection on <see cref="TextBlock"/>. The wrappers in
/// this class retain the visual tree and register the visible text with the
/// nearest scope. The scope handles mouse and keyboard selection and performs
/// one clipboard write for the selected plain text.
/// </para>
/// </summary>
public static class MarkdownTextSelection
{
    /// <summary>Wrap the complete assembled message once.</summary>
    public static Element Scope(MarkdownTextSelectionOptions options, Element content)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(content);
        return Wrap(content, SelectionRole.Scope) with { Options = options };
    }

    /// <summary>
    /// Register exact visible plain text, with an explicit separator to the
    /// following surface. The separator after the final surface is omitted
    /// from copied text.
    /// </summary>
    public static Element Surface(string text, Element content, string separatorAfter = "\n")
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(separatorAfter);
        return Wrap(content, SelectionRole.Surface) with
        {
            Text = text,
            SeparatorAfter = separatorAfter,
        };
    }

    /// <summary>
    /// Include or exclude descendant surfaces without changing the app's
    /// visual rendering. Gates compose through nested wrappers.
    /// </summary>
    public static Element Visibility(bool isVisible, Element content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Wrap(content, SelectionRole.Visibility) with { IsVisible = isVisible };
    }

    private static MarkdownSelectionElement Wrap(Element content, SelectionRole role)
    {
        // A wrapper occupies the parent's layout slot. Move the slot-facing
        // properties to the wrapper and clear them on the child so margins,
        // grid placement and visibility are applied exactly once.
        var layout = content.Modifiers;
        bool hasLayout = layout.Margin is not null || layout.Width is not null ||
            layout.Height is not null || layout.MinWidth is not null ||
            layout.MinHeight is not null || layout.MaxWidth is not null ||
            layout.MaxHeight is not null || layout.HorizontalAlignment is not null ||
            layout.VerticalAlignment is not null || layout.Visibility is not null;
        bool hasPlacement = content.GridRow != 0 || content.GridColumn != 0 ||
            content.RowSpan != 1 || content.ColumnSpan != 1 ||
            content.CanvasLeft is not null || content.CanvasTop is not null;

        if (!hasLayout && !hasPlacement && content.Key is null)
            return new MarkdownSelectionElement(content, role);

        var innerLayout = layout with
        {
            Margin = null,
            Width = null,
            Height = null,
            MinWidth = null,
            MinHeight = null,
            MaxWidth = null,
            MaxHeight = null,
            HorizontalAlignment = null,
            VerticalAlignment = null,
            Visibility = null,
        };
        var inner = content with
        {
            Key = null,
            Modifiers = innerLayout,
            GridRow = 0,
            GridColumn = 0,
            RowSpan = 1,
            ColumnSpan = 1,
            CanvasLeft = null,
            CanvasTop = null,
        };
        return new MarkdownSelectionElement(inner, role)
        {
            Key = content.Key,
            Modifiers = layout,
            GridRow = content.GridRow,
            GridColumn = content.GridColumn,
            RowSpan = content.RowSpan,
            ColumnSpan = content.ColumnSpan,
            CanvasLeft = content.CanvasLeft,
            CanvasTop = content.CanvasTop,
        };
    }
}

internal enum SelectionRole
{
    Scope,
    Surface,
    Visibility,
}

internal sealed record MarkdownSelectionElement(Element Content, SelectionRole Role) : WpfElement
{
    internal MarkdownTextSelectionOptions? Options { get; init; }
    internal string Text { get; init; } = string.Empty;
    internal string SeparatorAfter { get; init; } = "\n";
    internal bool IsVisible { get; init; } = true;
    internal bool IsLink { get; init; }

    public override IReadOnlyList<Element> Children => [Content];

    internal override FrameworkElement Create() => Role == SelectionRole.Scope
        ? new MarkdownSelectionHost()
        : new MarkdownSelectionMarker();

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (Role == SelectionRole.Scope && control is MarkdownSelectionHost host)
        {
            host.Options = Options ?? new MarkdownTextSelectionOptions();
            host.InvalidateDocument();
        }
        else if (control is MarkdownSelectionMarker marker)
        {
            marker.Metadata = this;
            marker.InvalidateEnclosingScope();
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is MarkdownSelectionHost host)
            host.Detach();
        else if (control is MarkdownSelectionMarker marker)
            marker.Detach();
    }
}

/// <summary>Marker that keeps selection metadata next to the rendered content.</summary>
internal sealed class MarkdownSelectionMarker : Border
{
    private MarkdownSelectionHost? _owner;

    internal MarkdownSelectionElement Metadata { get; set; } = null!;

    internal MarkdownSelectionMarker()
    {
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _owner = FindScope(this);
        _owner?.Register(this);
        _owner?.InvalidateDocument();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _owner?.Unregister(this);
        _owner = null;
    }

    internal void Detach()
    {
        _owner?.Unregister(this);
        _owner = null;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
    }

    internal void InvalidateEnclosingScope()
    {
        (FindScope(this) ?? _owner)?.InvalidateDocument();
    }

    internal bool IsSelectionVisible
    {
        get
        {
            if (Metadata.Role != SelectionRole.Surface)
                return false;
            for (DependencyObject? current = this; current is not null;
                 current = ParentOf(current))
            {
                if (current is MarkdownSelectionMarker marker &&
                    marker.Metadata.Role == SelectionRole.Visibility &&
                    !marker.Metadata.IsVisible)
                    return false;
                // A custom renderer may return an explicit Surface from a
                // paragraph/link callback. The paragraph itself is annotated
                // afterwards, so keep the outer surface as the single visible
                // registration and avoid copying the nested replacement twice.
                if (current is MarkdownSelectionMarker nested &&
                    !ReferenceEquals(nested, this) &&
                    nested.Metadata.Role == SelectionRole.Surface)
                    return false;
                if (current is MarkdownSelectionHost && !ReferenceEquals(current, _owner))
                    return false;
            }
            return Visibility == Visibility.Visible && IsVisible;
        }
    }

    private static MarkdownSelectionHost? FindScope(DependencyObject node)
    {
        for (DependencyObject? current = ParentOf(node); current is not null;
             current = ParentOf(current))
            if (current is MarkdownSelectionHost host)
                return host;
        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject node) =>
        node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) :
        node is FrameworkContentElement content ? content.Parent :
        LogicalTreeHelper.GetParent(node);
}

/// <summary>
/// WPF selection host. It keeps the application's visual tree intact and
/// performs selection against the registered semantic surfaces.
/// </summary>
internal sealed class MarkdownSelectionHost : Grid
{
    private readonly List<MarkdownSelectionMarker> _surfaces = [];
    private bool _detached;
    private bool _dragging;
    private MarkdownSelectionMarker? _pressedSurface;
    private int _anchor;
    private int _caret;

    internal MarkdownTextSelectionOptions Options { get; set; } = new();

    internal MarkdownSelectionHost()
    {
        Focusable = true;
        Background = Brushes.Transparent;
        AddHandler(PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(OnMouseDown), true);
        AddHandler(PreviewMouseMoveEvent,
            new MouseEventHandler(OnMouseMove), true);
        AddHandler(PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(OnMouseUp), true);
        AddHandler(PreviewKeyDownEvent,
            new KeyEventHandler(OnKeyDown), true);
    }

    internal void Register(MarkdownSelectionMarker marker)
    {
        if (_detached || _surfaces.Contains(marker))
            return;
        _surfaces.Add(marker);
    }

    internal void Unregister(MarkdownSelectionMarker marker)
    {
        _surfaces.Remove(marker);
        ClampSelection();
    }

    internal void InvalidateDocument()
    {
        if (_detached)
            return;
        Dispatcher.BeginInvoke(new Action(ClampSelection),
            System.Windows.Threading.DispatcherPriority.DataBind);
    }

    private IReadOnlyList<MarkdownSelectionMarker> ActiveSurfaces() =>
        _surfaces.Where(static surface => surface.IsSelectionVisible).ToArray();

    private string DocumentText()
    {
        var surfaces = ActiveSurfaces();
        if (surfaces.Count == 0)
            return string.Empty;
        var text = new System.Text.StringBuilder();
        for (var i = 0; i < surfaces.Count; i++)
        {
            text.Append(surfaces[i].Metadata.Text);
            if (i + 1 < surfaces.Count)
                text.Append(surfaces[i].Metadata.SeparatorAfter);
        }
        return text.ToString();
    }

    private string SelectedText
    {
        get
        {
            var text = DocumentText();
            var start = Math.Clamp(Math.Min(_anchor, _caret), 0, text.Length);
            var end = Math.Clamp(Math.Max(_anchor, _caret), 0, text.Length);
            return text[start..end];
        }
    }

    private void ClampSelection()
    {
        var length = DocumentText().Length;
        _anchor = Math.Clamp(_anchor, 0, length);
        _caret = Math.Clamp(_caret, 0, length);
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs args)
    {
        if (_detached)
            return;
        var source = args.OriginalSource as DependencyObject;
        if (IsInteractive(source))
            return;
        var surface = FindSurface(source);
        if (surface is null || !surface.IsSelectionVisible)
            return;
        Focus();
        if (!Mouse.Capture(this)) return;
        _pressedSurface = surface;
        _anchor = SurfaceStart(surface) + OffsetAt(surface, args.GetPosition(surface));
        _caret = _anchor;
        _dragging = true;
        args.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs args)
    {
        if (!_dragging || _pressedSurface is null)
            return;
        // Mouse capture retargets events to the host, including when the
        // pointer has crossed to another paragraph. Hit-test actual layout.
        _caret = PositionAt(args.GetPosition(this), _pressedSurface);
        args.Handled = true;
    }

    private int PositionAt(Point position, MarkdownSelectionMarker fallback)
    {
        var surface = FindSurface(InputHitTest(position) as DependencyObject);
        if (surface is not { IsSelectionVisible: true })
            surface = fallback;
        return SurfaceStart(surface) + OffsetAt(surface, TranslatePoint(position, surface));
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = false;
        _pressedSurface = null;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs args)
    {
        if (!_dragging)
            return;
        _dragging = false;
        _pressedSurface = null;
        if (ReferenceEquals(Mouse.Captured, this))
            Mouse.Capture(null);
        args.Handled = true;
    }

    private void OnKeyDown(object sender, KeyEventArgs args)
    {
        if (_detached || !IsKeyboardFocused)
            return;
        var modifiers = Keyboard.Modifiers;
        if (modifiers.HasFlag(ModifierKeys.Control) && args.Key == Key.A)
        {
            SelectAll();
            args.Handled = true;
            return;
        }
        if (modifiers.HasFlag(ModifierKeys.Control) && args.Key == Key.C)
        {
            CopySelection(Clipboard.SetText);
            args.Handled = true;
            return;
        }

        var extend = modifiers.HasFlag(ModifierKeys.Shift);
        var moved = args.Key switch
        {
            Key.Left => MoveCaret(-1),
            Key.Right => MoveCaret(1),
            Key.Home => MoveTo(0),
            Key.End => MoveTo(DocumentText().Length),
            _ => false,
        };
        if (moved)
        {
            if (!extend)
                _anchor = _caret;
            args.Handled = true;
        }
    }

    private bool MoveCaret(int amount)
    {
        var before = _caret;
        var text = DocumentText();
        var boundaries = StringInfo.ParseCombiningCharacters(text);
        var index = Array.BinarySearch(boundaries, _caret);
        if (index < 0)
            index = ~index - (amount > 0 ? 1 : 0);
        index = Math.Clamp(index + amount, 0, boundaries.Length);
        _caret = index == boundaries.Length ? text.Length : boundaries[index];
        return before != _caret;
    }

    private bool MoveTo(int offset)
    {
        var before = _caret;
        _caret = Math.Clamp(offset, 0, DocumentText().Length);
        return before != _caret;
    }

    private void SelectAll()
    {
        _anchor = 0;
        _caret = DocumentText().Length;
    }

    private void CopySelection(Action<string> writeText)
    {
        var text = SelectedText;
        if (text.Length == 0)
            return;
        bool success;
        try
        {
            writeText(text);
            success = true;
        }
        catch (Exception ex) when (ex is ExternalException or UnauthorizedAccessException or InvalidOperationException)
        {
            success = false;
        }
        Options.OnCopyResult?.Invoke(text, success);
    }

    private int SurfaceStart(MarkdownSelectionMarker target)
    {
        var result = 0;
        foreach (var surface in ActiveSurfaces())
        {
            if (ReferenceEquals(surface, target))
                return result;
            result += surface.Metadata.Text.Length + surface.Metadata.SeparatorAfter.Length;
        }
        return result;
    }

    private static int OffsetAt(MarkdownSelectionMarker surface, Point point)
    {
        var text = surface.Metadata.Text;
        if (text.Length == 0)
            return 0;
        var width = surface.ActualWidth;
        if (width <= 0)
            return 0;
        var boundaries = StringInfo.ParseCombiningCharacters(text);
        int index = (int)Math.Round(Math.Clamp(point.X / width, 0, 1) * boundaries.Length);
        return index == boundaries.Length ? text.Length : boundaries[index];
    }

    private static bool IsInteractive(DependencyObject? source)
    {
        for (DependencyObject? current = source; current is not null; current = ParentOf(current))
            if (current is ButtonBase or TextBoxBase or Hyperlink or MarkdownSelectionMarker { Metadata.IsLink: true })
                return true;
        return false;
    }

    private MarkdownSelectionMarker? FindSurface(DependencyObject? source)
    {
        for (DependencyObject? current = source; current is not null;
             current = ParentOf(current))
        {
            if (current is MarkdownSelectionMarker marker && _surfaces.Contains(marker))
                return marker;
            if (current is MarkdownSelectionHost host && !ReferenceEquals(host, this))
                return null;
        }
        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject node) =>
        node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) :
        node is FrameworkContentElement content ? content.Parent :
        LogicalTreeHelper.GetParent(node);

    internal void Detach()
    {
        if (_detached)
            return;
        _detached = true;
        _surfaces.Clear();
        if (ReferenceEquals(Mouse.Captured, this))
            Mouse.Capture(null);
        RemoveHandler(PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(OnMouseDown));
        RemoveHandler(PreviewMouseMoveEvent,
            new MouseEventHandler(OnMouseMove));
        RemoveHandler(PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(OnMouseUp));
        RemoveHandler(PreviewKeyDownEvent,
            new KeyEventHandler(OnKeyDown));
    }
}
