using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;

namespace Avaron.UI.Reactor.Hosting;

public enum TaskbarProgressState { None, Indeterminate, Normal, Paused, Error }

public sealed class TaskbarProgress
{
    private readonly TaskbarItemInfo _native;

    internal TaskbarProgress(TaskbarItemInfo native) => _native = native;

    public TaskbarProgressState State
    {
        get => _native.ProgressState switch
        {
            TaskbarItemProgressState.Indeterminate => TaskbarProgressState.Indeterminate,
            TaskbarItemProgressState.Normal => TaskbarProgressState.Normal,
            TaskbarItemProgressState.Paused => TaskbarProgressState.Paused,
            TaskbarItemProgressState.Error => TaskbarProgressState.Error,
            _ => TaskbarProgressState.None
        };
        set
        {
            _native.ProgressState = value switch
            {
                TaskbarProgressState.None => TaskbarItemProgressState.None,
                TaskbarProgressState.Indeterminate => TaskbarItemProgressState.Indeterminate,
                TaskbarProgressState.Normal => TaskbarItemProgressState.Normal,
                TaskbarProgressState.Paused => TaskbarItemProgressState.Paused,
                TaskbarProgressState.Error => TaskbarItemProgressState.Error,
                _ => throw new ArgumentOutOfRangeException(nameof(value))
            };
            if (value == TaskbarProgressState.None) _native.ProgressValue = 0;
        }
    }

    public double Value
    {
        get => _native.ProgressValue;
        set
        {
            if (!(value >= 0 && value <= 1)) throw new ArgumentOutOfRangeException(nameof(value));
            if (State == TaskbarProgressState.None) State = TaskbarProgressState.Normal;
            _native.ProgressValue = value;
        }
    }

    public void Clear() => State = TaskbarProgressState.None;
}

public sealed class TaskbarOverlay
{
    private readonly TaskbarItemInfo _native;
    private WindowIcon? _icon;
    private string? _accessibleDescription;

    internal TaskbarOverlay(TaskbarItemInfo native) => _native = native;

    public WindowIcon? Icon
    {
        get { _native.VerifyAccess(); return _icon; }
        set
        {
            _native.Overlay = value is { IsResource: false } ? value.Image : null;
            _icon = value;
        }
    }

    public string? AccessibleDescription
    {
        get { _native.VerifyAccess(); return _accessibleDescription; }
        set { _native.VerifyAccess(); _accessibleDescription = value; }
    }
}

public sealed record ThumbnailToolbarButton(
    string Id, WindowIcon Icon, string Tooltip, Action OnClick,
    bool IsEnabled = true, bool IsVisible = true, bool DismissOnClick = false);

public sealed class TaskbarItem
{
    private readonly TaskbarItemInfo _native = new();
    private bool _closed;
    private string? _description;

    internal TaskbarItem(Window window)
    {
        window.TaskbarItemInfo = _native;
        Progress = new(_native);
        Overlay = new(_native);
    }

    public TaskbarProgress Progress { get; }
    public TaskbarOverlay Overlay { get; }

    public string? Description
    {
        get { _native.VerifyAccess(); return _description; }
        set
        {
            _native.Description = value ?? "";
            _description = value;
        }
    }

    public void SetThumbnailToolbar(IReadOnlyList<ThumbnailToolbarButton> buttons)
    {
        _native.VerifyAccess();
        ObjectDisposedException.ThrowIf(_closed, typeof(ReactorWindow));
        ArgumentNullException.ThrowIfNull(buttons);
        if (buttons.Count > 7) throw new ArgumentException("The thumbnail toolbar supports at most seven buttons.", nameof(buttons));

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var nativeButtons = new ThumbButtonInfoCollection();
        foreach (var button in buttons)
        {
            if (button is null || string.IsNullOrWhiteSpace(button.Id) || !ids.Add(button.Id) || button.OnClick is null)
                throw new ArgumentException("Each button must have a unique non-empty ID and a click action.", nameof(buttons));

            nativeButtons.Add(new ThumbButtonInfo
            {
                ImageSource = button.Icon is { IsResource: false } ? button.Icon.Image : null,
                Description = button.Tooltip is { Length: > 259 } tip ? tip[..259] : button.Tooltip ?? "",
                IsEnabled = button.IsEnabled,
                Visibility = button.IsVisible ? Visibility.Visible : Visibility.Hidden,
                DismissWhenClicked = button.DismissOnClick,
                Command = new ThumbnailCommand(button.OnClick)
            });
        }
        _native.ThumbButtonInfos = nativeButtons;
    }

    public void ClearThumbnailToolbar()
    {
        _native.VerifyAccess();
        if (!_closed) _native.ThumbButtonInfos = new ThumbButtonInfoCollection();
    }

    internal void Close()
    {
        ClearThumbnailToolbar();
        Progress.Clear();
        Overlay.Icon = null;
        _closed = true;
    }

    private sealed class ThumbnailCommand(Action click) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => click();
    }
}

public static class Taskbar
{
    public static bool IsSupported => OperatingSystem.IsWindows();
    public static void SetOverlayIcon(ReactorWindow window, WindowIcon? icon)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.TaskbarItem.Overlay.Icon = icon;
    }

    public static void SetProgress(ReactorWindow window, double value)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.TaskbarItem.Progress.Value = value;
    }
}
