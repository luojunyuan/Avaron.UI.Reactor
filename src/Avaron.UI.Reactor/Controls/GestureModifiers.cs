using System.Runtime.CompilerServices;
using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Avaron.UI.Reactor.Input
{

/// <summary>Phase reported by a continuous gesture.</summary>
public enum GesturePhase { Began, Changed, Ended, Cancelled }

public enum PanAxis { Both, Horizontal, Vertical }

public readonly record struct PanGesture(
    Point Translation, Point Delta, Point Velocity, Point Position,
    Point StartPosition, GesturePhase Phase, bool IsInertial);

public readonly record struct PinchGesture(
    double Scale, double ScaleDelta, Point Center, GesturePhase Phase, bool IsInertial);

public readonly record struct RotateGesture(
    double Angle, double AngleDelta, Point Center, GesturePhase Phase, bool IsInertial);

public readonly record struct LongPressGesture(Point Position, TimeSpan Duration, GesturePhase Phase);

public enum DragOperations { None = 0, Copy = 1, Move = 2, Link = 4, All = Copy | Move | Link }

public readonly record struct DragEndContext(DragOperations Operation);

/// <summary>A payload that can be placed on a WPF drag data object.</summary>
public sealed class DragData
{
    private DragData(object? payload) => Payload = payload;
    public object? Payload { get; }
    public static DragData Typed<T>(T value) => new(value);
    public static DragData Empty() => new(null);
    public bool TryGetTypedPayload<T>(out T payload)
    {
        if (Payload is T value) { payload = value; return true; }
        payload = default!;
        return false;
    }
}

/// <summary>Arguments delivered to a WPF drop target.</summary>
public sealed class DragTargetArgs
{
    internal DragTargetArgs(DragData data, Point position, DragOperations allowedOperations, FrameworkElement target)
    {
        Data = data;
        Position = position;
        AllowedOperations = allowedOperations;
        Target = target;
    }
    public DragData Data { get; }
    public Point Position { get; }
    public DragOperations AllowedOperations { get; }
    public DragOperations AcceptedOperation { get; set; }
    public FrameworkElement Target { get; }
}

public sealed record PanGestureConfig(Action<PanGesture> OnChanged)
{
    public Action<PanGesture>? OnBegan { get; init; }
    public Action<PanGesture>? OnEnded { get; init; }
    public Action<PanGesture>? OnCancelled { get; init; }
    public double MinimumDistance { get; init; }
    public PanAxis Axis { get; init; } = PanAxis.Both;
    public bool WithInertia { get; init; }
}

public sealed record PinchGestureConfig(Action<PinchGesture> OnChanged)
{
    public Action<PinchGesture>? OnBegan { get; init; }
    public Action<PinchGesture>? OnEnded { get; init; }
    public Action<PinchGesture>? OnCancelled { get; init; }
    public bool WithInertia { get; init; }
}

public sealed record RotateGestureConfig(Action<RotateGesture> OnChanged)
{
    public Action<RotateGesture>? OnBegan { get; init; }
    public Action<RotateGesture>? OnEnded { get; init; }
    public Action<RotateGesture>? OnCancelled { get; init; }
    public bool WithInertia { get; init; }
}

public sealed record LongPressGestureConfig(Action<LongPressGesture> OnTriggered)
{
    public TimeSpan MinimumDuration { get; init; } = TimeSpan.FromMilliseconds(500);
    public double CancelDistance { get; init; } = 10;
    public bool EnableMouseEmulation { get; init; }
}

public sealed record DragSourceConfig(Func<DragData> GetData)
{
    public DragOperations? AllowedOperations { get; init; }
    public Action<DragEndContext>? OnEnd { get; init; }
    public Func<bool>? CanDrag { get; init; }
}

public sealed record DropTargetConfig
{
    public Action<DragTargetArgs>? OnDrop { get; init; }
    public Action<DragTargetArgs>? OnDragEnter { get; init; }
    public Action<DragTargetArgs>? OnDragOver { get; init; }
    public Action<DragTargetArgs>? OnDragLeave { get; init; }
    public Action<DragTargetArgs>? TypedDrop { get; init; }
    public DragOperations AcceptedOperations { get; init; } = DragOperations.All;
}

}

namespace Avaron.UI.Reactor
{

using Avaron.UI.Reactor.Input;

/// <summary>
/// WPF gesture and drag/drop modifiers. The recognizers are kept in a weak table
/// so immutable element updates replace callbacks without adding duplicate native
/// event handlers.
/// </summary>
public static class GestureModifiers
{
    private static readonly ConditionalWeakTable<FrameworkElement, GestureState> States = new();

    public static T OnPan<T>(this T element,
        Action<PanGesture> onChanged,
        Action<PanGesture>? onEnded = null,
        Action<PanGesture>? onBegan = null,
        Action<PanGesture>? onCancelled = null,
        double minimumDistance = 0,
        PanAxis axis = PanAxis.Both,
        bool withInertia = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        return Configure(element, state => state.Pan = new PanGestureConfig(onChanged)
        {
            OnEnded = onEnded, OnBegan = onBegan, OnCancelled = onCancelled,
            MinimumDistance = Math.Max(0, minimumDistance), Axis = axis, WithInertia = withInertia,
        });
    }

    public static T OnPinch<T>(this T element,
        Action<PinchGesture> onChanged,
        Action<PinchGesture>? onEnded = null,
        Action<PinchGesture>? onBegan = null,
        Action<PinchGesture>? onCancelled = null,
        bool withInertia = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        return Configure(element, state => state.Pinch = new PinchGestureConfig(onChanged)
        { OnEnded = onEnded, OnBegan = onBegan, OnCancelled = onCancelled, WithInertia = withInertia });
    }

    public static T OnRotate<T>(this T element,
        Action<RotateGesture> onChanged,
        Action<RotateGesture>? onEnded = null,
        Action<RotateGesture>? onBegan = null,
        Action<RotateGesture>? onCancelled = null,
        bool withInertia = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        return Configure(element, state => state.Rotate = new RotateGestureConfig(onChanged)
        { OnEnded = onEnded, OnBegan = onBegan, OnCancelled = onCancelled, WithInertia = withInertia });
    }

    public static T OnLongPress<T>(this T element,
        Action<LongPressGesture> onTriggered,
        TimeSpan? minimumDuration = null,
        double cancelDistance = 10,
        bool enableMouseEmulation = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onTriggered);
        return Configure(element, state => state.LongPress = new LongPressGestureConfig(onTriggered)
        {
            MinimumDuration = minimumDuration.GetValueOrDefault(TimeSpan.FromMilliseconds(500)),
            CancelDistance = Math.Max(0, cancelDistance), EnableMouseEmulation = enableMouseEmulation,
        });
    }

    public static T OnLongPress<T>(this T element, Action onTriggered,
        TimeSpan? minimumDuration = null, double cancelDistance = 10,
        bool enableMouseEmulation = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onTriggered);
        return element.OnLongPress(
            gesture => { if (gesture.Phase == GesturePhase.Began) onTriggered(); },
            minimumDuration, cancelDistance, enableMouseEmulation);
    }

    public static T OnDragStart<T, TPayload>(this T element,
        Func<TPayload> getPayload, DragOperations? allowedOperations = null,
        Action<DragEndContext>? onEnd = null) where T : Element
    {
        ArgumentNullException.ThrowIfNull(getPayload);
        return Configure(element, state => state.DragSource = new DragSourceConfig(
            () => DragData.Typed(getPayload())) { AllowedOperations = allowedOperations, OnEnd = onEnd });
    }

    public static T OnDragStart<T>(this T element,
        Func<DragData> getData, DragOperations? allowedOperations = null,
        Action<DragEndContext>? onEnd = null) where T : Element
    {
        ArgumentNullException.ThrowIfNull(getData);
        return Configure(element, state => state.DragSource = new DragSourceConfig(getData)
        { AllowedOperations = allowedOperations, OnEnd = onEnd });
    }

    public static T DraggableWhen<T>(this T element, Func<bool> canDrag) where T : Element
    {
        ArgumentNullException.ThrowIfNull(canDrag);
        return Configure(element, state =>
        {
            var current = state.DragSource ?? new DragSourceConfig(DragData.Empty);
            state.DragSource = current with { CanDrag = canDrag };
        });
    }

    public static T OnDrop<T, TPayload>(this T element, Action<TPayload> onDrop,
        DragOperations acceptedOps = DragOperations.All) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onDrop);
        return Configure(element, state =>
        {
            state.DropTarget = (state.DropTarget ?? new DropTargetConfig()) with
            {
                AcceptedOperations = acceptedOps,
                TypedDrop = args =>
                {
                    if (args.Data.TryGetTypedPayload<TPayload>(out var payload))
                    {
                        onDrop(payload);
                        if (args.AcceptedOperation == DragOperations.None)
                            args.AcceptedOperation = Negotiate(args.AllowedOperations, acceptedOps);
                    }
                },
            };
        });
    }

    public static T OnDrop<T>(this T element, Action<DragTargetArgs> onDrop,
        DragOperations acceptedOps = DragOperations.All) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onDrop);
        return Configure(element, state => state.DropTarget = (state.DropTarget ?? new DropTargetConfig()) with
        { OnDrop = onDrop, AcceptedOperations = acceptedOps });
    }

    public static T OnDragEnter<T>(this T element, Action<DragTargetArgs> handler) where T : Element =>
        Configure(element, state => state.DropTarget = (state.DropTarget ?? new DropTargetConfig()) with { OnDragEnter = handler });
    public static T OnDragOver<T>(this T element, Action<DragTargetArgs> handler) where T : Element =>
        Configure(element, state => state.DropTarget = (state.DropTarget ?? new DropTargetConfig()) with { OnDragOver = handler });
    public static T OnDragLeave<T>(this T element, Action<DragTargetArgs> handler) where T : Element =>
        Configure(element, state => state.DropTarget = (state.DropTarget ?? new DropTargetConfig()) with { OnDragLeave = handler });

    private static T Configure<T>(T element, Action<GestureState> update) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        var first = !element.OnRemoved.ContainsKey(States);
        return element with
        {
            Configure = element.Configure + (control =>
            {
                var state = States.GetValue(control, static _ => new GestureState());
                if (first) state.ResetCallbacks();
                update(state);
                state.Attach(control);
            }),
            OnRemoved = element.OnRemoved.SetItem(States, control =>
            {
                if (States.TryGetValue(control, out var state)) state.Detach(control);
            })
        };
    }

    private static DragOperations Negotiate(DragOperations allowed, DragOperations accepted)
    {
        var common = allowed & accepted;
        if ((common & DragOperations.Move) != 0) return DragOperations.Move;
        if ((common & DragOperations.Copy) != 0) return DragOperations.Copy;
        if ((common & DragOperations.Link) != 0) return DragOperations.Link;
        return DragOperations.None;
    }

    private sealed class GestureState
    {
        internal PanGestureConfig? Pan;
        internal PinchGestureConfig? Pinch;
        internal RotateGestureConfig? Rotate;
        internal LongPressGestureConfig? LongPress;
        internal DragSourceConfig? DragSource;
        internal DropTargetConfig? DropTarget;
        private bool _attached;
        private bool _panActive;
        private Point _panStart, _panLast;
        private DateTime _panLastTime;
        private readonly Dictionary<int, Point> _touches = [];
        private double _pinchStartDistance, _pinchLastScale, _rotateStartAngle, _rotateLastAngle;
        private bool _multiActive;
        private DateTime _longPressStart;
        private Point _longPressPosition;
        private DispatcherTimer? _longPressTimer;
        private bool _longPressTriggered;
        private bool _dragStarted;
        private Point _dragStart;

        internal void ResetCallbacks()
        {
            Pan = null;
            Pinch = null;
            Rotate = null;
            LongPress = null;
            DragSource = null;
            DropTarget = null;
        }

        internal void Attach(FrameworkElement control)
        {
            if (_attached)
            {
                // Chained modifiers update the same state in separate ConfigureNative
                // actions. Reflect a drop target added after the first action.
                control.AllowDrop = DropTarget is not null;
                return;
            }
            _attached = true;
            control.MouseLeftButtonDown += MouseDown;
            control.MouseMove += MouseMove;
            control.MouseLeftButtonUp += MouseUp;
            control.LostMouseCapture += LostCapture;
            control.TouchDown += TouchDown;
            control.TouchMove += TouchMove;
            control.TouchUp += TouchUp;
            control.AllowDrop = DropTarget is not null;
            control.DragEnter += DragEnter;
            control.DragOver += DragOver;
            control.DragLeave += DragLeave;
            control.Drop += Drop;
        }

        internal void Detach(FrameworkElement control)
        {
            if (!_attached) return;
            _attached = false;
            CancelLongPress();
            if (control.IsMouseCaptured) control.ReleaseMouseCapture();
            control.MouseLeftButtonDown -= MouseDown;
            control.MouseMove -= MouseMove;
            control.MouseLeftButtonUp -= MouseUp;
            control.LostMouseCapture -= LostCapture;
            control.TouchDown -= TouchDown;
            control.TouchMove -= TouchMove;
            control.TouchUp -= TouchUp;
            control.DragEnter -= DragEnter;
            control.DragOver -= DragOver;
            control.DragLeave -= DragLeave;
            control.Drop -= Drop;
            control.AllowDrop = false;
            States.Remove(control);
        }

        private void MouseDown(object? sender, MouseButtonEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            var point = args.GetPosition(control);
            _dragStart = point;
            _dragStarted = false;
            if (Pan is not null)
            {
                _panStart = _panLast = point;
                _panLastTime = DateTime.UtcNow;
                _panActive = false;
                control.CaptureMouse();
            }
            if (LongPress is { EnableMouseEmulation: true })
            {
                _longPressStart = DateTime.UtcNow;
                _longPressPosition = point;
                _longPressTriggered = false;
                _longPressTimer = new DispatcherTimer(DispatcherPriority.Input, control.Dispatcher)
                { Interval = LongPress.MinimumDuration };
                _longPressTimer.Tick += LongPressTick;
                _longPressTimer.Start();
            }
            args.Handled = Pan is not null || LongPress is not null || DragSource is not null;
        }

        private void MouseMove(object? sender, MouseEventArgs args)
        {
            if (sender is not FrameworkElement control || args.LeftButton != MouseButtonState.Pressed) return;
            var point = args.GetPosition(control);
            if (LongPress is not null && !_longPressTriggered && (point - _longPressPosition).Length > LongPress.CancelDistance)
                CancelLongPress();
            if (DragSource is { } source && !_dragStarted && (point - _dragStart).Length >= 4 &&
                (source.CanDrag?.Invoke() ?? true))
            {
                _dragStarted = true;
                var data = new DataObject(typeof(DragData), source.GetData());
                var effects = ToEffects(source.AllowedOperations ?? DragOperations.All);
                var result = DragDrop.DoDragDrop(control, data, effects);
                source.OnEnd?.Invoke(new DragEndContext(FromEffects(result)));
                return;
            }
            if (Pan is null || !control.IsMouseCaptured) return;
            var total = point - _panStart;
            if (!_panActive)
            {
                var distance = Pan.Axis switch
                {
                    PanAxis.Horizontal => Math.Abs(total.X),
                    PanAxis.Vertical => Math.Abs(total.Y),
                    _ => total.Length,
                };
                if (distance < Pan.MinimumDistance) return;
                _panActive = true;
                var began = SnapshotPan(point, new Vector(), GesturePhase.Began);
                Pan.OnBegan?.Invoke(began);
            }
            var delta = point - _panLast;
            var elapsed = Math.Max(0.001, (DateTime.UtcNow - _panLastTime).TotalSeconds);
            var velocity = new Vector(delta.X / elapsed, delta.Y / elapsed);
            _panLast = point;
            _panLastTime = DateTime.UtcNow;
            Pan.OnChanged(SnapshotPan(point, delta, GesturePhase.Changed, velocity));
        }

        private void MouseUp(object? sender, MouseButtonEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            CancelLongPress(false);
            if (Pan is { } pan && _panActive)
            {
                var point = args.GetPosition(control);
                pan.OnEnded?.Invoke(SnapshotPan(point, new Vector(), GesturePhase.Ended));
            }
            _panActive = false;
            if (control.IsMouseCaptured) control.ReleaseMouseCapture();
        }

        private void LostCapture(object sender, MouseEventArgs args)
        {
            CancelLongPress();
            if (_panActive && Pan is { } pan)
                pan.OnCancelled?.Invoke(SnapshotPan(_panLast, new Vector(), GesturePhase.Cancelled));
            _panActive = false;
        }

        private PanGesture SnapshotPan(Point position, Vector delta, GesturePhase phase, Vector velocity = default)
        {
            var translation = position - _panStart;
            if (Pan?.Axis == PanAxis.Horizontal) { translation.Y = 0; delta.Y = 0; velocity.Y = 0; }
            else if (Pan?.Axis == PanAxis.Vertical) { translation.X = 0; delta.X = 0; velocity.X = 0; }
            return new PanGesture(
                new Point(translation.X, translation.Y),
                new Point(delta.X, delta.Y),
                new Point(velocity.X, velocity.Y),
                position, _panStart, phase, false);
        }

        private void LongPressTick(object? sender, EventArgs args)
        {
            if (LongPress is null) return;
            _longPressTriggered = true;
            _longPressTimer?.Stop();
            LongPress.OnTriggered(new LongPressGesture(_longPressPosition, DateTime.UtcNow - _longPressStart, GesturePhase.Began));
        }

        private void CancelLongPress(bool cancelled = true)
        {
            if (_longPressTimer is not null)
            {
                _longPressTimer.Stop();
                _longPressTimer.Tick -= LongPressTick;
                _longPressTimer = null;
            }
            if (_longPressTriggered && cancelled && LongPress is { } config)
                config.OnTriggered(new LongPressGesture(_longPressPosition, DateTime.UtcNow - _longPressStart, GesturePhase.Cancelled));
            else if (_longPressTriggered && !cancelled && LongPress is { } ended)
                ended.OnTriggered(new LongPressGesture(_longPressPosition, DateTime.UtcNow - _longPressStart, GesturePhase.Ended));
            _longPressTriggered = false;
        }

        private void TouchDown(object? sender, TouchEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            _touches[args.TouchDevice.Id] = args.GetTouchPoint(control).Position;
            if (_touches.Count == 2)
            {
                var pair = _touches.Values.Take(2).ToArray();
                _pinchStartDistance = _pinchLastScale = Distance(pair[0], pair[1]);
                _rotateStartAngle = _rotateLastAngle = Angle(pair[0], pair[1]);
                _multiActive = true;
                var center = Center(pair[0], pair[1]);
                Pinch?.OnBegan?.Invoke(new PinchGesture(1, 1, center, GesturePhase.Began, false));
                Rotate?.OnBegan?.Invoke(new RotateGesture(0, 0, center, GesturePhase.Began, false));
            }
        }

        private void TouchMove(object? sender, TouchEventArgs args)
        {
            if (sender is not FrameworkElement control || !_touches.ContainsKey(args.TouchDevice.Id)) return;
            _touches[args.TouchDevice.Id] = args.GetTouchPoint(control).Position;
            if (!_multiActive || _touches.Count < 2) return;
            var pair = _touches.Values.Take(2).ToArray();
            var distance = Distance(pair[0], pair[1]);
            var scale = _pinchStartDistance <= 0 ? 1 : distance / _pinchStartDistance;
            var center = Center(pair[0], pair[1]);
            Pinch?.OnChanged(new PinchGesture(scale, scale / Math.Max(.0001, _pinchLastScale), center, GesturePhase.Changed, false));
            _pinchLastScale = scale;
            var angle = Angle(pair[0], pair[1]);
            var delta = NormalizeAngle(angle - _rotateLastAngle);
            Rotate?.OnChanged(new RotateGesture(NormalizeAngle(angle - _rotateStartAngle), delta, center, GesturePhase.Changed, false));
            _rotateLastAngle = angle;
        }

        private void TouchUp(object? sender, TouchEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            _touches.Remove(args.TouchDevice.Id);
            if (_multiActive && _touches.Count < 2)
            {
                var center = _touches.Count == 1 ? _touches.Values.First() : new Point();
                Pinch?.OnEnded?.Invoke(new PinchGesture(_pinchLastScale, 1, center, GesturePhase.Ended, false));
                Rotate?.OnEnded?.Invoke(new RotateGesture(NormalizeAngle(_rotateLastAngle - _rotateStartAngle), 0, center, GesturePhase.Ended, false));
                _multiActive = false;
            }
        }

        private void DragEnter(object? sender, DragEventArgs args) => DispatchDrop(sender, args, static (state, value) => state.DropTarget?.OnDragEnter?.Invoke(value));
        private void DragOver(object? sender, DragEventArgs args) => DispatchDrop(sender, args, static (state, value) => state.DropTarget?.OnDragOver?.Invoke(value));
        private void DragLeave(object? sender, DragEventArgs args) => DispatchDrop(sender, args, static (state, value) => state.DropTarget?.OnDragLeave?.Invoke(value));
        private void Drop(object sender, DragEventArgs args)
        {
            if (sender is not FrameworkElement control || DropTarget is null) return;
            var value = MakeDropArgs(control, args);
            DropTarget.TypedDrop?.Invoke(value);
            DropTarget.OnDrop?.Invoke(value);
            args.Effects = ToEffects(value.AcceptedOperation == DragOperations.None
                ? Negotiate(value.AllowedOperations, DropTarget.AcceptedOperations)
                : value.AcceptedOperation);
            args.Handled = true;
        }

        private void DispatchDrop(object? sender, DragEventArgs args, Action<GestureState, DragTargetArgs> callback)
        {
            if (sender is not FrameworkElement control || DropTarget is null) return;
            var value = MakeDropArgs(control, args);
            callback(this, value);
            args.Effects = ToEffects(value.AcceptedOperation == DragOperations.None
                ? Negotiate(value.AllowedOperations, DropTarget.AcceptedOperations)
                : value.AcceptedOperation);
            args.Handled = true;
        }

        private static DragTargetArgs MakeDropArgs(FrameworkElement control, DragEventArgs args)
        {
            var data = args.Data.GetData(typeof(DragData)) as DragData ?? DragData.Empty();
            return new DragTargetArgs(data, args.GetPosition(control), FromEffects(args.AllowedEffects), control);
        }

        private static double Distance(Point a, Point b) => (a - b).Length;
        private static Point Center(Point a, Point b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        private static double Angle(Point a, Point b) => Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
        private static double NormalizeAngle(double angle) => angle > 180 ? angle - 360 : angle < -180 ? angle + 360 : angle;
        private static DragDropEffects ToEffects(DragOperations operations) =>
            (operations & DragOperations.Move) != 0 ? DragDropEffects.Move :
            (operations & DragOperations.Copy) != 0 ? DragDropEffects.Copy :
            (operations & DragOperations.Link) != 0 ? DragDropEffects.Link : DragDropEffects.None;
        private static DragOperations FromEffects(DragDropEffects effects) =>
            (effects & DragDropEffects.Move) != 0 ? DragOperations.Move :
            (effects & DragDropEffects.Copy) != 0 ? DragOperations.Copy :
            (effects & DragDropEffects.Link) != 0 ? DragOperations.Link : DragOperations.None;
    }
}

}
