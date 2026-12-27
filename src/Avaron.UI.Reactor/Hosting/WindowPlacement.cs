using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using Avaron.UI.Reactor.Hosting.Persistence;
using NativeState = System.Windows.WindowState;

namespace Avaron.UI.Reactor.Hosting;

public sealed partial class ReactorWindow
{
    private IWindowPersistenceStore? _windowStore;
    private Placement? _closingPlacement;
    private bool _placementInitialized;
    private NativeState _lastNonMinimizedState;
    private sealed record Placement(double Left, double Top, double Width, double Height, bool Maximized);

    private void ApplyInitialPlacement()
    {
        _placementInitialized = true;
        var spec = Spec;
        if (spec.PersistPlacement)
        {
            _windowStore = ReactorApp.ResolveWindowPersistenceStore();
            if (TryRestorePlacement(spec.PersistenceId!)) return;
        }

        var start = spec.PersistPlacement ? spec.PersistenceFallback : spec.StartPosition;
        NativeWindow.WindowStartupLocation = WindowStartupLocation.Manual;
        switch (start)
        {
            case WindowStartPosition.CenterOnOwner when spec.Owner is not null:
                var owner = spec.Owner.NativeWindow;
                CenterIn(ReactorDisplay.NearestTo(owner.Left + owner.ActualWidth / 2, owner.Top + owner.ActualHeight / 2).WorkAreaDip);
                break;
            case WindowStartPosition.CenterOnCurrent:
                CenterIn(CurrentDisplay().WorkAreaDip);
                break;
            case WindowStartPosition.CenterOnPrimary:
            case WindowStartPosition.CenterOnOwner:
                CenterIn(ReactorDisplay.Primary.WorkAreaDip);
                break;
            case WindowStartPosition.Manual when spec.ManualPosition is { } position:
                SetPosition(position.X, position.Y);
                break;
        }
    }

    private void CenterIn(Rect area)
    {
        var width = double.IsNaN(NativeWindow.Width) ? NativeWindow.ActualWidth : NativeWindow.Width;
        var height = double.IsNaN(NativeWindow.Height) ? NativeWindow.ActualHeight : NativeWindow.Height;
        if (width > 0 && height > 0)
            SetPosition(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2);
        else
        {
            NativeWindow.ContentRendered += CenterAfterLayout;
            void CenterAfterLayout(object? sender, EventArgs args)
            {
                NativeWindow.ContentRendered -= CenterAfterLayout;
                SetPosition(area.Left + (area.Width - NativeWindow.ActualWidth) / 2,
                    area.Top + (area.Height - NativeWindow.ActualHeight) / 2);
            }
        }
    }

    private bool TryRestorePlacement(string id)
    {
        try
        {
            if (_windowStore?.TryRead(id, out var bytes) != true) return false;
            var placement = JsonSerializer.Deserialize<Placement>(bytes);
            if (!IsValidPlacement(placement)) return false;

            var bounds = new Rect(placement!.Left, placement.Top, placement.Width, placement.Height);
            if (!ReactorDisplay.Displays.Any(display =>
            {
                var intersection = Rect.Intersect(display.WorkAreaDip, bounds);
                return !intersection.IsEmpty && intersection.Width >= Math.Min(48, bounds.Width)
                    && intersection.Height >= Math.Min(48, bounds.Height);
            })) return false;

            NativeWindow.WindowStartupLocation = WindowStartupLocation.Manual;
            SetPosition(bounds.Left, bounds.Top);
            SetSize(Math.Clamp(bounds.Width, NativeWindow.MinWidth, NativeWindow.MaxWidth),
                Math.Clamp(bounds.Height, NativeWindow.MinHeight, NativeWindow.MaxHeight));
            if (placement.Maximized && Spec.IsMaximizable && Spec.Presenter == PresenterKind.Overlapped)
                NativeWindow.WindowState = NativeState.Maximized;
            return true;
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Could not restore window placement '{0}': {1}", id, exception.Message);
            return false;
        }
    }

    private void CapturePlacement()
    {
        _closingPlacement = null;
        if (!Spec.PersistPlacement || !_placementInitialized || Spec.Presenter != PresenterKind.Overlapped) return;
        var maximized = _lastNonMinimizedState == NativeState.Maximized;
        var bounds = NativeWindow.WindowState != NativeState.Normal ? NativeWindow.RestoreBounds
            : new Rect(NativeWindow.Left, NativeWindow.Top, NativeWindow.ActualWidth, NativeWindow.ActualHeight);
        var placement = new Placement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, maximized);
        if (IsValidPlacement(placement)) _closingPlacement = placement;
    }

    public void SavePlacement()
    {
        NativeWindow.Dispatcher.VerifyAccess();
        if (_closed) return;
        CapturePlacement();
        SaveCapturedPlacement();
    }

    private void SaveCapturedPlacement()
    {
        if (_closingPlacement is not { } placement || Spec.PersistenceId is not { } id) return;
        try
        {
            (_windowStore ?? ReactorApp.ResolveWindowPersistenceStore()).Write(id, JsonSerializer.SerializeToUtf8Bytes(placement));
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Could not save window placement '{0}': {1}", id, exception.Message);
        }
    }

    private static bool IsValidPlacement(Placement? placement) =>
        placement is { Width: > 0, Height: > 0 }
        && double.IsFinite(placement.Left) && double.IsFinite(placement.Top)
        && double.IsFinite(placement.Width) && double.IsFinite(placement.Height);
}
