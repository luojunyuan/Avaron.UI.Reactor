using System.Runtime.CompilerServices;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LinqExpression = System.Linq.Expressions.Expression;

namespace Avaron.UI.Reactor;

/// <summary>Diffs element records and patches their native WPF controls.</summary>
internal sealed class Reconciler
{
    private readonly ConditionalWeakTable<FrameworkElement, EventState> _eventStates = new();
    private readonly ConditionalWeakTable<FrameworkElement, Dictionary<PropertyInfo, object?>> _clrPropertyDefaults = new();
    private MountedNode? _root;

    public FrameworkElement Reconcile(Element element)
    {
        _root = ReconcileNode(_root, element);
        return _root.Control;
    }

    public void Reset()
    {
        if (_root is not null)
        {
            Release(_root);
            _root = null;
        }
    }

    private MountedNode ReconcileNode(MountedNode? previous, Element element)
    {
        if (previous is not null &&
            (previous.Element.GetType() != element.GetType() ||
             previous.Element is NativeControlElement oldNative &&
             element is NativeControlElement newNative &&
             oldNative.ControlType != newNative.ControlType ||
             !StringComparer.Ordinal.Equals(previous.Element.Key, element.Key)))
        {
            Release(previous);
            previous = null;
        }

        var node = previous ?? new MountedNode(CreateControl(element), element);
        var previousElement = node.Element;
        node.Element = element;
        UpdateElementRef(previousElement, node.Control, element);
        var eventState = _eventStates.GetValue(node.Control, static _ => new EventState());
        eventState.Current = element;
        if (element is NativeControlElement nativeElement)
        {
            AttachNativeEvents(node.Control, nativeElement, eventState);
        }

        ApplyModifiers(node.Control, element.Modifiers);
        PatchControl(node.Control, element, previousElement);
        ReconcileChildren(node);
        return node;
    }

    private FrameworkElement CreateControl(Element element)
    {
        FrameworkElement control = element switch
        {
            TextBlockElement => new TextBlock(),
            ButtonElement => new Button(),
            TextBoxElement => new TextBox(),
            CheckBoxElement => new CheckBox(),
            SliderElement => new Slider(),
            ProgressBarElement => new ProgressBar(),
            SeparatorElement => new Separator(),
            StackPanelElement => new StackPanel(),
            GridElement => new Grid(),
            BorderElement => new Border(),
            ScrollViewerElement => new ScrollViewer(),
            NativeControlElement native => CreateNativeControl(native),
            _ => throw new NotSupportedException($"Element type '{element.GetType().FullName}' has no WPF renderer.")
        };

        AttachEvents(control);
        return control;
    }

    private static FrameworkElement CreateNativeControl(NativeControlElement element)
    {
        if (!typeof(FrameworkElement).IsAssignableFrom(element.ControlType) ||
            Activator.CreateInstance(element.ControlType) is not FrameworkElement control)
        {
            throw new InvalidOperationException(
                $"'{element.ControlType.FullName}' must be a WPF FrameworkElement with a public parameterless constructor.");
        }

        return control;
    }

    private void PatchControl(FrameworkElement control, Element element, Element? previousElement)
    {
        switch (element)
        {
            case TextBlockElement textElement when control is TextBlock textBlock:
                SetIfDifferent(textBlock, textBlock.Text, textElement.Text, static (target, value) => target.Text = value);
                SetIfDifferent(textBlock, textBlock.FontSize, textElement.FontSize, static (target, value) => target.FontSize = value);
                SetIfDifferent(textBlock, textBlock.FontWeight, textElement.Weight ?? FontWeights.Normal, static (target, value) => target.FontWeight = value);
                SetIfDifferent(textBlock, textBlock.Foreground, textElement.Foreground, static (target, value) => target.Foreground = value);
                SetIfDifferent(textBlock, textBlock.TextWrapping, textElement.TextWrapping, static (target, value) => target.TextWrapping = value);
                SetIfDifferent(textBlock, textBlock.TextAlignment, textElement.TextAlignment, static (target, value) => target.TextAlignment = value);
                break;

            case ButtonElement buttonElement when control is Button button:
                SetIfDifferent(button, button.Content, buttonElement.Text, static (target, value) => target.Content = value);
                SetIfDifferent(button, button.IsEnabled, buttonElement.IsEnabled, static (target, value) => target.IsEnabled = value);
                SetIfDifferent(button, button.Background, buttonElement.Background ?? SystemColors.ControlBrush, static (target, value) => target.Background = value);
                SetIfDifferent(button, button.Foreground, buttonElement.Foreground ?? SystemColors.ControlTextBrush, static (target, value) => target.Foreground = value);
                SetIfDifferent(button, button.Padding, buttonElement.Padding ?? new Thickness(10, 6, 10, 6), static (target, value) => target.Padding = value);
                break;

            case TextBoxElement textBoxElement when control is TextBox textBox:
            {
                var state = GetEventState(textBox);
                state.IsPatching = true;
                SetIfDifferent(textBox, textBox.Text, textBoxElement.Text, static (target, value) => target.Text = value);
                SetIfDifferent(textBox, textBox.IsReadOnly, textBoxElement.IsReadOnly, static (target, value) => target.IsReadOnly = value);
                SetIfDifferent(textBox, textBox.Background, textBoxElement.Background ?? SystemColors.WindowBrush, static (target, value) => target.Background = value);
                SetIfDifferent(textBox, textBox.Foreground, textBoxElement.Foreground ?? SystemColors.WindowTextBrush, static (target, value) => target.Foreground = value);
                SetIfDifferent(textBox, textBox.Padding, textBoxElement.Padding ?? new Thickness(8, 5, 8, 5), static (target, value) => target.Padding = value);
                state.IsPatching = false;
                break;
            }

            case CheckBoxElement checkBoxElement when control is CheckBox checkBox:
            {
                var state = GetEventState(checkBox);
                state.IsPatching = true;
                SetIfDifferent(checkBox, checkBox.Content, checkBoxElement.Text, static (target, value) => target.Content = value);
                SetIfDifferent(checkBox, checkBox.IsChecked, checkBoxElement.IsChecked, static (target, value) => target.IsChecked = value);
                SetIfDifferent(checkBox, checkBox.IsEnabled, checkBoxElement.IsEnabled, static (target, value) => target.IsEnabled = value);
                state.IsPatching = false;
                break;
            }

            case SliderElement sliderElement when control is Slider slider:
            {
                var state = GetEventState(slider);
                state.IsPatching = true;
                SetIfDifferent(slider, slider.Minimum, sliderElement.Minimum, static (target, value) => target.Minimum = value);
                SetIfDifferent(slider, slider.Maximum, sliderElement.Maximum, static (target, value) => target.Maximum = value);
                SetIfDifferent(slider, slider.Value, sliderElement.Value, static (target, value) => target.Value = value);
                SetIfDifferent(slider, slider.IsEnabled, sliderElement.IsEnabled, static (target, value) => target.IsEnabled = value);
                state.IsPatching = false;
                break;
            }

            case ProgressBarElement progressElement when control is ProgressBar progressBar:
                SetIfDifferent(progressBar, progressBar.Minimum, progressElement.Minimum, static (target, value) => target.Minimum = value);
                SetIfDifferent(progressBar, progressBar.Maximum, progressElement.Maximum, static (target, value) => target.Maximum = value);
                SetIfDifferent(progressBar, progressBar.IsIndeterminate, progressElement.IsIndeterminate, static (target, value) => target.IsIndeterminate = value);
                SetIfDifferent(progressBar, progressBar.Value, progressElement.Value, static (target, value) => target.Value = value);
                break;

            case StackPanelElement stackPanelElement when control is StackPanel stackPanel:
                SetIfDifferent(stackPanel, stackPanel.Orientation, stackPanelElement.Orientation, static (target, value) => target.Orientation = value);
                break;

            case GridElement gridElement when control is Grid grid:
                UpdateGridTracks(grid, gridElement);
                break;

            case BorderElement borderElement when control is Border border:
                SetIfDifferent(border, border.Background, borderElement.Background, static (target, value) => target.Background = value);
                SetIfDifferent(border, border.BorderBrush, borderElement.BorderBrush, static (target, value) => target.BorderBrush = value);
                SetIfDifferent(border, border.BorderThickness, borderElement.BorderThickness ?? new Thickness(0), static (target, value) => target.BorderThickness = value);
                SetIfDifferent(border, border.CornerRadius, borderElement.CornerRadius ?? new CornerRadius(0), static (target, value) => target.CornerRadius = value);
                SetIfDifferent(border, border.Padding, borderElement.Padding ?? new Thickness(0), static (target, value) => target.Padding = value);
                break;

            case ScrollViewerElement scrollViewerElement when control is ScrollViewer scrollViewer:
                SetIfDifferent(scrollViewer, scrollViewer.VerticalScrollBarVisibility, scrollViewerElement.VerticalScrollBarVisibility, static (target, value) => target.VerticalScrollBarVisibility = value);
                SetIfDifferent(scrollViewer, scrollViewer.HorizontalScrollBarVisibility, scrollViewerElement.HorizontalScrollBarVisibility, static (target, value) => target.HorizontalScrollBarVisibility = value);
                break;

            case NativeControlElement nativeElement:
                PatchNativeControl(control, nativeElement, previousElement as NativeControlElement);
                break;
        }
    }

    private void ReconcileChildren(MountedNode node)
    {
        var nextElements = node.Element.Children;
        var oldNodes = node.Children;
        var oldByKey = oldNodes
            .Where(static child => child.Element.Key is not null)
            .ToDictionary(static child => child.Element.Key!, StringComparer.Ordinal);
        var oldUnkeyed = oldNodes.Where(static child => child.Element.Key is null).ToArray();
        var nextNodes = new List<MountedNode>(nextElements.Count);
        var used = new HashSet<MountedNode>(ReferenceEqualityComparer.Instance);
        var newKeys = new HashSet<string>(StringComparer.Ordinal);
        var unkeyedIndex = 0;

        foreach (var element in nextElements)
        {
            MountedNode? match = null;
            if (element.Key is { } key)
            {
                if (!newKeys.Add(key))
                {
                    throw new InvalidOperationException($"Duplicate element key '{key}' among siblings.");
                }

                oldByKey.TryGetValue(key, out match);
            }
            else if (unkeyedIndex < oldUnkeyed.Length)
            {
                match = oldUnkeyed[unkeyedIndex++];
            }

            if (match is not null)
            {
                used.Add(match);
            }

            nextNodes.Add(ReconcileNode(match, element));
        }

        foreach (var oldNode in oldNodes)
        {
            if (!used.Contains(oldNode))
            {
                Release(oldNode);
            }
        }

        node.Children = nextNodes;

        switch (node.Control)
        {
            case Panel panel:
                SynchronizePanel(panel, node);
                break;

            case Decorator decorator:
                SetIfDifferent(decorator, decorator.Child, nextNodes.FirstOrDefault()?.Control, static (target, value) => target.Child = value);
                break;

            case ContentControl contentControl:
                SetIfDifferent(contentControl, contentControl.Content, nextNodes.FirstOrDefault()?.Control, static (target, value) => target.Content = value);
                break;

            case ItemsControl itemsControl:
                SynchronizeItemsControl(itemsControl, node);
                break;
        }
    }

    private static void SynchronizeItemsControl(ItemsControl control, MountedNode node)
    {
        if (control.ItemsSource is not null)
        {
            if (node.Children.Count != 0)
            {
                throw new InvalidOperationException(
                    $"'{control.GetType().Name}' cannot receive both ItemsSource and child elements.");
            }

            return;
        }

        var items = control.Items;
        for (var index = 0; index < node.Children.Count; index++)
        {
            var child = node.Children[index].Control;
            if (index < items.Count && ReferenceEquals(items[index], child))
            {
                continue;
            }

            var currentIndex = items.IndexOf(child);
            if (currentIndex >= 0)
            {
                items.RemoveAt(currentIndex);
            }

            items.Insert(index, child);
        }

        while (items.Count > node.Children.Count)
        {
            items.RemoveAt(items.Count - 1);
        }
    }

    private void SynchronizePanel(Panel panel, MountedNode node)
    {
        for (var i = 0; i < node.Children.Count; i++)
        {
            var child = node.Children[i];
            var control = child.Control;
            if (panel is Grid grid)
            {
                Grid.SetRow(control, Math.Max(0, child.Element.GridRow));
                Grid.SetColumn(control, Math.Max(0, child.Element.GridColumn));
                Grid.SetRowSpan(control, Math.Max(1, child.Element.RowSpan));
                Grid.SetColumnSpan(control, Math.Max(1, child.Element.ColumnSpan));
            }
            else if (panel is Canvas)
            {
                Canvas.SetLeft(control, child.Element.CanvasLeft ?? double.NaN);
                Canvas.SetTop(control, child.Element.CanvasTop ?? double.NaN);
            }

            ApplyChildMargin(node.Element, child.Element, control, i, node.Children.Count);

            if (i < panel.Children.Count && ReferenceEquals(panel.Children[i], control))
            {
                continue;
            }

            var currentIndex = panel.Children.IndexOf(control);
            if (currentIndex >= 0)
            {
                panel.Children.RemoveAt(currentIndex);
            }

            panel.Children.Insert(i, control);
        }

        while (panel.Children.Count > node.Children.Count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }
    }

    private void PatchNativeControl(
        FrameworkElement control,
        NativeControlElement element,
        NativeControlElement? previousElement)
    {
        var state = GetEventState(control);
        state.IsPatching = true;
        try
        {
            var nextProperties = element.Properties
                .GroupBy(static item => item.Property)
                .Select(static group => group.Last())
                .ToDictionary(static item => item.Property, static item => item.Value);
            var nextClrProperties = element.ClrProperties
                .GroupBy(static item => item.Property)
                .Select(static group => group.Last())
                .ToDictionary(static item => item.Property, static item => item.Value);

            if (previousElement is not null)
            {
                foreach (var previous in previousElement.Properties)
                {
                    if (!nextProperties.ContainsKey(previous.Property) &&
                        !ReferenceEquals(control.ReadLocalValue(previous.Property), DependencyProperty.UnsetValue))
                    {
                        control.ClearValue(previous.Property);
                    }
                }

                var defaults = _clrPropertyDefaults.GetValue(control, static _ => new Dictionary<PropertyInfo, object?>());
                foreach (var previous in previousElement.ClrProperties)
                {
                    if (!nextClrProperties.ContainsKey(previous.Property) &&
                        defaults.TryGetValue(previous.Property, out var defaultValue))
                    {
                        previous.Property.SetValue(control, defaultValue);
                    }
                }
            }

            var hasContentChild = element.Items.Count > 0 &&
                (control is ContentControl or Decorator);
            foreach (var property in nextProperties)
            {
                if (hasContentChild && property.Key == ContentControl.ContentProperty)
                {
                    continue;
                }

                if (ReferenceEquals(property.Value, DependencyProperty.UnsetValue))
                {
                    control.ClearValue(property.Key);
                }
                else if (!Equals(control.GetValue(property.Key), property.Value))
                {
                    control.SetValue(property.Key, property.Value);
                }
            }

            var clrDefaults = _clrPropertyDefaults.GetValue(control, static _ => new Dictionary<PropertyInfo, object?>());
            foreach (var property in nextClrProperties)
            {
                if (!clrDefaults.ContainsKey(property.Key))
                {
                    clrDefaults.Add(property.Key, property.Key.GetValue(control));
                }

                if (!Equals(property.Key.GetValue(control), property.Value))
                {
                    property.Key.SetValue(control, property.Value);
                }
            }
        }
        finally
        {
            state.IsPatching = false;
        }
    }

    private void AttachNativeEvents(
        FrameworkElement control,
        NativeControlElement element,
        EventState state)
    {
        foreach (var nativeEvent in element.Events.Select(static item => item.Event).Distinct())
        {
            if (state.NativeEventsAttached.Add(nativeEvent))
            {
                var eventHandler = CreateNativeEventDelegate(control, nativeEvent);
                nativeEvent.AddEventHandler(control, eventHandler);
            }
        }
    }

    private Delegate CreateNativeEventDelegate(FrameworkElement control, EventInfo nativeEvent)
    {
        var handlerType = nativeEvent.EventHandlerType ??
            throw new InvalidOperationException($"WPF event '{nativeEvent.Name}' has no handler type.");
        var invoke = handlerType.GetMethod("Invoke") ??
            throw new InvalidOperationException($"WPF event '{nativeEvent.Name}' has no handler signature.");
        var parameters = invoke.GetParameters();
        if (parameters.Length != 2 || !typeof(EventArgs).IsAssignableFrom(parameters[1].ParameterType))
        {
            throw new NotSupportedException(
                $"WPF event '{nativeEvent.Name}' must use a two-argument delegate whose second argument derives from EventArgs.");
        }

        var sender = LinqExpression.Parameter(parameters[0].ParameterType, "sender");
        var args = LinqExpression.Parameter(parameters[1].ParameterType, "args");
        var dispatch = typeof(Reconciler).GetMethod(
            nameof(DispatchNativeEvent),
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var body = LinqExpression.Call(
            LinqExpression.Constant(this),
            dispatch,
            LinqExpression.Constant(control),
            LinqExpression.Constant(nativeEvent),
            LinqExpression.Convert(args, typeof(EventArgs)));
        return LinqExpression.Lambda(handlerType, body, sender, args).Compile();
    }

    private void DispatchNativeEvent(FrameworkElement control, EventInfo nativeEvent, EventArgs args)
    {
        var state = GetEventState(control);
        if (state.IsPatching || state.Current is not NativeControlElement element)
        {
            return;
        }

        foreach (var handler in element.Events)
        {
            if (handler.Event.Equals(nativeEvent))
            {
                handler.Callback(control, args);
            }
        }
    }

    private static void ApplyChildMargin(Element parent, Element child, FrameworkElement control, int index, int count)
    {
        var margin = child.Modifiers.Margin ?? new Thickness(0);
        if (parent is StackPanelElement { Spacing: > 0 } stack && index < count - 1)
        {
            margin = stack.Orientation == Orientation.Vertical
                ? new Thickness(margin.Left, margin.Top, margin.Right, margin.Bottom + stack.Spacing)
                : new Thickness(margin.Left, margin.Top, margin.Right + stack.Spacing, margin.Bottom);
        }

        control.Margin = margin;
    }

    private static void ApplyModifiers(FrameworkElement control, ElementModifiers modifiers)
    {
        control.Margin = modifiers.Margin ?? new Thickness(0);
        control.Width = modifiers.Width ?? double.NaN;
        control.Height = modifiers.Height ?? double.NaN;
        control.MinWidth = modifiers.MinWidth ?? 0;
        control.MinHeight = modifiers.MinHeight ?? 0;
        control.MaxWidth = modifiers.MaxWidth ?? double.PositiveInfinity;
        control.MaxHeight = modifiers.MaxHeight ?? double.PositiveInfinity;
        control.HorizontalAlignment = modifiers.HorizontalAlignment ?? HorizontalAlignment.Stretch;
        control.VerticalAlignment = modifiers.VerticalAlignment ?? VerticalAlignment.Stretch;
        control.Visibility = modifiers.Visibility ?? Visibility.Visible;
    }

    private static void UpdateGridTracks(Grid grid, GridElement element)
    {
        if (grid.ColumnDefinitions.Count != element.Columns.Count ||
            grid.ColumnDefinitions.Where((definition, index) => definition.Width != element.Columns[index]).Any())
        {
            grid.ColumnDefinitions.Clear();
            foreach (var width in element.Columns)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            }
        }

        if (grid.RowDefinitions.Count != element.Rows.Count ||
            grid.RowDefinitions.Where((definition, index) => definition.Height != element.Rows[index]).Any())
        {
            grid.RowDefinitions.Clear();
            foreach (var height in element.Rows)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = height });
            }
        }
    }

    private void AttachEvents(FrameworkElement control)
    {
        var state = _eventStates.GetValue(control, static _ => new EventState());
        switch (control)
        {
            case Button button:
                button.Click += (_, _) => (state.Current as ButtonElement)?.OnClick?.Invoke();
                break;

            case TextBox textBox:
                textBox.TextChanged += (_, _) =>
                {
                    if (!state.IsPatching && state.Current is TextBoxElement element)
                    {
                        element.OnTextChanged?.Invoke(textBox.Text);
                    }
                };
                break;

            case CheckBox checkBox:
                checkBox.Click += (_, _) =>
                {
                    if (!state.IsPatching && state.Current is CheckBoxElement element)
                    {
                        element.OnCheckedChanged?.Invoke(checkBox.IsChecked);
                    }
                };
                break;

            case Slider slider:
                slider.ValueChanged += (_, args) =>
                {
                    if (!state.IsPatching && state.Current is SliderElement element)
                    {
                        element.OnValueChanged?.Invoke(args.NewValue);
                    }
                };
                break;
        }
    }

    private EventState GetEventState(FrameworkElement control) =>
        _eventStates.GetValue(control, static _ => new EventState());

    private void Release(MountedNode node)
    {
        if (node.Element.FrameworkElementRef is { } elementRef && ReferenceEquals(elementRef.Current, node.Control))
        {
            elementRef.Current = null;
        }

        foreach (var child in node.Children)
        {
            Release(child);
        }

        node.Children.Clear();
        if (_eventStates.TryGetValue(node.Control, out var state))
        {
            state.Current = null;
        }
    }

    private static void UpdateElementRef(Element previous, FrameworkElement control, Element next)
    {
        if (ReferenceEquals(previous.FrameworkElementRef, next.FrameworkElementRef))
        {
            if (next.FrameworkElementRef is { } currentRef)
            {
                currentRef.Current = control;
            }
            return;
        }

        if (previous.FrameworkElementRef is { } oldRef && ReferenceEquals(oldRef.Current, control))
        {
            oldRef.Current = null;
        }

        if (next.FrameworkElementRef is { } newRef)
        {
            newRef.Current = control;
        }
    }

    private static void SetIfDifferent<TControl, TValue>(
        TControl control,
        TValue current,
        TValue value,
        Action<TControl, TValue> setter)
        where TControl : class
    {
        if (!EqualityComparer<TValue>.Default.Equals(current, value))
        {
            setter(control, value);
        }
    }

    private sealed class MountedNode(FrameworkElement control, Element element)
    {
        public FrameworkElement Control { get; } = control;
        public Element Element { get; set; } = element;
        public List<MountedNode> Children { get; set; } = [];
    }

    private sealed class EventState
    {
        public Element? Current { get; set; }
        public bool IsPatching { get; set; }
        public HashSet<EventInfo> NativeEventsAttached { get; } = [];
    }
}
