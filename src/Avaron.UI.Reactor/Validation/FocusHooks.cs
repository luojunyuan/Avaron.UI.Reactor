using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Avaron.UI.Reactor;

/// <summary>Stable focus registration metadata attached to an element.</summary>
public sealed record FocusAttached(string FieldName, FocusManager Manager, bool AutoFocus = false);

/// <summary>Manages ordered focus targets for a form.</summary>
public class FocusManager
{
    private readonly List<string> _fieldOrder = [];
    private readonly Dictionary<string, FrameworkElement> _controls = new(StringComparer.Ordinal);
    private Action? _onSubmit;

    public IReadOnlyList<string> Fields => _fieldOrder;

    public void Register(string fieldName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        if (!_fieldOrder.Contains(fieldName, StringComparer.Ordinal)) _fieldOrder.Add(fieldName);
    }

    public void SetControl(string fieldName, FrameworkElement control)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(control);
        _controls[fieldName] = control;
    }

    internal void ClearControl(string fieldName, FrameworkElement control)
    {
        if (_controls.TryGetValue(fieldName, out var current) && ReferenceEquals(current, control))
            _controls.Remove(fieldName);
    }

    public void SetSubmitHandler(Action handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _onSubmit = handler;
    }

    public void FocusField(string fieldName)
    {
        if (!_controls.TryGetValue(fieldName, out var control)) return;
        if (control.IsLoaded) _ = control.Focus();
        else
        {
            RoutedEventHandler? loaded = null;
            loaded = (_, _) => { control.Loaded -= loaded; _ = control.Focus(); };
            control.Loaded += loaded;
        }
    }

    public void FocusFirst(IReadOnlyList<string> fieldNames)
    {
        ArgumentNullException.ThrowIfNull(fieldNames);
        foreach (var field in fieldNames)
            if (_controls.ContainsKey(field)) { FocusField(field); return; }
    }

    public void FocusNext(string? currentField = null)
    {
        if (_fieldOrder.Count == 0) return;
        if (currentField is null) { FocusField(_fieldOrder[0]); return; }
        var index = _fieldOrder.IndexOf(currentField);
        if (index < 0) return;
        if (index + 1 < _fieldOrder.Count) FocusField(_fieldOrder[index + 1]);
        else _onSubmit?.Invoke();
    }

    public void FocusPrevious(string? currentField = null)
    {
        if (_fieldOrder.Count == 0) return;
        if (currentField is null) { FocusField(_fieldOrder[^1]); return; }
        var index = _fieldOrder.IndexOf(currentField);
        if (index > 0) FocusField(_fieldOrder[index - 1]);
    }

    public bool IsLastField(string fieldName) =>
        _fieldOrder.Count > 0 && string.Equals(_fieldOrder[^1], fieldName, StringComparison.Ordinal);

    public bool IsFirstField(string fieldName) =>
        _fieldOrder.Count > 0 && string.Equals(_fieldOrder[0], fieldName, StringComparison.Ordinal);

    public void Clear()
    {
        _fieldOrder.Clear();
        _controls.Clear();
    }
}

public static class FocusExtensions
{
    /// <summary>Registers a WPF text box with a focus manager.</summary>
    public static TextBoxElement Focus(this TextBoxElement element, FocusManager fm,
        string fieldName, bool autoFocus = false) =>
        element.FocusMeta(fm, fieldName, autoFocus);

    public static T FocusMeta<T>(this T element, FocusManager manager,
        string fieldName, bool autoFocus = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        manager.Register(fieldName);
        return element with
        {
            FocusMetadata = new FocusAttached(fieldName, manager, autoFocus),
            Mounted = element.Mounted + (control =>
            {
                manager.SetControl(fieldName, control);
                if (autoFocus) FocusWhenLoaded(control);
            }),
            Unmounted = element.Unmounted + (control => manager.ClearControl(fieldName, control)),
        };
    }

    public static FocusAttached? GetFocus<T>(this T element) where T : Element =>
        element.FocusMetadata;

    private static void FocusWhenLoaded(FrameworkElement control)
    {
        if (control.IsLoaded) { _ = control.Focus(); return; }
        RoutedEventHandler? loaded = null;
        loaded = (_, _) => { control.Loaded -= loaded; _ = control.Focus(); };
        control.Loaded += loaded;
    }
}

/// <summary>Live region handle for screen-reader announcements.</summary>
public sealed class AnnounceHandle
{
    private TextBlock? _region;
    private string? _pending;
    private bool _pendingAssertive;

    public AnnounceHandle()
    {
        Region = new AnnounceRegionElement(this);
    }

    /// <summary>Zero-sized element that should be included in the rendered tree.</summary>
    public Element Region { get; }

    internal void Attach(TextBlock region)
    {
        _region = region;
        if (_pending is { } message)
        {
            var assertive = _pendingAssertive;
            _pending = null;
            AnnounceCore(message, assertive);
        }
    }

    internal void Detach(TextBlock region)
    {
        if (ReferenceEquals(_region, region))
            _region = null;
    }

    public void Announce(string message) => Announce(message, false);

    public void Announce(string message, bool assertive)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.Length == 0) return;
        var region = _region;
        if (region is null)
        {
            _pending = message;
            _pendingAssertive = assertive;
            return;
        }
        if (region.Dispatcher.CheckAccess()) AnnounceCore(message, assertive);
        else region.Dispatcher.BeginInvoke(() => AnnounceCore(message, assertive), DispatcherPriority.DataBind);
    }

    private void AnnounceCore(string message, bool assertive)
    {
        var region = _region;
        if (region is null) { _pending = message; _pendingAssertive = assertive; return; }
        AutomationProperties.SetLiveSetting(region,
            assertive ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
        region.Text = string.Empty;
        region.Text = message;
        var peer = UIElementAutomationPeer.CreatePeerForElement(region);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}

internal sealed record AnnounceRegionElement(AnnounceHandle Handle) : WpfElement
{
    internal override FrameworkElement Create() => new TextBlock
    {
        Width = 0, Height = 0, Visibility = Visibility.Collapsed,
        IsHitTestVisible = false,
    };

    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (control is TextBlock textBlock)
        {
            AutomationProperties.SetLiveSetting(textBlock, AutomationLiveSetting.Polite);
            Handle.Attach(textBlock);
        }
    }

    internal override void Release(FrameworkElement control)
    {
        if (control is TextBlock textBlock)
            Handle.Detach(textBlock);
    }
}

public static class UseFocusExtensions
{
    public static FocusManager UseFocus(this RenderContext context)
    {
        var (manager, _) = context.UseState(new FocusManager());
        return manager;
    }

    public static FocusManager UseFocus(this Component component) =>
        component.HookContext.UseFocus();
}

public static class UseAnnounceExtensions
{
    public static AnnounceHandle UseAnnounce(this RenderContext context)
    {
        var (handle, _) = context.UseState(new AnnounceHandle());
        return handle;
    }

    public static AnnounceHandle UseAnnounce(this Component component) =>
        component.HookContext.UseAnnounce();
}
