using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

        internal void Render(DockManager manager)
        {
            if (Host is null) return;
            Manager = manager;
            Model ??= new DockHostModel();
            Model.LayoutStrategy = manager.LayoutStrategy;
            Model.Root = manager.Layout;
            Model.LeftSide = AsTools(manager.LeftSide);
            Model.TopSide = AsTools(manager.TopSide);
            Model.RightSide = AsTools(manager.RightSide);
            Model.BottomSide = AsTools(manager.BottomSide);
            Model.ActiveContent = manager.ActiveDocument ?? FindFirst(manager.Layout);
            Model.OnMutationQueued = () => Host.Dispatcher.BeginInvoke(new Action(() => Render(manager)));

            DrainPending(manager);
            Host.Children.Clear();
            var shell = new DockPanel();
            AddSideStrip(shell, Model.LeftSide, Dock.Left);
            AddSideStrip(shell, Model.TopSide, Dock.Top);
            AddSideStrip(shell, Model.RightSide, Dock.Right);
            AddSideStrip(shell, Model.BottomSide, Dock.Bottom);
            var root = BuildNode(Model.Root);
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
                        manager.OnContentFloated?.Invoke(new DockContentFloatedEventArgs { Content = floating.Content });
                        break;
                    case PendingMutation.HideOp hidden:
                        var hidingArgs = new DockToolWindowHidingEventArgs { ToolWindow = hidden.ToolWindow };
                        manager.OnToolWindowHiding?.Invoke(hidingArgs);
                        if (hidingArgs.Cancel) break;
                        if (Model.Root is not null)
                            (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, hidden.ToolWindow);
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
                            manager.OnToolWindowClosed?.Invoke(new DockToolWindowClosedEventArgs { ToolWindow = tw });
                        }
                        else if (Model.Root is not null)
                        {
                            var closingDoc = new DockDocumentClosingEventArgs { Document = close.Content };
                            manager.OnDocumentClosing?.Invoke(closingDoc);
                            if (closingDoc.Cancel) break;
                            (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, close.Content);
                            manager.OnDocumentClosed?.Invoke(new DockDocumentClosedEventArgs { Document = close.Content });
                        }
                        break;
                    case PendingMutation.ActivateOp active:
                        var old = Model.ActiveContent;
                        Model.ActiveContent = active.Content;
                        if (!ReferenceEquals(old, active.Content))
                            manager.OnActiveContentChanged?.Invoke(new DockActiveContentChangedEventArgs
                            {
                                PreviousContent = old, ActiveContent = active.Content
                            });
                        break;
                    case PendingMutation.PinToSideOp pin:
                        if (Model.Root is not null) (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, pin.ToolWindow);
                        AddSide(pin.ToolWindow, pin.Side);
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
            Manager?.OnContentDocked?.Invoke(new DockContentDockedEventArgs { Content = content, Target = target });
            Manager?.OnLayoutChanged?.Invoke(new DockLayoutChangedEventArgs());
            Manager?.OnLiveLayoutChanged?.Invoke(Model.Root);
        }

        private void ApplyDockToGroup(DockableContent content, DockTabGroup targetGroup, DockTarget target)
        {
            if (Model is null) return;
            if (Model.Root is not null) (Model.Root, _) = DockLayoutOps.RemovePane(Model.Root, content);
            Model.Root = DockLayoutOps.InsertPaneAtTarget(Model.Root, content, target);
            Manager?.OnContentDocked?.Invoke(new DockContentDockedEventArgs { Content = content, Target = target });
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

        private FrameworkElement? BuildNode(DockNode? node)
        {
            return node switch
            {
                null => null,
                DockSplit split => BuildSplit(split),
                DockTabGroup group => BuildTabs(group),
                DockableContent pane => BuildPane(pane),
                _ => null,
            };
        }

        private FrameworkElement BuildSplit(DockSplit split)
        {
            var grid = new Grid();
            bool horizontal = split.Orientation == Orientation.Horizontal;
            foreach (var _ in split.Children)
                if (horizontal) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                else grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < split.Children.Count; i++)
            {
                var child = BuildNode(split.Children[i]);
                if (child is null) continue;
                if (horizontal) Grid.SetColumn(child, i); else Grid.SetRow(child, i);
                grid.Children.Add(child);
            }
            return grid;
        }

        private FrameworkElement BuildTabs(DockTabGroup group)
        {
            var tabs = new TabControl { TabStripPlacement = group.TabPosition == TabPosition.Bottom ? Dock.Bottom : Dock.Top };
            var selected = group.SelectedIndex >= 0 ? group.SelectedIndex : 0;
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
                    if (Model is not null) Model.ActiveContent = active;
                    if (!ReferenceEquals(previous, active))
                        manager.OnActiveContentChanged?.Invoke(new DockActiveContentChangedEventArgs { PreviousContent = previous, ActiveContent = active });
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
            if (Model is not null) Model.OnMutationQueued = null;
            if (_registryRecord?.Manager is { } manager) DockHostRegistry.Unregister(manager);
            _registryRecord = null;
            Model = null;
            Host = null;
        }
    }
}
