using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Animation;
using Avaron.UI.Reactor.Core;
using Avaron.UI.Reactor.Hosting;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

internal static class ServiceChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class ActionCommand(Action<object?> execute) : ICommand
    {
        public bool CanExecute(object? parameter) => parameter is int and > 0;
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var calls = new List<int>();
        var native = new ActionCommand(value => calls.Add((int)value!));
        var named = CommandInterop.FromCommand(native, "Execute", parameter: 4);
        var typed = CommandInterop.FromCommand<int>(native, "Execute typed");
        named.Execute!();
        typed.Execute!(8);
        Require(named.CanExecute && !CommandInterop.FromCommand(native, "disabled", parameter: 0).CanExecute &&
                calls.SequenceEqual([4, 8]), "ICommand parameter forwarding or enablement changed.");

        var resources = Application.Current.Resources;
        const string key = "Avaron.Test.Service.Brush";
        try
        {
            resources[key] = Brushes.MediumPurple;
            Require(ReferenceEquals(ThemeResource.Brush(key), Brushes.MediumPurple) &&
                ThemeResource.Get(key, 42d) == 42d, "Typed resources must respect the application override and requested type.");
            host.Mount(_ => Button("theme").Background(new ThemeRef(key)));
            await host.WaitForIdleAsync();
            var themed = (Button)host.Content;
            Require(themed.Background == Brushes.MediumPurple, "A theme token did not resolve on first mount.");
            resources[key] = Brushes.OrangeRed;
            Theme.NotifyResourcesChanged();
            await host.WaitForIdleAsync();
            Require(ReferenceEquals(themed, host.Content) && themed.Background == Brushes.OrangeRed,
                "A resource notification must re-resolve a token on the same WPF control.");
            resources[key] = new Thickness(3);
            Require(ThemeResource.Thickness(key) == new Thickness(3), "Theme resources cached a replaced value.");
            Require(BrushHelper.Parse("#80776655").Color == Color.FromArgb(128, 119, 102, 85) &&
                BrushHelper.Parse("unknown").Color == Colors.Gray, "Color literals or the fallback changed.");
        }
        finally { resources.Remove(key); }

        using var engine = new Reconciler();
        XamlInterop.Register(engine);
        XamlInterop.Register(engine);
        var first = XamlHost(() => new TextBlock(), c => ((TextBlock)c).Text = "a");
        var mounted = (TextBlock)engine.Mount(first, () => { })!;
        var second = first with { Updater = c => ((TextBlock)c).Text = "b" };
        Require(engine.UpdateChild(first, second, mounted, () => { }) is null && mounted.Text == "b",
            "Repeated XAML registration or updating a mounted XAML control failed.");

        var definition = new GridDefinition([GridSize.Px(40), GridSize.Star()], [GridSize.Px(20), GridSize.Star()]);
        var layout = new GridElement(definition, [TextBlock("span").Grid(columnSpan: 2), Button("b").Grid(1, 1)]);
        Action<bool> updateGrid = null!;
        host.Mount(ctx =>
        {
            var (spaced, changeSpacing) = ctx.UseState(true);
            updateGrid = changeSpacing;
            return spaced ? layout with { RowSpacing = 12, ColumnSpacing = 7 } : layout;
        });
        await host.WaitForIdleAsync();
        host.UpdateLayout();
        var grid = (Grid)host.Content;
        var child = grid.Children[1];
        Require(grid.RowDefinitions[1].ActualHeight == 12 && grid.ColumnDefinitions[1].ActualWidth == 7 &&
            System.Windows.Controls.Grid.GetColumnSpan(grid.Children[0]) == 3 &&
            System.Windows.Controls.Grid.GetRow(child) == 2 && System.Windows.Controls.Grid.GetColumn(child) == 2,
            "Grid gap tracks disturbed a spanning cell or the row and column projection.");
        updateGrid(false);
        await host.WaitForIdleAsync();
        Require(grid.RowDefinitions.Count == 2 && grid.ColumnDefinitions.Count == 2 &&
            ReferenceEquals(child, grid.Children[1]) && System.Windows.Controls.Grid.GetColumn(child) == 1,
            "Removing grid gaps must preserve the mounted child and restore its original index.");

        var curve = Curve.Linear(35);
        AnimationScope.WithAnimation(curve, () =>
        {
            Require(ReferenceEquals(AnimationScope.Current, curve), "The outer animation was lost.");
            var nested = Animations.Animate(AnimationKind.None, () => AnimationScope.HasScope && AnimationScope.Current is null);
            Require(nested && AnimationScope.Current == curve, "An explicit nested override escaped its scope.");
        });
        Require(!AnimationScope.HasScope, "The animation scope leaked after the delegate returned.");
        Action<bool> change = null!;
        Curve? captured = null;
        host.Mount(ctx =>
        {
            var (dimmed, update) = ctx.UseState(false);
            change = update;
            captured = AnimationScope.Current;
            return Button("animated").Opacity(dimmed ? .2 : 1);
        });
        await host.WaitForIdleAsync();
        await AnimationScope.WithAnimationAsync(curve, () => change(true)).WaitAsync(TimeSpan.FromSeconds(5));
        await host.WaitForIdleAsync();
        Require(captured == curve && Math.Abs(((Button)host.Content).Opacity - .2) < .001 && !AnimationScope.HasScope,
            "The dispatcher lost the requested curve or returned before the update completed.");
    }
}
