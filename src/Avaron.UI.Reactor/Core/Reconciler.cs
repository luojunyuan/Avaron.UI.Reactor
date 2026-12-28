using System.Runtime.CompilerServices;
using System.Reflection;
using Avaron.UI.Reactor.Core.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using LinqExpression = System.Linq.Expressions.Expression;

namespace Avaron.UI.Reactor;

/// <summary>Diffs element records and patches their native WPF controls.</summary>
public sealed partial class Reconciler
{
    private readonly Action<Action> dispatch;
    private Action scheduleComponentRender;

    internal Reconciler(Action<Action> dispatch, Action scheduleComponentRender,
        Microsoft.Extensions.Logging.ILogger? logger = null)
    {
        _logger = logger;
        this.dispatch = dispatch;
        this.scheduleComponentRender = scheduleComponentRender;
    }

    private readonly ConditionalWeakTable<FrameworkElement, EventState> _eventStates = new();
    private readonly ConditionalWeakTable<FrameworkElement, Dictionary<PropertyInfo, object?>> _clrPropertyDefaults = new();
    private readonly ConditionalWeakTable<FrameworkElement, NameScopeState> _nameScopes = new();
    private readonly ConditionalWeakTable<FrameworkElement, AppliedStackMargin> _stackMargins = new();
    private readonly ConditionalWeakTable<TextBox, TextBoxPresentationState> _textBoxPresentationStates = new();
    private MountedNode? _root;
    private readonly List<RenderContext> _contextsRenderedThisPass = [];

    public FrameworkElement Reconcile(Element element, RenderContext? rootContext = null)
    {
        _contextsRenderedThisPass.Clear();
        _root = ReconcileNode(_root, element, rootContext);
        if (_root.Element is not WpfNativeInstanceElement)
        {
            ApplyElementNameBindings(_root);
        }
        return _root.Control;
    }

    internal FrameworkElement ReconcileDirty()
    {
        var root = _root ?? throw new InvalidOperationException("No component is mounted.");
        _contextsRenderedThisPass.Clear();
        RenderDirty(root);
        if (root.Element is not WpfNativeInstanceElement)
            ApplyElementNameBindings(root);
        return root.Control;
    }

    internal void CommitEffects()
    {
        FlushConnectedAnimations();
        foreach (var context in _contextsRenderedThisPass)
            context.CommitEffects();
        _contextsRenderedThisPass.Clear();
    }

    public void Reset()
    {
        _contextsRenderedThisPass.Clear();
        if (_root is not null)
        {
            var root = _root;
            _root = null;
            Release(root);
        }
        ClearMoves();
    }

    private MountedNode ReconcileNode(MountedNode? previous, Element element, RenderContext? parentContext)
    {
        if (element is LazyStackElementBase lazy)
        {
            // Preserve the caller's key, modifiers and lifetime callbacks on the native scroll viewer.
            element = Factories.Component<VirtualListComponent, VirtualListElement>(new()
            {
                ItemCount = lazy.ItemCount, RenderItem = lazy.BuildItemView, GetItemKey = lazy.GetKeyAt,
                Spacing = lazy.Spacing, EstimatedItemHeight = lazy.EstimatedItemSize, Axis = lazy.Orientation
            }) with
            {
                Key = lazy.Key, Modifiers = lazy.Modifiers,
                FrameworkElementRef = lazy.FrameworkElementRef, Handlers = lazy.Handlers, LocalValues = lazy.LocalValues,
                Configure = lazy.Configure, OnRemoved = lazy.OnRemoved,
                Extensions = lazy.Extensions
            };
        }
        var description = element;
        element = ElementExtensions.ResolveModifiers(element);
        parentContext = parentContext?.WithProviders(element);
        using var renderScope = element.ContextValues is { Count: > 0 }
            ? parentContext?.EnterRenderScope() : null;
        if (element is ComponentElement componentElement)
        {
            return ReconcileComponent(previous, componentElement, parentContext);
        }

        if (previous is not null &&
            (previous.Element.GetType() != element.GetType() ||
             previous.Element is NativeControlElement oldNative &&
             element is NativeControlElement newNative &&
             oldNative.ControlType != newNative.ControlType ||
             previous.Element is WpfNativeInstanceElement oldInstance && element is WpfNativeInstanceElement instance &&
                !ReferenceEquals(oldInstance.Instance, instance.Instance) ||
             previous.Element is XamlHostElement oldHost && element is XamlHostElement host &&
                !StringComparer.Ordinal.Equals(oldHost.TypeKey, host.TypeKey) ||
             previous.Element is XamlPageElement oldPage && element is XamlPageElement page && oldPage.PageType != page.PageType ||
             !StringComparer.Ordinal.Equals(previous.Element.Key, element.Key)))
        {
            Release(previous);
            previous = null;
        }

        bool isNew = previous is null;
        var handler = isNew ? ResolveProtocolHandler(element.GetType()) : previous!.ProtocolHandler;
        var node = previous ?? new MountedNode(null, element) { ProtocolHandler = handler };
        var mountContext = new Core.V1Protocol.MountContext(this, scheduleComponentRender, parentContext, node.ProtocolChildren);
        if (isNew)
            node.Control = handler is null ? CreateControl(element) : handler.Mount(mountContext, element);
        var previousElement = node.Element;
        node.Element = element;
        element.BeforePatch(node.Control, isNew ? null : previousElement);
        UpdateElementRef(previousElement, node.Control, element);
        UpdateFocusTrap(node.Control, previousElement.Modifiers.FocusTrap, element.Modifiers.FocusTrap, isNew);
        var eventState = _eventStates.GetValue(node.Control, static _ => new EventState());
        eventState.Current = element;
        SetElementTag(node.Control, description);
        if (element is NativeControlElement nativeElement)
        {
            AttachNativeEvents(node.Control, nativeElement, eventState);
        }

        if (handler is not null || element is WpfNativeInstanceElement or XamlHostElement or XamlPageElement)
        {
            ApplyInstanceModifiers(node.Control, element.Modifiers);
        }
        else
        {
            ApplyModifiers(node.Control, element.Modifiers);
        }
        if (handler is not null)
        {
            if (!isNew)
            {
                var updateContext = new Core.V1Protocol.UpdateContext(this, scheduleComponentRender, parentContext, node.ProtocolChildren);
                var control = handler.Update(updateContext, previousElement, element, node.Control);
                if (!ReferenceEquals(control, node.Control))
                {
                    var original = node.Control;
                    previousElement.DetachNative(original);
                    DetachReactorState(original);
                    GetEventState(original).Current = null;
                    element.Modifiers.FocusTrap?.ClearContainer(original);
                    if (element.FrameworkElementRef is { } reference) reference.Current = control;
                    node.Control = control;
                    SetElementTag(control, description);
                    GetEventState(control).Current = element;
                    element.BeforePatch(control, null);
                    UpdateFocusTrap(control, null, element.Modifiers.FocusTrap, true);
                    ApplyInstanceModifiers(control, element.Modifiers);
                    isNew = true;
                }
            }
            if (handler.HandlesChildren)
                handler.ReconcileChildren(mountContext, isNew ? null : previousElement, element, node.Control);
            else
                ReconcileChildren(node, parentContext);
            if (isNew)
                handler.AfterChildrenMount(mountContext, element, node.Control);
            element.FinishPatch(node.Control, isNew);
            if (isNew) QueueMove(node.Control, element);
            RecordDiff(node.Control, element, isNew ? null : previousElement);
            return node;
        }

        if (element is NativeControlElement native)
            PatchNativeControl(node, native, isNew ? null : previousElement as NativeControlElement, parentContext);
        else
            PatchControl(node.Control, element, isNew ? null : previousElement);
        if (element is ErrorBoundaryElement boundary)
        {
            node.BoundaryContext = parentContext;
            var checkpoint = _contextsRenderedThisPass.Count;
            try { ReconcileChildren(node, parentContext); }
            catch (Exception exception)
            {
                RecoverBoundary(node, boundary, checkpoint, exception);
            }
        }
        else if (element is NavigationHostElement navigation)
            ReconcileNavigation(node, navigation, isNew ? null : (NavigationHostElement)previousElement, parentContext);
        else ReconcileChildren(node, parentContext);
        element.FinishPatch(node.Control, isNew);
        if (isNew) QueueMove(node.Control, element);
        RecordDiff(node.Control, element, isNew ? null : previousElement);
        return node;
    }

    private MountedNode ReconcileComponent(
        MountedNode? previous,
        ComponentElement element,
        RenderContext? parentContext)
    {
        if (previous is not null &&
            (previous.Element is not ComponentElement oldComponent ||
             oldComponent.ComponentType != element.ComponentType ||
             !StringComparer.Ordinal.Equals(oldComponent.Key, element.Key)))
        {
            Release(previous);
            previous = null;
        }

        bool isNew = previous is null;
        var node = previous ?? new MountedNode(null, element);
        var oldElement = node.Element;
        node.Element = element;
        if (isNew)
        {
            node.Component = element.CreateInstance();
            var rerender = scheduleComponentRender;
            node.ComponentContext = new RenderContext(dispatch, () =>
            {
                node.Dirty = true;
                rerender();
            });
            if (parentContext is not null)
                node.ComponentContext.CopyContextValuesFrom(parentContext);
            node.Component.Attach(node.ComponentContext);
            node.Dirty = true;
        }
        else if (parentContext is not null && node.ComponentContext!.Inherit(parentContext))
        {
            // Propagate changes even through a boundary whose props did not change.
            node.Dirty = true;
        }
        if (isNew || !ReferenceEquals(oldElement, element))
        {
            if (node.Component is IPropsComponent receiver)
                node.Dirty |= receiver.SetProps(element.Props, isNew);
            else if (!isNew)
                node.Dirty |= node.Component!.ShouldUpdate();
        }

        try { RefreshComponent(node, oldElement, isNew); }
        catch
        {
            if (isNew) Release(node);
            throw;
        }
        return node;
    }

    private void RefreshComponent(MountedNode node, Element previous, bool first)
    {
        var previousControl = first ? null : node.Control;
        var oldModifiers = previous.Modifiers;
        var renderStart = System.Diagnostics.Stopwatch.GetTimestamp();
        var rendered = node.Dirty;
        if (rendered)
            RenderComponent(node);
        else
        {
            Skipped++;
            RenderDirty(node.Children[0]);
        }
        node.Control = node.Children[0].Control;
        bool replaced = !ReferenceEquals(previousControl, node.Control);
        if (!first && replaced && previousControl is not null)
            previous.DetachNative(previousControl);
        node.Element.BeforePatch(node.Control, first || replaced ? null : previous);
        if (replaced && previousControl is not null)
            previous.Modifiers.FocusTrap?.ClearContainer(previousControl);
        UpdateElementRef(previous, node.Control, node.Element);
        UpdateFocusTrap(node.Control, previous.Modifiers.FocusTrap, node.Element.Modifiers.FocusTrap, replaced);
        // Removing a boundary modifier restores the output's own value.
        if (!first && oldModifiers != node.Element.Modifiers)
        {
            var output = node.Children[0];
            while (output.Component != null) output = output.Children[0];
            if (output.Element is not (NativeControlElement or WpfNativeInstanceElement))
                ApplyModifiers(node.Control, output.Element.Modifiers);
            foreach (var boundary in NestedBoundaries(node.Children[0]).Reverse())
                ApplyInstanceModifiers(node.Control, boundary.Modifiers);
        }
        ApplyInstanceModifiers(node.Control, node.Element.Modifiers);
        node.Element.FinishPatch(node.Control, first || replaced);
        ReactorDiagnostics.RecordComponent(node.Control, node.Component!, node.ComponentContext!, false,
            ((ComponentElement)node.Element).Props);
        if (rendered) PublishComponent(node.Control, node.Component!, renderStart);
    }

    private static IEnumerable<Element> NestedBoundaries(MountedNode node)
    {
        while (node.Component is not null)
        {
            yield return node.Element;
            node = node.Children[0];
        }
    }

    private void RenderComponent(MountedNode node)
    {
        if (node.Component is null || node.ComponentContext is null)
            return;

        node.Dirty = false;
        _contextsRenderedThisPass.Add(node.ComponentContext);
        using var renderScope = node.ComponentContext.EnterRenderScope();
        node.ComponentContext.BeginRender();
        try
        {
            var output = node.Component.Render();
            node.ComponentContext.EndRender();
            var oldOutput = node.Children.Count == 0 ? null : node.Children[0];
            var outputNode = ReconcileNode(oldOutput, output, node.ComponentContext);
            node.Children = [outputNode];
        }
        catch (Exception exception)
        {
            node.ComponentContext.AbortRender();
            LastError ??= new(exception, Core.RenderErrorSource.ComponentRender, node.Component.GetType().Name, false);
            throw;
        }
    }

    private void RecoverBoundary(MountedNode node, ErrorBoundaryElement boundary, int checkpoint, Exception exception)
    {
        _contextsRenderedThisPass.RemoveRange(checkpoint, _contextsRenderedThisPass.Count - checkpoint);
        foreach (var child in node.Children) Release(child);
        node.Children = [ReconcileNode(null, boundary.Fallback(exception), node.BoundaryContext)];
        SynchronizeVisualChildren(node, [], node.Children);
    }

    private void RenderDirty(MountedNode node)
    {
        if (node.Component is not null)
        {
            RefreshComponent(node, node.Element, first: false);
            return;
        }
        if (node.Element is ErrorBoundaryElement boundary)
        {
            var checkpoint = _contextsRenderedThisPass.Count;
            try { RefreshChildren(node); }
            catch (Exception exception) { RecoverBoundary(node, boundary, checkpoint, exception); }
        }
        else RefreshChildren(node);
    }

    private void RefreshChildren(MountedNode node)
    {
        bool changed = false;
        node.ProtocolChildren.Refresh(this);
        foreach (var child in node.Children)
        {
            var previous = child.Control;
            RenderDirty(child);
            changed |= !ReferenceEquals(child.Control, previous) ||
                       child.Component is not null && node.Element is StackPanelElement;
        }
        if (changed)
            SynchronizeVisualChildren(node, node.Children, node.Children);
    }

    private FrameworkElement CreateControl(Element element)
    {
        FrameworkElement control = element switch
        {
            WpfElement descriptor => descriptor.Create(),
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
            ScrollViewerElement => new ScrollView(),
            ScrollViewElement => new ScrollView(),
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
            case ScrollViewElement scrollViewElement when control is ScrollView scrollView:
                scrollView.ApplyElement(scrollViewElement);
                break;
            case WpfElement descriptor:
                descriptor.Patch(control, previousElement);
                break;
            case TextBlockElement textElement when control is TextBlock textBlock:
                if (AutomationProperties.GetHeadingLevel(textBlock) != textElement.HeadingLevel)
                    AutomationProperties.SetHeadingLevel(textBlock, textElement.HeadingLevel);
                TextBlockRendering.ApplyTextBlock(textBlock, textElement, previousElement as TextBlockElement);
                break;

            case ButtonElement buttonElement when control is Button button:
                if (buttonElement.ContentElement is null)
                    SetIfDifferent(button, button.Content, buttonElement.Text, static (target, value) => target.Content = value);
                var effectiveButtonEnabled = buttonElement.IsDisabledFocusable || buttonElement.IsEnabled;
                SetIfDifferent(button, button.IsEnabled, effectiveButtonEnabled, static (target, value) => target.IsEnabled = value);
                SetIfDifferent(button, KeyboardNavigation.GetIsTabStop(button), buttonElement.IsDisabledFocusable || buttonElement.IsEnabled,
                    static (target, value) => KeyboardNavigation.SetIsTabStop(target, value));
                SetIfDifferent(button, button.Opacity, buttonElement.IsDisabledFocusable ? 0.4 : 1d,
                    static (target, value) => target.Opacity = value);
                SetIfDifferent(button, button.Background, buttonElement.Background ?? SystemColors.ControlBrush, static (target, value) => target.Background = value);
                SetIfDifferent(button, button.Foreground, buttonElement.Foreground ?? SystemColors.ControlTextBrush, static (target, value) => target.Foreground = value);
                SetIfDifferent(button, button.Padding, buttonElement.Padding ?? new Thickness(10, 6, 10, 6), static (target, value) => target.Padding = value);
                break;

            case TextBoxElement textBoxElement when control is TextBox textBox:
            {
                var state = GetEventState(textBox);
                state.IsPatching = true;
                try
                {
                    // An unset value is deliberately a no-op.  This is what
                    // makes the element uncontrolled and preserves text typed
                    // by the user across renders.  An explicit null is still
                    // controlled and maps to WPF's empty Text value.
                    if (textBoxElement.Value.HasValue)
                    {
                        var value = textBoxElement.Value.GetValueOrDefault() ?? string.Empty;
                        if (!StringComparer.Ordinal.Equals(textBox.Text, value))
                        {
                            SetTextPreservingSelection(textBox, value);
                        }
                    }

                    SetIfDifferent(textBox, textBox.IsReadOnly, textBoxElement.IsReadOnly ?? false, static (target, value) => target.IsReadOnly = value);
                    SetIfDifferent(textBox, textBox.Background, textBoxElement.Background ?? SystemColors.WindowBrush, static (target, value) => target.Background = value);
                    SetIfDifferent(textBox, textBox.Foreground, textBoxElement.Foreground ?? SystemColors.WindowTextBrush, static (target, value) => target.Foreground = value);
                    SetIfDifferent(textBox, textBox.Padding, textBoxElement.Padding ?? new Thickness(8, 5, 8, 5), static (target, value) => target.Padding = value);
                    textBox.AcceptsReturn = textBoxElement.AcceptsReturn ?? false;
                    textBox.TextWrapping = textBoxElement.TextWrapping ?? TextWrapping.NoWrap;
                    textBox.MaxLength = textBoxElement.MaxLength;
                    textBox.CharacterCasing = textBoxElement.CharacterCasing;
                    textBox.TextAlignment = textBoxElement.TextAlignment;
                    SpellCheck.SetIsEnabled(textBox, textBoxElement.IsSpellCheckEnabled ?? false);
                    ApplyTextBoxPresentation(textBox, textBoxElement, previousElement as TextBoxElement);
                    TextInputFormattingRuntime.Apply(textBox, textBoxElement, previousElement as TextBoxElement);
                    if (textBoxElement.SelectionStart.HasValue || textBoxElement.SelectionLength.HasValue)
                    {
                        int start = Math.Clamp(textBoxElement.SelectionStart ?? textBox.SelectionStart, 0, textBox.Text.Length);
                        int length = Math.Clamp(textBoxElement.SelectionLength ?? textBox.SelectionLength, 0, textBox.Text.Length - start);
                        if (textBox.SelectionStart != start || textBox.SelectionLength != length)
                            textBox.Select(start, length);
                    }
                }
                finally
                {
                    state.IsPatching = false;
                }
                break;
            }

            case CheckBoxElement checkBoxElement when control is CheckBox checkBox:
            {
                var state = GetEventState(checkBox);
                state.IsPatching = true;
                if (checkBoxElement.ContentElement is null)
                    SetIfDifferent(checkBox, checkBox.Content, checkBoxElement.Label, static (target, value) => target.Content = value);
                checkBox.IsThreeState = checkBoxElement.IsThreeState;
                if (checkBoxElement.IsChecked.HasValue)
                    SetIfDifferent(checkBox, checkBox.IsChecked, checkBoxElement.IsChecked.Value, static (target, value) => target.IsChecked = value);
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
                slider.Orientation = sliderElement.Orientation;
                slider.SmallChange = sliderElement.StepFrequency;
                slider.TickPlacement = sliderElement.TickPlacement;
                slider.TickFrequency = sliderElement.SnapsTo == SliderSnapsTo.Ticks
                    ? sliderElement.TickFrequency : sliderElement.StepFrequency;
                slider.IsSnapToTickEnabled = slider.TickFrequency > 0;
                slider.AutoToolTipPlacement = sliderElement.IsThumbToolTipEnabled
                    ? AutoToolTipPlacement.TopLeft : AutoToolTipPlacement.None;
                if (sliderElement.Header is { } header) AutomationProperties.SetName(slider, header);
                else if (previousElement is SliderElement { Header: not null }) slider.ClearValue(AutomationProperties.NameProperty);
                if (sliderElement.Value.HasValue)
                    SetIfDifferent(slider, slider.Value, sliderElement.Value.Value, static (target, value) => target.Value = value);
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
                SetIfDifferent(border, border.BorderThickness,
                    borderElement.BorderThickness is double thickness ? new Thickness(thickness) : borderElement.NativeThickness ?? default,
                    static (target, value) => target.BorderThickness = value);
                SetIfDifferent(border, border.CornerRadius,
                    borderElement.CornerRadius is double radius ? new CornerRadius(radius) : borderElement.NativeRadius ?? default,
                    static (target, value) => target.CornerRadius = value);
                SetIfDifferent(border, border.Padding, borderElement.Padding ?? new Thickness(0), static (target, value) => target.Padding = value);
                break;

            case ScrollViewerElement scrollViewerElement when control is ScrollViewer scrollViewer:
                if (scrollViewer is ScrollView scroll)
                {
                    scroll.ApplyElement(scrollViewerElement);
                }
                else
                {
                    SetIfDifferent(scrollViewer, scrollViewer.VerticalScrollBarVisibility,
                        scrollViewerElement.VerticalScrollBarVisibility,
                        static (target, value) => target.VerticalScrollBarVisibility = value);
                    SetIfDifferent(scrollViewer, scrollViewer.HorizontalScrollBarVisibility,
                        scrollViewerElement.HorizontalScrollBarVisibility,
                        static (target, value) => target.HorizontalScrollBarVisibility = value);
                }
                break;

        }
    }

    private void ReconcileChildren(MountedNode node, RenderContext? parentContext)
    {
        if (node.Element is WpfNativeInstanceElement or WpfElement { OwnsVisualChildren: true })
        {
            return;
        }

        var nextElements = node.Element.Children;
        var oldNodes = node.Children;
        var keyedCount = nextElements.Count(static child => child.Key is not null);
        if (keyedCount != 0 && keyedCount != nextElements.Count)
            ReactorDiagnostics.Record(node.Control, node.Element, KeyedListDiagnosticKind.NullKey, [], nextElements.Count - keyedCount);
        var duplicates = nextElements.Where(static child => child.Key is not null)
            .GroupBy(static child => child.Key!, StringComparer.Ordinal).Where(static group => group.Count() > 1).ToArray();
        if (duplicates.Length != 0)
        {
            ReactorDiagnostics.Record(node.Control, node.Element, KeyedListDiagnosticKind.DuplicateKey,
                duplicates.Select(static group => group.Key).ToArray(), duplicates.Sum(static group => group.Count() - 1));
            throw new InvalidOperationException($"Duplicate element key '{duplicates[0].Key}' among siblings.");
        }
        var oldByKey = oldNodes
            .Where(static child => child.Element.Key is not null)
            .ToDictionary(static child => child.Element.Key!, StringComparer.Ordinal);
        var oldUnkeyed = oldNodes.Where(static child => child.Element.Key is null).ToArray();
        var nextNodes = new List<MountedNode>(nextElements.Count);
        var used = new HashSet<MountedNode>(ReferenceEqualityComparer.Instance);
        var unkeyedIndex = 0;

        foreach (var element in nextElements)
        {
            MountedNode? match = null;
            if (element.Key is { } key)
            {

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

            nextNodes.Add(ReconcileNode(match, element, parentContext));
        }

        foreach (var oldNode in oldNodes)
        {
            if (!used.Contains(oldNode))
            {
                Release(oldNode);
            }
        }

        node.Children = nextNodes;

        SynchronizeVisualChildren(node, oldNodes, nextNodes);
        if (node.Element is WpfElement descriptor)
            descriptor.AfterChildren(node.Control);
    }

    private void SynchronizeVisualChildren(
        MountedNode node,
        IReadOnlyList<MountedNode> oldNodes,
        IReadOnlyList<MountedNode> nextNodes)
    {
        if (node.Element is IChildPresenter presenter)
        {
            presenter.Present(node.Control, nextNodes.Select(child => child.Control).ToArray());
            return;
        }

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
                else if (node.Element is not (ButtonElement or CheckBoxElement) &&
                    !HasNativeProperty(node.Element, ContentControl.ContentProperty) && oldNodes.Count > 0)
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
                // Gap tracks occupy the odd indices, including gaps inside a cell span.
                var rowStep = node.Element is GridElement { RowSpacing: > 0 } ? 2 : 1;
                var columnStep = node.Element is GridElement { ColumnSpacing: > 0 } ? 2 : 1;
                Grid.SetRow(control, Math.Max(0, child.Element.GridRow) * rowStep);
                Grid.SetColumn(control, Math.Max(0, child.Element.GridColumn) * columnStep);
                Grid.SetRowSpan(control, (Math.Max(1, child.Element.RowSpan) - 1) * rowStep + 1);
                Grid.SetColumnSpan(control, (Math.Max(1, child.Element.ColumnSpan) - 1) * columnStep + 1);
            }
            else if (panel is Canvas)
            {
                ModifierRuntime.PlaceOnCanvas(control, child.Element);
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

    // Slot visuals belong to the native property, never to the normal Content/Items list.
    // ProtocolChildScope also follows changes of a nested component's root between parent renders.
    private void PresentSlot(MountedNode node, object property, WpfElementSlot slot, RenderContext? context)
    {
        var slots = node.Presenters ??= [];
        if (!slots.TryGetValue(property, out var presenter))
        {
            // A child previously supplied via children belongs to the outgoing render.
            // Don't let SetCurrentValue preserve it as the property's native default.
            if (property is DependencyProperty dp && node.Control.ReadLocalValue(dp) is UIElement previous &&
                node.Children.Any(child => ReferenceEquals(child.Control, previous)))
                node.Control.ClearValue(dp);
            if (property is PropertyInfo { Name: nameof(Decorator.Child) } &&
                node.Control is Decorator { Child: { } child } decorator &&
                node.Children.Any(item => ReferenceEquals(item.Control, child)))
                decorator.Child = null;
            slots.Add(property, presenter = new NativePresenter(node.Control, property));
        }

        var visual = presenter.Visual is null && slot.Child is null ? null :
            node.ProtocolChildren.Reconcile(this, presenter.Visual, slot.Child, context, presenter.Write);
        presenter.Write(visual ?? (object?)slot.Text);
    }

    internal sealed class NativePresenter(FrameworkElement control, object property)
    {
        private object? _written;
        private object? _prior;
        internal UIElement? Visual => _written as UIElement;

        internal void Write(object? value)
        {
            if (property is DependencyProperty dp)
            {
                // Preserve local values, bindings, dynamic resources and style lookup.
                if (!Equals(control.GetValue(dp), value))
                    control.SetCurrentValue(dp, value);
            }
            else
            {
                var clr = (PropertyInfo)property;
                var current = clr.GetValue(control);
                if (!ReferenceEquals(current, _written)) _prior = current;
                if (!Equals(current, value)) clr.SetValue(control, value);
            }
            _written = value;
        }

        internal void Restore()
        {
            if (property is DependencyProperty dp)
            {
                // Invalidation drops SetCurrentValue's overlay. ClearValue would erase
                // the constructor's local value or a binding installed by the control.
                if (ReferenceEquals(control.GetValue(dp), _written) &&
                    DependencyPropertyHelper.GetValueSource(control, dp).IsCurrent)
                    control.InvalidateProperty(dp);
            }
            else if (property is PropertyInfo clr && ReferenceEquals(clr.GetValue(control), _written))
                clr.SetValue(control, _prior);
        }
    }

    private void PatchNativeControl(
        MountedNode node,
        NativeControlElement element,
        NativeControlElement? previousElement,
        RenderContext? context)
    {
        var control = node.Control;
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

            var hasContentChild = element.Items.Count > 0 && control is ContentControl;
            var hasDecoratorChild = element.Items.Count > 0 && control is Decorator;
            if (node.Presenters is { Count: > 0 } presenters)
            {
                foreach (var (property, presenter) in presenters.ToArray())
                {
                    bool keep = property is DependencyProperty dp
                        ? nextProperties.GetValueOrDefault(dp) is WpfElementSlot &&
                            !(hasContentChild && dp == ContentControl.ContentProperty)
                        : nextClrProperties.GetValueOrDefault((PropertyInfo)property) is WpfElementSlot &&
                            !(hasDecoratorChild && ((PropertyInfo)property).Name == nameof(Decorator.Child));
                    if (keep) continue;
                    presenter.Restore();
                    if (presenter.Visual is { } visual)
                        node.ProtocolChildren.Reconcile(this, visual, null, context);
                    presenters.Remove(property);
                }
            }

            if (previousElement is not null)
            {
                // Retire values assigned by the old factory before a presenter takes over.
                // Values supplied by the control itself must survive that transition.
                foreach (var (dp, previous) in previousProperties)
                {
                    if (previous is WpfElementSlot) continue;
                    if (nextProperties.TryGetValue(dp, out var next) &&
                        (next is not WpfElementSlot || !IsNativeDependencyPropertyValueCurrent(control, dp, previous)))
                        continue;
                    if (!ReferenceEquals(control.ReadLocalValue(dp), DependencyProperty.UnsetValue))
                        control.ClearValue(dp);
                }

                var defaults = _clrPropertyDefaults.GetValue(control, static _ => new Dictionary<PropertyInfo, object?>());
                foreach (var previous in previousElement.ClrProperties)
                {
                    if (previous.Value is WpfElementSlot) continue;
                    if (nextClrProperties.TryGetValue(previous.Property, out var next) &&
                        (next is not WpfElementSlot || !Equals(previous.Property.GetValue(control), previous.Value)))
                        continue;
                    if (defaults.TryGetValue(previous.Property, out var defaultValue))
                        previous.Property.SetValue(control, defaultValue);
                }
            }

            foreach (var property in nextProperties)
            {
                if (hasContentChild && property.Key == ContentControl.ContentProperty)
                {
                    continue;
                }

                if (property.Value is WpfElementSlot slot)
                {
                    PresentSlot(node, property.Key, slot, context);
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
                if (hasDecoratorChild && property.Key.Name == nameof(Decorator.Child)) continue;
                if (!clrDefaults.ContainsKey(property.Key))
                {
                    clrDefaults.Add(property.Key, property.Key.GetValue(control));
                }

                if (property.Value is WpfElementSlot slot)
                    PresentSlot(node, property.Key, slot, context);
                else if (!Equals(property.Key.GetValue(control), property.Value))
                    property.Key.SetValue(control, property.Value);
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
        foreach (var child in root.Children.Concat(root.ProtocolChildren.Nodes))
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
        if (child is WpfNativeInstanceElement or ComponentElement)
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

        if (child is (WpfNativeInstanceElement or ComponentElement) && !hasMarginModifier)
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
        var columns = element.Definition is { } definition
            ? Array.ConvertAll(definition.Columns, static t => (GridLength)t) : element.Columns;
        var rows = element.Definition is { } rowDefinition
            ? Array.ConvertAll(rowDefinition.Rows, static t => (GridLength)t) : element.Rows;
        UpdateGridTracks(grid, Space(columns, element.ColumnSpacing), Space(rows, element.RowSpacing));
        for (int i = 0; i < grid.ColumnDefinitions.Count; i++)
        {
            var track = element.ColumnSpacing <= 0 ? element.Definition?.Columns[i]
                : i % 2 == 0 ? element.Definition?.Columns[i / 2] : null;
            grid.ColumnDefinitions[i].MinWidth = track?.Min ?? 0;
            grid.ColumnDefinitions[i].MaxWidth = track?.Max ?? double.PositiveInfinity;
        }
        for (int i = 0; i < grid.RowDefinitions.Count; i++)
        {
            var track = element.RowSpacing <= 0 ? element.Definition?.Rows[i]
                : i % 2 == 0 ? element.Definition?.Rows[i / 2] : null;
            grid.RowDefinitions[i].MinHeight = track?.Min ?? 0;
            grid.RowDefinitions[i].MaxHeight = track?.Max ?? double.PositiveInfinity;
        }

        static IReadOnlyList<GridLength> Space(IReadOnlyList<GridLength> tracks, double gap)
        {
            if (!double.IsFinite(gap) || gap < 0) throw new ArgumentOutOfRangeException(nameof(gap));
            if (gap == 0 || tracks.Count < 2) return tracks;
            var result = new GridLength[tracks.Count * 2 - 1];
            for (int i = 0; i < result.Length; i++)
                result[i] = i % 2 == 0 ? tracks[i / 2] : new GridLength(gap);
            return result;
        }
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
                button.Click += (_, _) =>
                {
                    if (state.Current is ButtonElement element && !element.IsDisabledFocusable)
                    {
                        if (element.Command is { } command)
                            Factories.InvokeCommand(command);
                        else
                            element.OnClick?.Invoke();
                    }
                };
                break;

            case TextBox textBox:
                textBox.TextChanged += (_, _) =>
                {
                    if (_textBoxPresentationStates.TryGetValue(textBox, out var presentation))
                    {
                        UpdateTextBoxPlaceholder(textBox, presentation);
                    }

                    if (!state.IsPatching && state.Current is TextBoxElement element)
                    {
                        if (TextInputFormattingRuntime.TryHandleUserTextChanged(textBox, out var value))
                            element.OnChanged?.Invoke(value);
                    }
                };
                textBox.SelectionChanged += (_, _) =>
                {
                    if (!state.IsPatching && state.Current is TextBoxElement input)
                        input.OnSelectionChanged?.Invoke(textBox.SelectedText, textBox.SelectionStart, textBox.SelectionLength);
                };
                textBox.Loaded += (_, _) =>
                {
                    if (state.Current is TextBoxElement current)
                        TextInputFormattingRuntime.Apply(textBox, current, null);
                    if (_textBoxPresentationStates.TryGetValue(textBox, out var presentation))
                    {
                        UpdateTextBoxPlaceholder(textBox, presentation);
                        if (presentation.Adorner is null && !string.IsNullOrEmpty(presentation.PlaceholderText))
                        {
                            // The host's adorner layer may join the visual tree after Loaded.
                            textBox.Dispatcher.InvokeAsync(() =>
                            {
                                if (textBox.IsLoaded && state.Current is TextBoxElement)
                                    UpdateTextBoxPlaceholder(textBox, presentation);
                            }, System.Windows.Threading.DispatcherPriority.Loaded);
                        }
                    }
                };
                textBox.Unloaded += (_, _) =>
                {
                    if (_textBoxPresentationStates.TryGetValue(textBox, out var presentation))
                    {
                        RemoveTextBoxPlaceholder(presentation);
                    }
                    TextInputFormattingRuntime.Clear(textBox);
                };
                textBox.LostFocus += (_, _) => TextInputFormattingRuntime.Commit(textBox);
                break;

            case CheckBox checkBox:
                void CheckedChanged(object sender, RoutedEventArgs args)
                {
                    if (!state.IsPatching && state.Current is CheckBoxElement element)
                    {
                        if (element.OnCheckedStateChanged is { } notify) notify(checkBox.IsChecked);
                        else if (checkBox.IsChecked is bool value) element.OnIsCheckedChanged?.Invoke(value);
                    }
                }
                checkBox.Checked += CheckedChanged;
                checkBox.Unchecked += CheckedChanged;
                checkBox.Indeterminate += CheckedChanged;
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

            case ScrollViewer scrollViewer:
                scrollViewer.ScrollChanged += (_, args) =>
                {
                    if (state.IsPatching || !ReferenceEquals(scrollViewer, args.OriginalSource)) return;
                    switch (state.Current)
                    {
                        case ScrollViewerElement element:
                            element.OnViewChanged?.Invoke(new ScrollViewerViewChangedEventArgs(args));
                            break;
                        case ScrollViewElement element:
                            element.OnViewChanged?.Invoke();
                            break;
                    }
                };
                break;
        }
    }

    private EventState GetEventState(FrameworkElement control) =>
        _eventStates.GetValue(control, static _ => new EventState());

    private void Release(MountedNode node)
    {
        node.Navigation?.Detach();
        if (node.NavigationCache is not null)
        {
            var cached = new List<MountedNode>();
            node.NavigationCache.Clear(cached);
            node.NavigationCache = null;
            foreach (var page in cached)
                Release(page);
        }
        if (node.Control is { } control)
        {
            PrepareMove(control, node.Element);
            ReactorDiagnostics.Release(control);
            node.Element.DetachNative(control);
            node.ProtocolHandler?.Unmount(new Core.V1Protocol.UnmountContext(this), node.Element, control);
            DetachReactorState(control);
            if (node.Element is WpfElement descriptor)
                descriptor.Release(control);
            node.Element.Modifiers.FocusTrap?.ClearContainer(control);
            if (node.Element.FrameworkElementRef is { } elementRef && ReferenceEquals(elementRef.Current, control))
            {
                elementRef.Current = null;
            }
        }

        foreach (var child in node.Children)
        {
            Release(child);
        }

        if (node.Control is TextBox textBox &&
            _textBoxPresentationStates.TryGetValue(textBox, out var presentation))
        {
            RemoveTextBoxPlaceholder(presentation);
            _textBoxPresentationStates.Remove(textBox);
        }
        if (node.Control is TextBox releasedTextBox)
            TextInputFormattingRuntime.Clear(releasedTextBox);

        if (node.Presenters is { } presenters)
        {
            foreach (var presenter in presenters.Values) presenter.Restore();
            presenters.Clear();
        }
        node.ProtocolChildren.Release(this);
        node.Children.Clear();
        if (node.Control is { } releasedControl && _eventStates.TryGetValue(releasedControl, out var state))
        {
            state.Current = null;
        }

        node.ComponentContext?.Dispose();
        node.Component?.Detach();
        node.ComponentContext = null;
        node.Component = null;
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

    private void ApplyTextBoxPresentation(
        TextBox textBox,
        TextBoxElement element,
        TextBoxElement? previousElement)
    {
        var presentation = _textBoxPresentationStates.GetValue(
            textBox,
            static _ => new TextBoxPresentationState());

        if (!StringComparer.Ordinal.Equals(presentation.PlaceholderText, element.PlaceholderText))
        {
            presentation.PlaceholderText = element.PlaceholderText;
            UpdateTextBoxPlaceholder(textBox, presentation);
        }

        // WPF's stock TextBox has no PlaceholderText or Header dependency
        // properties.  Keep the native TextBox as the mounted element while
        // exposing a visible placeholder adorner and useful native fallbacks:
        // the placeholder is also a tooltip/help text and the header becomes
        // the automation name.  Clear only values that this element supplied.
        if (!StringComparer.Ordinal.Equals(previousElement?.PlaceholderText, element.PlaceholderText))
        {
            if (element.PlaceholderText is null)
            {
                textBox.ClearValue(FrameworkElement.ToolTipProperty);
                textBox.ClearValue(AutomationProperties.HelpTextProperty);
            }
            else
            {
                textBox.ToolTip = element.PlaceholderText;
                AutomationProperties.SetHelpText(textBox, element.PlaceholderText);
            }
        }

        if (element.Description is { } description)
            AutomationProperties.SetHelpText(textBox, description);
        else if (previousElement?.Description is not null)
        {
            if (element.PlaceholderText is { } hint) AutomationProperties.SetHelpText(textBox, hint);
            else textBox.ClearValue(AutomationProperties.HelpTextProperty);
        }

        if (!StringComparer.Ordinal.Equals(previousElement?.Header, element.Header))
        {
            if (element.Header is null)
            {
                textBox.ClearValue(AutomationProperties.NameProperty);
            }
            else
            {
                AutomationProperties.SetName(textBox, element.Header);
            }
        }
    }

    private static void UpdateTextBoxPlaceholder(TextBox textBox, TextBoxPresentationState presentation)
    {
        var placeholder = presentation.PlaceholderText;
        if (string.IsNullOrEmpty(placeholder))
        {
            RemoveTextBoxPlaceholder(presentation);
            return;
        }

        if (presentation.Adorner is null && textBox.IsLoaded)
        {
            var layer = AdornerLayer.GetAdornerLayer(textBox);
            if (layer is not null)
            {
                var adorner = new TextBoxPlaceholderAdorner(textBox, placeholder);
                presentation.Layer = layer;
                presentation.Adorner = adorner;
                layer.Add(adorner);
            }
        }

        if (presentation.Adorner is { } currentAdorner)
        {
            currentAdorner.SetPlaceholder(placeholder);
            currentAdorner.Visibility = string.IsNullOrEmpty(textBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private static void RemoveTextBoxPlaceholder(TextBoxPresentationState presentation)
    {
        if (presentation.Adorner is { } adorner && presentation.Layer is { } layer)
        {
            layer.Remove(adorner);
        }

        presentation.Adorner = null;
        presentation.Layer = null;
    }

    private static void SetTextPreservingSelection(TextBox textBox, string value)
    {
        var selectionStart = textBox.SelectionStart;
        var selectionLength = textBox.SelectionLength;
        textBox.Text = value;

        // WPF resets the selection when Text is assigned.  Restoring the
        // clamped range keeps a rerender from moving the user's caret when a
        // controlled value actually changes.
        var start = Math.Clamp(selectionStart, 0, textBox.Text.Length);
        var length = Math.Clamp(selectionLength, 0, textBox.Text.Length - start);
        textBox.Select(start, length);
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

    internal sealed class MountedNode(FrameworkElement? control, Element element)
    {
        // During the first render a component has no visual until its child mounts.
        public FrameworkElement Control { get; set; } = control!;
        public Element Element { get; set; } = element;
        internal Core.V1Protocol.IHandlerEntry? ProtocolHandler { get; init; }
        internal ProtocolChildScope ProtocolChildren { get; } = new();
        public Dictionary<object, NativePresenter>? Presenters { get; set; }
        public List<MountedNode> Children { get; set; } = [];
        public Component? Component { get; set; }
        public RenderContext? ComponentContext { get; set; }
        public RenderContext? BoundaryContext { get; set; }
        public NavigationBinding? Navigation { get; set; }
        public NavigationPageCache? NavigationCache { get; set; }
        public bool Dirty { get; set; }
    }

    private sealed class EventState
    {

        public Element? Current { get; set; }
        public bool IsPatching { get; set; }
        public HashSet<EventInfo> NativeEventsAttached { get; } = [];
    }

    private sealed class TextBoxPresentationState
    {
        public string? PlaceholderText { get; set; }
        public AdornerLayer? Layer { get; set; }
        public TextBoxPlaceholderAdorner? Adorner { get; set; }
    }

    private sealed class TextBoxPlaceholderAdorner : Adorner
    {
        private readonly TextBlock _placeholder;

        public TextBoxPlaceholderAdorner(TextBox textBox, string placeholder)
            : base(textBox)
        {
            IsHitTestVisible = false;
            _placeholder = new TextBlock
            {
                Text = placeholder,
                Foreground = SystemColors.GrayTextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                IsHitTestVisible = false
            };
            AddVisualChild(_placeholder);
            AddLogicalChild(_placeholder);
        }

        public void SetPlaceholder(string placeholder)
        {
            _placeholder.Text = placeholder;
            InvalidateMeasure();
            InvalidateArrange();
        }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) =>
            index == 0
                ? _placeholder
                : throw new ArgumentOutOfRangeException(nameof(index));

        protected override Size MeasureOverride(Size constraint)
        {
            _placeholder.Measure(constraint);
            return AdornedElement.RenderSize;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var textBox = (TextBox)AdornedElement;
            var padding = textBox.Padding;
            var width = Math.Max(0, finalSize.Width - padding.Left - padding.Right);
            var height = Math.Max(0, finalSize.Height - padding.Top - padding.Bottom);
            _placeholder.Arrange(new Rect(padding.Left, padding.Top, width, height));
            return finalSize;
        }
    }

    private sealed class NameScopeState(NameScope scope)
    {
        public NameScope Scope { get; } = scope;
        public HashSet<string> RegisteredNames { get; } = new(StringComparer.Ordinal);
    }

    private sealed record AppliedStackMargin(Thickness BaseMargin, Thickness AppliedMargin);
}
