using System.Runtime.CompilerServices;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using LinqExpression = System.Linq.Expressions.Expression;

namespace Avaron.UI.Reactor;

/// <summary>Diffs element records and patches their native WPF controls.</summary>
internal sealed class Reconciler
{
    private readonly ConditionalWeakTable<FrameworkElement, EventState> _eventStates = new();
    private readonly ConditionalWeakTable<FrameworkElement, Dictionary<PropertyInfo, object?>> _clrPropertyDefaults = new();
    private readonly ConditionalWeakTable<FrameworkElement, NameScopeState> _nameScopes = new();
    private readonly ConditionalWeakTable<FrameworkElement, AppliedStackMargin> _stackMargins = new();
    private MountedNode? _root;

    public FrameworkElement Reconcile(Element element)
    {
        _root = ReconcileNode(_root, element);
        if (_root.Element is not WpfNativeInstanceElement)
        {
            ApplyElementNameBindings(_root);
        }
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

        bool isNew = previous is null;
        var node = previous ?? new MountedNode(CreateControl(element), element);
        var previousElement = node.Element;
        node.Element = element;
        UpdateElementRef(previousElement, node.Control, element);
        UpdateFocusTrap(node.Control, previousElement.Modifiers.FocusTrap, element.Modifiers.FocusTrap, isNew);
        var eventState = _eventStates.GetValue(node.Control, static _ => new EventState());
        eventState.Current = element;
        if (element is NativeControlElement nativeElement)
        {
            AttachNativeEvents(node.Control, nativeElement, eventState);
        }

        if (element is WpfNativeInstanceElement)
        {
            ApplyInstanceModifiers(node.Control, element.Modifiers);
        }
        else
        {
            ApplyModifiers(node.Control, element.Modifiers);
        }
        PatchControl(node.Control, element, isNew ? null : previousElement);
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
            WpfNativeInstanceElement native => native.Instance,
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
                SetTextBlockForeground(textBlock, textElement.Foreground, previousElement as TextBlockElement);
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
        if (node.Element is WpfNativeInstanceElement)
        {
            return;
        }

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

            case HeaderedContentControl headeredContentControl:
            {
                var headerOffset = SetHeaderElement(headeredContentControl, node);
                var contentNode = node.Children.Skip(headerOffset).FirstOrDefault();
                if (contentNode is not null)
                {
                    SetIfDifferent(headeredContentControl, headeredContentControl.Content, contentNode.Control,
                        static (target, value) => target.Content = value);
                }
                else if (!HasNativeProperty(node.Element, ContentControl.ContentProperty) && oldNodes.Count > 0)
                {
                    SetIfDifferent(headeredContentControl, headeredContentControl.Content, null,
                        static (target, value) => target.Content = value);
                }
                break;
            }

            case HeaderedItemsControl headeredItemsControl:
            {
                var itemOffset = SetHeaderElement(headeredItemsControl, node);
                SynchronizeItemsControl(headeredItemsControl, node, itemOffset);
                break;
            }

            case Decorator decorator:
            {
                var childNode = nextNodes.FirstOrDefault();
                if (childNode is not null)
                {
                    SetIfDifferent(decorator, decorator.Child, childNode.Control, static (target, value) => target.Child = value);
                }
                else if (!HasNativeClrProperty(node.Element, nameof(Decorator.Child)) && oldNodes.Count > 0)
                {
                    SetIfDifferent(decorator, decorator.Child, null, static (target, value) => target.Child = value);
                }
                break;
            }

            case ContentControl contentControl:
            {
                var contentNode = nextNodes.FirstOrDefault();
                if (contentNode is not null)
                {
                    SetIfDifferent(contentControl, contentControl.Content, contentNode.Control,
                        static (target, value) => target.Content = value);
                }
                else if (!HasNativeProperty(node.Element, ContentControl.ContentProperty) && oldNodes.Count > 0)
                {
                    SetIfDifferent(contentControl, contentControl.Content, null,
                        static (target, value) => target.Content = value);
                }
                break;
            }

            case ItemsControl itemsControl:
                SynchronizeItemsControl(itemsControl, node);
                break;
        }
    }

    private static bool HasNativeProperty(Element element, DependencyProperty property) =>
        element is NativeControlElement nativeElement &&
        nativeElement.Properties.Any(candidate => candidate.Property == property);

    private static bool HasNativeClrProperty(Element element, string propertyName) =>
        element is NativeControlElement nativeElement &&
        nativeElement.ClrProperties.Any(candidate => StringComparer.Ordinal.Equals(candidate.Property.Name, propertyName));

    private static int SetHeaderElement(HeaderedContentControl control, MountedNode node)
    {
        if (node.Element is not NativeControlElement { HeaderElement: not null })
        {
            return 0;
        }

        var header = node.Children.FirstOrDefault()?.Control;
        SetIfDifferent(control, control.Header, header, static (target, value) => target.Header = value);
        return 1;
    }

    private static int SetHeaderElement(HeaderedItemsControl control, MountedNode node)
    {
        if (node.Element is not NativeControlElement { HeaderElement: not null })
        {
            return 0;
        }

        var header = node.Children.FirstOrDefault()?.Control;
        SetIfDifferent(control, control.Header, header, static (target, value) => target.Header = value);
        return 1;
    }

    private static void SynchronizeItemsControl(ItemsControl control, MountedNode node, int itemOffset = 0)
    {
        if (control.ItemsSource is not null)
        {
            if (node.Children.Count != itemOffset)
            {
                throw new InvalidOperationException(
                    $"'{control.GetType().Name}' cannot receive both ItemsSource and child elements.");
            }

            return;
        }

        var items = control.Items;
        var itemCount = node.Children.Count - itemOffset;
        for (var index = 0; index < itemCount; index++)
        {
            var child = node.Children[index + itemOffset].Control;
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

        while (items.Count > itemCount)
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
            var previousProperties = previousElement?.Properties
                .GroupBy(static item => item.Property)
                .Select(static group => group.Last())
                .ToDictionary(static item => item.Property, static item => item.Value)
                ?? new Dictionary<DependencyProperty, object?>();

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

                if (previousProperties.TryGetValue(property.Key, out var previousValue) &&
                    Equals(previousValue, property.Value) &&
                    IsNativeDependencyPropertyValueCurrent(control, property.Key, property.Value))
                {
                    continue;
                }

                SetNativeDependencyProperty(control, property.Key, property.Value);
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

            if (control is Grid grid && (element.GridRows is not null || element.GridColumns is not null))
            {
                UpdateGridTracks(grid, element.GridColumns ?? grid.ColumnDefinitions.Select(static item => item.Width).ToArray(),
                    element.GridRows ?? grid.RowDefinitions.Select(static item => item.Height).ToArray());
            }

            PatchResources(control, element.Resources, previousElement?.Resources);

            if (control is TextBlock textBlock && element.Inlines is not null)
            {
                textBlock.Inlines.Clear();
                foreach (var inline in element.Inlines)
                {
                    textBlock.Inlines.Add(CreateInline(inline));
                }
            }
        }
        finally
        {
            state.IsPatching = false;
        }
    }

    private static void SetNativeDependencyProperty(
        FrameworkElement control,
        DependencyProperty property,
        object? value)
    {
        if (ReferenceEquals(value, DependencyProperty.UnsetValue))
        {
            control.ClearValue(property);
            return;
        }

        switch (value)
        {
            case WpfBindingValue binding:
                BindingOperations.SetBinding(control, property, binding.CreateBinding());
                break;

            case WpfResourceValue { IsDynamic: true } resource:
                control.SetResourceReference(property, resource.Key);
                break;

            case WpfResourceValue resource:
            {
                var resourceValue = Application.Current?.TryFindResource(resource.Key);
                if (resourceValue is null)
                {
                    control.ClearValue(property);
                }
                else
                {
                    control.SetValue(property, resourceValue);
                }
                break;
            }

            default:
                if (!Equals(control.ReadLocalValue(property), value))
                {
                    control.SetValue(property, value);
                }
                break;
        }
    }

    private static bool IsNativeDependencyPropertyValueCurrent(
        FrameworkElement control,
        DependencyProperty property,
        object? value)
    {
        var localValue = control.ReadLocalValue(property);
        if (ReferenceEquals(value, DependencyProperty.UnsetValue))
        {
            return ReferenceEquals(localValue, DependencyProperty.UnsetValue);
        }

        switch (value)
        {
            case WpfBindingValue binding:
                return binding.Matches(BindingOperations.GetBindingBase(control, property));

            case WpfResourceValue { IsDynamic: true } resource:
            {
                var isDynamicResource = DependencyPropertyHelper.GetValueSource(control, property).IsExpression &&
                    BindingOperations.GetBindingBase(control, property) is null;
                var resourceValue = Application.Current?.TryFindResource(resource.Key);
                return isDynamicResource &&
                    (resourceValue is null || Equals(control.GetValue(property), resourceValue));
            }

            case WpfResourceValue resource:
            {
                var resourceValue = Application.Current?.TryFindResource(resource.Key);
                return resourceValue is null
                    ? ReferenceEquals(localValue, DependencyProperty.UnsetValue)
                    : Equals(localValue, resourceValue);
            }

            default:
                return Equals(localValue, value);
        }
    }

    private static void PatchResources(
        FrameworkElement control,
        IReadOnlyDictionary<object, object?>? nextResources,
        IReadOnlyDictionary<object, object?>? previousResources)
    {
        if (previousResources is not null)
        {
            foreach (var key in previousResources.Keys)
            {
                if (nextResources is null || !nextResources.ContainsKey(key))
                {
                    control.Resources.Remove(key);
                }
            }
        }

        if (nextResources is null)
        {
            return;
        }

        foreach (var (key, value) in nextResources)
        {
            if (value is not null)
            {
                control.Resources[key] = value;
            }
        }
    }

    private static Inline CreateInline(WpfInlineSpec specification)
    {
        Inline inline = specification.InlineType == typeof(Run)
            ? new Run(specification.Text ?? string.Empty)
            : specification.InlineType == typeof(LineBreak)
                ? new LineBreak()
                : specification.InlineType == typeof(Bold)
                    ? new Bold()
                    : specification.InlineType == typeof(Italic)
                        ? new Italic()
                        : specification.InlineType == typeof(Underline)
                            ? new Underline()
                            : specification.InlineType == typeof(Hyperlink)
                                ? new Hyperlink()
                                : new Span();

        foreach (var property in specification.Properties ?? [])
        {
            var dependencyProperty = WpfNativeControlBuilder.GetDependencyProperty(specification.InlineType, property.Name);
            if (dependencyProperty is null)
            {
                continue;
            }

            switch (property.Value)
            {
                case WpfBindingValue binding:
                    BindingOperations.SetBinding(inline, dependencyProperty, binding.CreateBinding());
                    break;

                case WpfResourceValue { IsDynamic: true } resource when inline is FrameworkContentElement contentElement:
                    contentElement.SetResourceReference(dependencyProperty, resource.Key);
                    break;

                case WpfResourceValue resource:
                    if (Application.Current?.TryFindResource(resource.Key) is { } resourceValue)
                    {
                        inline.SetValue(dependencyProperty, resourceValue);
                    }
                    break;

                default:
                    inline.SetValue(dependencyProperty, property.Value);
                    break;
            }
        }

        foreach (var handler in specification.Events ?? [])
        {
            var eventInfo = specification.InlineType.GetEvent(handler.Name, BindingFlags.Public | BindingFlags.Instance);
            if (eventInfo?.EventHandlerType is null || eventInfo.AddMethod is null)
            {
                continue;
            }

            eventInfo.AddEventHandler(inline, CreateInlineEventDelegate(inline, eventInfo, handler.Callback));
        }

        if (inline is Span span)
        {
            foreach (var child in specification.Children ?? [])
            {
                span.Inlines.Add(CreateInline(child));
            }
        }

        return inline;
    }

    private static Delegate CreateInlineEventDelegate(
        Inline inline,
        EventInfo eventInfo,
        Action<object, EventArgs> callback)
    {
        var handlerType = eventInfo.EventHandlerType ??
            throw new InvalidOperationException($"WPF inline event '{eventInfo.Name}' has no handler type.");
        var invoke = handlerType.GetMethod("Invoke") ??
            throw new InvalidOperationException($"WPF inline event '{eventInfo.Name}' has no delegate signature.");
        var parameters = invoke.GetParameters();
        if (parameters.Length != 2 || !typeof(EventArgs).IsAssignableFrom(parameters[1].ParameterType))
        {
            throw new NotSupportedException(
                $"WPF inline event '{eventInfo.Name}' must use a two-argument event handler.");
        }

        var sender = LinqExpression.Parameter(parameters[0].ParameterType, "sender");
        var args = LinqExpression.Parameter(parameters[1].ParameterType, "args");
        var dispatch = LinqExpression.Invoke(
            LinqExpression.Constant(callback),
            LinqExpression.Convert(LinqExpression.Constant(inline), typeof(object)),
            LinqExpression.Convert(args, typeof(EventArgs)));
        return LinqExpression.Lambda(handlerType, dispatch, sender, args).Compile();
    }

    private void ApplyElementNameBindings(MountedNode root)
    {
        var nameScopeState = _nameScopes.GetValue(root.Control, static control =>
        {
            var scope = NameScope.GetNameScope(control) as NameScope;
            if (scope is null)
            {
                scope = new NameScope();
                NameScope.SetNameScope(control, scope);
            }

            return new NameScopeState(scope);
        });

        foreach (var oldName in nameScopeState.RegisteredNames)
        {
            nameScopeState.Scope.UnregisterName(oldName);
        }

        nameScopeState.RegisteredNames.Clear();
        var nodes = Enumerate(root).ToArray();
        foreach (var node in nodes)
        {
            var name = node.Control.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (nameScopeState.RegisteredNames.Add(name))
            {
                nameScopeState.Scope.RegisterName(name, node.Control);
            }
        }

        foreach (var node in nodes)
        {
            if (node.Element is not NativeControlElement element)
            {
                continue;
            }

            foreach (var assignment in element.Properties)
            {
                if (assignment.Value is WpfBindingValue { ElementName: { Length: > 0 } } binding)
                {
                    BindingOperations.SetBinding(node.Control, assignment.Property, binding.CreateBinding());
                }
            }
        }
    }

    private static IEnumerable<MountedNode> Enumerate(MountedNode root)
    {
        yield return root;
        foreach (var child in root.Children)
        {
            foreach (var descendant in Enumerate(child))
            {
                yield return descendant;
            }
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

    private void ApplyChildMargin(Element parent, Element child, FrameworkElement control, int index, int count)
    {
        var stack = parent as StackPanelElement;
        var spacing = stack is { Spacing: > 0 } && index < count - 1
            ? stack.Spacing
            : 0;
        var modifierMargin = child.Modifiers.Margin;
        AppliedStackMargin? previousInstanceMargin = null;
        if (child is WpfNativeInstanceElement)
        {
            _stackMargins.TryGetValue(control, out previousInstanceMargin);
        }

        var hasMarginModifier = modifierMargin.HasValue;
        var hasPreviousInstanceMargin = previousInstanceMargin is not null &&
            control.Margin.Equals(previousInstanceMargin.AppliedMargin);

        var margin = modifierMargin ?? (hasPreviousInstanceMargin
            ? previousInstanceMargin!.BaseMargin
            : control.Margin);

        if (spacing <= 0)
        {
            if (modifierMargin is { } explicitMargin)
            {
                control.Margin = explicitMargin;
            }
            else if (hasPreviousInstanceMargin)
            {
                control.Margin = margin;
            }

            _stackMargins.Remove(control);
            return;
        }

        var spacedMargin = stack!.Orientation == Orientation.Vertical
            ? new Thickness(margin.Left, margin.Top, margin.Right, margin.Bottom + spacing)
            : new Thickness(margin.Left, margin.Top, margin.Right + spacing, margin.Bottom);
        control.Margin = spacedMargin;

        if (child is WpfNativeInstanceElement && !hasMarginModifier)
        {
            _stackMargins.Remove(control);
            _stackMargins.Add(control, new AppliedStackMargin(margin, spacedMargin));
        }
        else
        {
            _stackMargins.Remove(control);
        }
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

    private static void ApplyInstanceModifiers(FrameworkElement control, ElementModifiers modifiers)
    {
        if (modifiers.Margin is { } margin)
        {
            control.Margin = margin;
        }
        if (modifiers.Width is { } width)
        {
            control.Width = width;
        }
        if (modifiers.Height is { } height)
        {
            control.Height = height;
        }
        if (modifiers.MinWidth is { } minWidth)
        {
            control.MinWidth = minWidth;
        }
        if (modifiers.MinHeight is { } minHeight)
        {
            control.MinHeight = minHeight;
        }
        if (modifiers.MaxWidth is { } maxWidth)
        {
            control.MaxWidth = maxWidth;
        }
        if (modifiers.MaxHeight is { } maxHeight)
        {
            control.MaxHeight = maxHeight;
        }
        if (modifiers.HorizontalAlignment is { } horizontalAlignment)
        {
            control.HorizontalAlignment = horizontalAlignment;
        }
        if (modifiers.VerticalAlignment is { } verticalAlignment)
        {
            control.VerticalAlignment = verticalAlignment;
        }
        if (modifiers.Visibility is { } visibility)
        {
            control.Visibility = visibility;
        }
    }

    private static void UpdateGridTracks(Grid grid, GridElement element)
    {
        UpdateGridTracks(grid, element.Columns, element.Rows);
    }

    private static void UpdateGridTracks(
        Grid grid,
        IReadOnlyList<GridLength> columns,
        IReadOnlyList<GridLength> rows)
    {
        if (grid.ColumnDefinitions.Count != columns.Count ||
            grid.ColumnDefinitions.Where((definition, index) => definition.Width != columns[index]).Any())
        {
            grid.ColumnDefinitions.Clear();
            foreach (var width in columns)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            }
        }

        if (grid.RowDefinitions.Count != rows.Count ||
            grid.RowDefinitions.Where((definition, index) => definition.Height != rows[index]).Any())
        {
            grid.RowDefinitions.Clear();
            foreach (var height in rows)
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
        node.Element.Modifiers.FocusTrap?.ClearContainer(node.Control);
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

    private static void UpdateFocusTrap(
        FrameworkElement control,
        Hooks.FocusTrapHandle? previous,
        Hooks.FocusTrapHandle? next,
        bool isNew)
    {
        if (!isNew && ReferenceEquals(previous, next)) return;
        previous?.ClearContainer(control);
        next?.SetContainer(control);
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

    private static void SetTextBlockForeground(TextBlock textBlock, Brush? foreground, TextBlockElement? previousElement)
    {
        if (foreground is null)
        {
            if (previousElement?.Foreground is not null)
            {
                textBlock.ClearValue(TextBlock.ForegroundProperty);
            }

            return;
        }

        var localForeground = textBlock.ReadLocalValue(TextBlock.ForegroundProperty);
        if (localForeground is not Brush currentForeground ||
            !EqualityComparer<Brush>.Default.Equals(currentForeground, foreground))
        {
            textBlock.SetValue(TextBlock.ForegroundProperty, foreground);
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

    private sealed class NameScopeState(NameScope scope)
    {
        public NameScope Scope { get; } = scope;
        public HashSet<string> RegisteredNames { get; } = new(StringComparer.Ordinal);
    }

    private sealed record AppliedStackMargin(Thickness BaseMargin, Thickness AppliedMargin);
}
