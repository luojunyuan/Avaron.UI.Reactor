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
