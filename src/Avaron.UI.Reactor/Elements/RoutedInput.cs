using System.Windows;
using System.Windows.Input;

namespace Avaron.UI.Reactor;

/// <summary>Forwards Handled to the routed event that is currently being dispatched.</summary>
public abstract class RoutedInputEventArgs(EventArgs original) : EventArgs
{
    private bool _handled;
    public EventArgs Original { get; } = original ?? throw new ArgumentNullException(nameof(original));
    public object? OriginalSource => (Original as RoutedEventArgs)?.OriginalSource;
    public bool Handled
    {
        get => Original is RoutedEventArgs routed ? routed.Handled : _handled;
        set
        {
            if (Original is RoutedEventArgs routed) routed.Handled = value;
            else _handled = value;
        }
    }
}

public sealed class KeyRoutedEventArgs(KeyEventArgs original) : RoutedInputEventArgs(original)
{
    public KeyEventArgs Native => (KeyEventArgs)Original;
    public VirtualKey Key => (VirtualKey)KeyInterop.VirtualKeyFromKey(Native.Key == System.Windows.Input.Key.System
        ? Native.SystemKey : Native.Key);
    public VirtualKey OriginalKey => (VirtualKey)KeyInterop.VirtualKeyFromKey(Native.Key);
    public bool IsRepeat => Native.IsRepeat;
}

public class PointerRoutedEventArgs(EventArgs original) : RoutedInputEventArgs(original)
{
    public MouseEventArgs Native => Original as MouseEventArgs ??
        throw new InvalidOperationException("The event did not originate from a WPF pointing device.");
    public Point GetPosition(IInputElement? relativeTo) => Native.GetPosition(relativeTo);
    public VirtualKeyModifiers KeyModifiers => KeyboardAcceleratorData.ToVirtualModifiers(Keyboard.Modifiers);
    public int Delta => (Original as MouseWheelEventArgs)?.Delta ?? 0;
    public MouseButton? ChangedButton => (Original as MouseButtonEventArgs)?.ChangedButton;
    public PointerPoint GetCurrentPoint(IInputElement? relativeTo) =>
        new(GetPosition(relativeTo), new(Native.LeftButton == MouseButtonState.Pressed,
            Native.RightButton == MouseButtonState.Pressed, Native.MiddleButton == MouseButtonState.Pressed, Delta));
}

public readonly record struct PointerPoint(Point Position, PointerPointProperties Properties);
public readonly record struct PointerPointProperties(bool IsLeftButtonPressed, bool IsRightButtonPressed,
    bool IsMiddleButtonPressed, int MouseWheelDelta);

public sealed class TappedRoutedEventArgs(MouseButtonEventArgs original) : PointerRoutedEventArgs(original);
public sealed class DoubleTappedRoutedEventArgs(MouseButtonEventArgs original) : PointerRoutedEventArgs(original);
public sealed class RightTappedRoutedEventArgs(MouseButtonEventArgs original) : PointerRoutedEventArgs(original);
