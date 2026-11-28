using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Avaron.UI.Reactor.Hooks;

/// <summary>Cycles Tab and Shift+Tab focus within the WPF element attached to this handle.</summary>
public sealed class FocusTrapHandle
{
    private UIElement? _container;
    private bool _isActive;

    /// <summary>Whether the focus trap is currently active.</summary>
    public bool IsActive
    {
        get => _isActive;
        internal set
        {
            if (_isActive == value) return;
            _isActive = value;
            if (_isActive) Attach();
            else Detach();
        }
    }

    internal void SetContainer(UIElement container)
    {
        if (ReferenceEquals(_container, container)) return;
        Detach();
        _container = container;
        if (_isActive) Attach();
    }

    internal void ClearContainer(UIElement container)
    {
        if (!ReferenceEquals(_container, container)) return;
        Detach();
        _container = null;
    }

    private void Attach()
    {
        if (_container is not null) _container.PreviewKeyDown += OnPreviewKeyDown;
    }

    private void Detach()
    {
        if (_container is not null) _container.PreviewKeyDown -= OnPreviewKeyDown;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs args)
    {
        var container = _container;
        if (!_isActive || container is null || args.Key != Key.Tab ||
            container is FrameworkElement { IsLoaded: false } ||
            container is FrameworkElement { Visibility: not Visibility.Visible } ||
            !container.IsVisible || !container.IsEnabled)
        {
            return;
        }

        var focusable = FindFocusableElements(container).ToArray();
        if (focusable.Length == 0) return;

        var current = Keyboard.FocusedElement as DependencyObject;
        int currentIndex = Array.FindIndex(focusable, item => ReferenceEquals(item, current));
        bool reverse = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        bool shouldWrap = reverse ? currentIndex <= 0 : currentIndex == focusable.Length - 1;
        if (!shouldWrap) return;

        args.Handled = true;
        var target = reverse ? focusable[^1] : focusable[0];
        _ = target.Focus();
    }

    private static IEnumerable<UIElement> FindFocusableElements(DependencyObject root)
    {
        int childCount = VisualTreeHelper.GetChildrenCount(root);
        for (int index = 0; index < childCount; index++)
        {
            if (VisualTreeHelper.GetChild(root, index) is not UIElement child) continue;

            bool isTabStop = child is Control control ? control.IsTabStop : child.Focusable;
            if (isTabStop && child.Focusable && child.IsEnabled && child.IsVisible &&
                child is not FrameworkElement { Visibility: not Visibility.Visible })
            {
                yield return child;
            }

            foreach (var descendant in FindFocusableElements(child))
            {
                yield return descendant;
            }
        }
    }
}
