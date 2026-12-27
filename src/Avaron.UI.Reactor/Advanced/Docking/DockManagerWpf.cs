using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Avaron.UI.Reactor.Docking.Native;

namespace Avaron.UI.Reactor.Docking;

/// <summary>
/// Small WPF renderer for the platform independent docking model.  The model
/// and persistence APIs are shared with the WinUI implementation; this class
/// supplies the native visual tree used by the WPF Reactor host.
/// </summary>
internal static class DockManagerWpf
{
    private static readonly ConditionalWeakTable<DockHostControl, DockRuntime> Runtimes = new();

    internal static FrameworkElement Create(DockManager manager)
    {
        var host = new DockHostControl();
        var runtime = Runtimes.GetValue(host, static _ => new DockRuntime());
        runtime.Host = host;
        runtime.Render(manager);
        return host;
    }

    internal static void Patch(FrameworkElement control, DockManager manager, DockManager? previous)
    {
        if (control is not DockHostControl host)
            return;
        var runtime = Runtimes.GetValue(host, static _ => new DockRuntime());
        runtime.Host = host;
        runtime.Render(manager);
    }

    internal static void Release(FrameworkElement control)
    {
        if (control is not DockHostControl host || !Runtimes.TryGetValue(host, out var runtime))
            return;
        runtime.Release();
        Runtimes.Remove(host);
    }

    private sealed class DockHostControl : Grid { }

    private sealed class DockRuntime
    {
        internal DockHostControl? Host;
        internal DockManager? Manager;
        internal DockHostModel? Model;
        private DockHostRecord? _registryRecord;
        private readonly Dictionary<FrameworkElement, Reconciler> _childRenderers = new();
        private DockNode? _layoutOverride;
        private DockNode? _lastExternalLayout;
        private DockableContent? _activeOverride;
        private DockableContent? _lastExternalActive;
        private readonly Dictionary<string, double[]> _splitRatios = new(StringComparer.Ordinal);

        internal void Render(DockManager manager)
        {
            if (Host is null) return;
            Manager = manager;
            // A manager is controlled by its Layout prop. Keep a local override only while the
            // parent keeps passing the same layout shape; once the parent supplies a different
            // tree, its value wins and the old override is discarded.
            if (_lastExternalLayout is not null && !SameLayout(_lastExternalLayout, manager.Layout))
            {
                _layoutOverride = null;
                _activeOverride = null;
            }
            if (!ReferenceEquals(_lastExternalActive, manager.ActiveDocument) && _lastExternalActive is not null)
                _activeOverride = null;
            _lastExternalLayout = manager.Layout;
            _lastExternalActive = manager.ActiveDocument;
            Model ??= new DockHostModel();
            Model.LayoutStrategy = manager.LayoutStrategy;
            Model.Root = _layoutOverride ?? manager.Layout;
            Model.LeftSide = AsTools(manager.LeftSide);
            Model.TopSide = AsTools(manager.TopSide);
            Model.RightSide = AsTools(manager.RightSide);
            Model.BottomSide = AsTools(manager.BottomSide);
            Model.ActiveContent = _activeOverride ?? manager.ActiveDocument ?? FindFirst(Model.Root);
            Model.OnMutationQueued = () => QueueRender(manager);

            DrainPending(manager);
            foreach (var renderer in _childRenderers.Values) renderer.Reset();
            _childRenderers.Clear();
            Host.Children.Clear();
            var shell = new DockPanel();
            AddSideStrip(shell, Model.LeftSide, Dock.Left);
            AddSideStrip(shell, Model.TopSide, Dock.Top);
            AddSideStrip(shell, Model.RightSide, Dock.Right);
            AddSideStrip(shell, Model.BottomSide, Dock.Bottom);
            var root = BuildNode(Model.Root, "0");
            if (root is not null) shell.Children.Add(root);
            Host.Children.Add(shell);
            if (manager.ShowDropTargets)
            {
                var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
                var targets = new[] { DockTarget.DockLeft, DockTarget.DockTop, DockTarget.Center, DockTarget.DockRight, DockTarget.DockBottom };
                foreach (var target in targets)
                {
                    var button = new Button { Content = target.ToString(), Tag = target, Opacity = .85, Margin = new Thickness(4) };
                    button.Click += (_, _) => manager.OnDropTargetConfirmed?.Invoke(target);
                    overlay.Children.Add(button);
                }
                Panel.SetZIndex(overlay, 100);
                Host.Children.Add(overlay);
            }
            Host.ToolTip = manager.PersistenceId;
            _registryRecord ??= DockHostRegistry.Register(manager);
            _registryRecord._ref.SetTarget(manager);
        }

        private void QueueRender(DockManager manager)
        {
            if (Host is null) return;
            Host.Dispatcher.BeginInvoke(new Action(() => Render(manager)), DispatcherPriority.DataBind);
        }

        private static bool SameLayout(DockNode? a, DockNode? b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null || a.GetType() != b.GetType()) return false;
            return (a, b) switch
            {
                (DockableContent x, DockableContent y) =>
                    Equals(x.Key, y.Key) && x.Title == y.Title,
                (DockSplit x, DockSplit y) => x.Orientation == y.Orientation
                    && x.Children.Count == y.Children.Count
                    && x.Children.Zip(y.Children).All(pair => SameLayout(pair.First, pair.Second)),
                (DockTabGroup x, DockTabGroup y) => x.SelectedIndex == y.SelectedIndex
                    && x.Documents.Count == y.Documents.Count
                    && x.Documents.Zip(y.Documents).All(pair => SameLayout(pair.First, pair.Second)),
                _ => false,
            };
        }

        private static IReadOnlyList<ToolWindow> AsTools(IReadOnlyList<DockableContent>? values) =>
            values?.OfType<ToolWindow>().ToArray() ?? Array.Empty<ToolWindow>();

        private void DrainPending(DockManager manager)
        {
            if (Model is null || Model.Pending.Count == 0) return;
            var queue = Model.Pending.ToArray();
            Model.Pending.Clear();
            foreach (var op in queue)
            {
                switch (op)
                {
                    case PendingMutation.DockOp dock:
                        ApplyDock(dock.Content, dock.Target);
                        break;
                    case PendingMutation.DockToGroupOp group:
                        ApplyDockToGroup(group.Content, group.TargetGroup, group.Target);
                        break;
                    case PendingMutation.FloatOp floating:
                        var floatingArgs = new DockContentFloatingEventArgs { Content = floating.Content };
                        manager.OnContentFloating?.Invoke(floatingArgs);
                        if (floatingArgs.Cancel) break;
                        if (Model.Root is not null)
                            (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, floating.Content);
                        Model.Floating = [new FloatingDockWindow
                        {
                            Id = floating.Content.Key ?? Guid.NewGuid(),
                            Contents = [floating.Content], Width = floating.Content.Width ?? 480,
                            Height = floating.Content.Height ?? 320
                        }];
                        StoreLayout(Model.Root);
                        PublishLayoutChanged(manager);
                        manager.OnContentFloated?.Invoke(new DockContentFloatedEventArgs { Content = floating.Content });
                        break;
                    case PendingMutation.HideOp hidden:
                        var hidingArgs = new DockToolWindowHidingEventArgs { ToolWindow = hidden.ToolWindow };
                        manager.OnToolWindowHiding?.Invoke(hidingArgs);
                        if (hidingArgs.Cancel) break;
                        if (Model.Root is not null)
                            (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, hidden.ToolWindow);
                        StoreLayout(Model.Root);
                        PublishLayoutChanged(manager);
                        manager.OnToolWindowHidden?.Invoke(new DockToolWindowHiddenEventArgs { ToolWindow = hidden.ToolWindow });
                        break;
                    case PendingMutation.ShowOp shown:
                        ApplyDock(shown.Content, DockTarget.Center);
                        break;
                    case PendingMutation.CloseOp close:
                        if (close.Content is ToolWindow tw && tw.CanHide)
                        {
                            var closingTool = new DockToolWindowClosingEventArgs { ToolWindow = tw };
                            manager.OnToolWindowClosing?.Invoke(closingTool);
                            if (closingTool.Cancel) break;
                            if (Model.Root is not null) (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, tw);
                            StoreLayout(Model.Root);
                            PublishLayoutChanged(manager);
                            manager.OnToolWindowClosed?.Invoke(new DockToolWindowClosedEventArgs { ToolWindow = tw });
                        }
                        else if (Model.Root is not null)
                        {
                            var closingDoc = new DockDocumentClosingEventArgs { Document = close.Content };
                            manager.OnDocumentClosing?.Invoke(closingDoc);
                            if (closingDoc.Cancel) break;
                            (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, close.Content);
                            StoreLayout(Model.Root);
                            PublishLayoutChanged(manager);
                            manager.OnDocumentClosed?.Invoke(new DockDocumentClosedEventArgs { Document = close.Content });
                        }
                        break;
                    case PendingMutation.ActivateOp active:
                        var old = Model.ActiveContent;
                        Model.ActiveContent = active.Content;
                        _activeOverride = active.Content;
                        if (!ReferenceEquals(old, active.Content))
                            manager.OnActiveContentChanged?.Invoke(new DockActiveContentChangedEventArgs
                            {
                                PreviousContent = old, ActiveContent = active.Content
                            });
                        break;
                    case PendingMutation.PinToSideOp pin:
                        if (Model.Root is not null) (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, pin.ToolWindow);
                        AddSide(pin.ToolWindow, pin.Side);
                        StoreLayout(Model.Root);
                        PublishLayoutChanged(manager);
                        break;
                }
            }
        }

        private void ApplyDock(DockableContent content, DockTarget target)
        {
            if (Model is null) return;
            var docking = new DockContentDockingEventArgs { Content = content, Target = target };
            Manager?.OnContentDocking?.Invoke(docking);
            if (docking.Cancel) return;
            var changing = new DockLayoutChangingEventArgs();
            Manager?.OnLayoutChanging?.Invoke(changing);
            if (changing.Cancel) return;
            if (Model.Root is not null) (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, content);
            Model.Root = DockLayoutOps.InsertPaneAtTarget(Model.Root, content, target);
            StoreLayout(Model.Root);
            Manager?.OnContentDocked?.Invoke(new DockContentDockedEventArgs { Content = content, Target = target });
            PublishLayoutChanged(Manager);
        }

        private void ApplyDockToGroup(DockableContent content, DockTabGroup targetGroup, DockTarget target)
        {
            if (Model is null) return;
            if (Model.Root is not null) (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, content);
            Model.Root = DockLayoutOps.InsertPaneAtTarget(Model.Root, content, target);
            StoreLayout(Model.Root);
            Manager?.OnContentDocked?.Invoke(new DockContentDockedEventArgs { Content = content, Target = target });
            PublishLayoutChanged(Manager);
        }

        private void StoreLayout(DockNode? root)
        {
            _layoutOverride = root;
            if (Model is not null) Model.Root = root;
        }

        private void PublishLayoutChanged(DockManager? manager, DockNode? root = null)
        {
            if (manager is null) return;
            manager.OnLayoutChanged?.Invoke(new DockLayoutChangedEventArgs());
            manager.OnLiveLayoutChanged?.Invoke(root ?? Model?.Root);
        }

        private void AddSide(ToolWindow tool, DockSide side)
        {
            if (Model is null) return;
            var list = side switch
            {
                DockSide.Left => Model.LeftSide,
                DockSide.Top => Model.TopSide,
                DockSide.Right => Model.RightSide,
                _ => Model.BottomSide,
            };
            Model.LeftSide = side == DockSide.Left ? list.Append(tool).ToArray() : Model.LeftSide;
            Model.TopSide = side == DockSide.Top ? list.Append(tool).ToArray() : Model.TopSide;
            Model.RightSide = side == DockSide.Right ? list.Append(tool).ToArray() : Model.RightSide;
            Model.BottomSide = side == DockSide.Bottom ? list.Append(tool).ToArray() : Model.BottomSide;
        }

        private FrameworkElement? BuildNode(DockNode? node, string path)
        {
            return node switch
            {
                null => null,
                DockSplit split => BuildSplit(split, path),
                DockTabGroup group => BuildTabs(group),
                DockableContent pane => BuildPane(pane),
                _ => null,
            };
        }

        private FrameworkElement BuildSplit(DockSplit split, string path)
        {
            var grid = new Grid();
            bool horizontal = split.Orientation == Orientation.Horizontal;
            var ratios = GetRatios(path, split.Children.Count);
            for (var i = 0; i < split.Children.Count; i++)
            {
                var definition = new GridLength(ratios[i], GridUnitType.Star);
                if (horizontal) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = definition });
                else grid.RowDefinitions.Add(new RowDefinition { Height = definition });
                if (i + 1 < split.Children.Count)
                {
                    if (horizontal) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                    else grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
                }
            }
            for (int i = 0; i < split.Children.Count; i++)
            {
                var child = BuildNode(split.Children[i], path + "/" + i);
                if (child is null) continue;
                var slot = i * 2;
                if (horizontal) Grid.SetColumn(child, slot); else Grid.SetRow(child, slot);
                grid.Children.Add(child);
                if (i + 1 < split.Children.Count)
                {
                    var splitter = new GridSplitter
                    {
                        Background = Brushes.Transparent,
                        ShowsPreview = false,
                        ResizeDirection = horizontal ? GridResizeDirection.Columns : GridResizeDirection.Rows,
                        ResizeBehavior = GridResizeBehavior.PreviousAndNext,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        Tag = new SplitterTag(path, i, horizontal, split.Children.Count),
                    };
                    if (horizontal)
                    {
                        Grid.SetColumn(splitter, slot + 1);
                        splitter.Cursor = System.Windows.Input.Cursors.SizeWE;
                    }
                    else
                    {
                        Grid.SetRow(splitter, slot + 1);
                        splitter.Cursor = System.Windows.Input.Cursors.SizeNS;
                    }
                    splitter.DragCompleted += (_, _) => CommitSplitter(grid, splitter);
                    grid.Children.Add(splitter);
                }
            }
            return grid;
        }

        private sealed record SplitterTag(string Path, int Index, bool Horizontal, int Count);

        private double[] GetRatios(string path, int count)
        {
            var source = Manager?.SplitRatios?.GetValueOrDefault(path)
                ?? _splitRatios.GetValueOrDefault(path);
            if (source is null || source.Length != count || source.Sum() <= 0)
                return Enumerable.Repeat(1d / Math.Max(1, count), count).ToArray();
            var normalized = source.Select(value => Math.Max(0, value)).ToArray();
            var sum = normalized.Sum();
            for (var i = 0; i < normalized.Length; i++) normalized[i] /= sum;
            return normalized;
        }

        private void CommitSplitter(Grid grid, GridSplitter splitter)
        {
            if (splitter.Tag is not SplitterTag tag || tag.Count < 2) return;
            var sizes = new double[tag.Count];
            for (var i = 0; i < tag.Count; i++)
            {
                var index = i * 2;
                sizes[i] = tag.Horizontal
                    ? grid.ColumnDefinitions[index].ActualWidth
                    : grid.RowDefinitions[index].ActualHeight;
            }
            var total = sizes.Sum();
            if (!(total > 0)) return;
            var ratios = sizes.Select(size => size / total).ToArray();
            if (Manager?.SplitRatios is { } external)
                external[tag.Path] = ratios;
            else
                _splitRatios[tag.Path] = ratios;
            Manager?.OnSplitterDragCompleted?.Invoke();
        }

        private FrameworkElement BuildTabs(DockTabGroup group)
        {
            var tabs = new TabControl { TabStripPlacement = group.TabPosition == TabPosition.Bottom ? Dock.Bottom : Dock.Top };
            var selected = group.SelectedIndex >= 0 ? group.SelectedIndex : 0;
            if (_activeOverride is { } active)
            {
                var activeIndex = -1;
                for (var i = 0; i < group.Documents.Count; i++)
                    if (ReferenceEquals(group.Documents[i], active))
                    {
                        activeIndex = i;
                        break;
                    }
                if (activeIndex >= 0) selected = activeIndex;
            }
            for (int i = 0; i < group.Documents.Count; i++)
            {
                var pane = group.Documents[i];
                var header = new StackPanel { Orientation = Orientation.Horizontal };
                header.Children.Add(new TextBlock { Text = pane.Title, VerticalAlignment = VerticalAlignment.Center });
                if (pane.CanClose)
                {
                    var close = new Button { Content = "×", Padding = new Thickness(3, 0, 3, 0), Margin = new Thickness(4, 0, 0, 0), Tag = pane };
                    close.Click += (_, e) => { e.Handled = true; Model?.Close(pane); };
                    header.Children.Add(close);
                }
                var item = new TabItem { Header = header, Content = BuildPane(pane) };
                tabs.Items.Add(item);
            }
            if (tabs.Items.Count > 0) tabs.SelectedIndex = Math.Min(selected, tabs.Items.Count - 1);
            tabs.SelectionChanged += (_, _) =>
            {
                if (tabs.SelectedIndex >= 0 && tabs.SelectedIndex < group.Documents.Count && Manager is { } manager)
                {
                    var active = group.Documents[tabs.SelectedIndex];
                    var previous = Model?.ActiveContent;
                    _activeOverride = active;
                    if (Model is not null) Model.ActiveContent = active;
                    if (!ReferenceEquals(previous, active))
                        manager.OnActiveContentChanged?.Invoke(new DockActiveContentChangedEventArgs { PreviousContent = previous, ActiveContent = active });
                    QueueRender(manager);
                }
            };
            return tabs;
        }

        private void AddSideStrip(DockPanel shell, IReadOnlyList<ToolWindow> panes, Dock side)
        {
            if (panes.Count == 0) return;
            var strip = new StackPanel { Orientation = side is Dock.Left or Dock.Right ? Orientation.Vertical : Orientation.Horizontal,
                Background = Brushes.LightGray };
            foreach (var pane in panes)
            {
                var button = new Button { Content = pane.Title, Padding = new Thickness(4, 2, 4, 2), Tag = pane };
                button.Click += (_, _) => Model?.Show(pane);
                strip.Children.Add(button);
            }
            DockPanel.SetDock(strip, side);
            shell.Children.Add(strip);
        }

        private FrameworkElement BuildPane(DockableContent pane)
        {
            if (pane.Content is null)
                return new Border { Child = new TextBlock { Text = pane.Title, Margin = new Thickness(8) } };
            try
            {
                // Supply the docking context envelope to every pane subtree so
                // UsePane/UseDockState and the active/layout selectors work in
                // ordinary WPF function components as they do in WinUI.
                var content = pane.Content
                    .Provide(DockContexts.Host, Model)
                    .Provide(DockContexts.ActivePaneKey, Model?.ActiveContent?.Key)
                    .Provide(DockContexts.Pane, new DockPaneInfo(pane.Key, pane.Title, pane))
                    .Provide(DockContexts.PaneState, DockPaneState.Docked)
                    .Provide(DockContexts.LayoutSnapshot, Model is null ? null : new DockLayoutSnapshot(
                        Model.Root, Model.LeftSide, Model.TopSide, Model.RightSide,
                        Model.BottomSide, Model.Floating, Model.ActiveContent));
                var reconciler = new Reconciler(_ => { }, () => { });
                var child = reconciler.Reconcile(content);
                _childRenderers[child] = reconciler;
                return child;
            }
            catch
            {
                return new Border { Child = new TextBlock { Text = pane.Title, Margin = new Thickness(8) } };
            }
        }

        private static DockableContent? FindFirst(DockNode? node) => node switch
        {
            DockableContent pane => pane,
            DockTabGroup group when group.Documents.Count > 0 => group.Documents[Math.Clamp(group.SelectedIndex, 0, group.Documents.Count - 1)],
            DockSplit split => split.Children.Select(FindFirst).FirstOrDefault(static p => p is not null),
            _ => null,
        };

        internal void Release()
        {
            foreach (var renderer in _childRenderers.Values) renderer.Reset();
            _childRenderers.Clear();
            if (Host is not null)
            {
                Host.Children.Clear();
                Host.ToolTip = null;
            }
            if (Model is not null)
            {
                Model.OnMutationQueued = null;
                Model.OnExternalCrossWindowDrop = null;
            }
            if (_registryRecord?.Manager is { } manager) DockHostRegistry.Unregister(manager);
            _registryRecord = null;
            Model = null;
            Host = null;
            Manager = null;
            _layoutOverride = null;
            _lastExternalLayout = null;
            _activeOverride = null;
            _lastExternalActive = null;
            _splitRatios.Clear();
        }
    }
}
