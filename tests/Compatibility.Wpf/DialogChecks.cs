using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Compatibility;

internal static class DialogChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        Action<int> update = null!;
        int opened = 0;
        var results = new List<ContentDialogResult>();
        host.Mount(ctx =>
        {
            var (step, set) = ctx.UseState(0);
            update = set;
            return ContentDialog("Test", TextBlock($"page{step}")).Opened(() => opened++)
                .Closed(results.Add).IsPrimaryButtonEnabled(step > 0)
                with { IsOpen = step != 3, SecondaryButtonText = "Other" };
        });
        var anchor = (ContentDialog)host.Content;
        try
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if (anchor.DialogWindow?.Content is not StackPanel layout || opened != 1)
                throw new Exception("Dialog did not open on first render.");
            var actions = (StackPanel)layout.Children[1];
            var primary = (Button)actions.Children[0];
            if (primary.IsEnabled || !Equals(primary.Content, "OK")) throw new Exception("Dialog primary state.");
            update(1);
            await host.WaitForIdleAsync();
            if (!primary.IsEnabled || opened != 1 || ((ContentPresenter)layout.Children[0]).Content is not TextBlock { Text: "page1" })
                throw new Exception("Dialog update recreated the window or lost its content.");
            primary.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            update(2);
            await host.WaitForIdleAsync();
            if (opened != 1 || !results.SequenceEqual([ContentDialogResult.Primary])) throw new Exception("Dialog reopened after dismissal.");
            update(3);
            await host.WaitForIdleAsync();
            update(4);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if (opened != 2) throw new Exception("Dialog did not reopen on next rising edge.");
        }
        finally { anchor.DialogWindow?.Close(); }

        int invoked = 0, closed = 0;
        host.Mount(ctx =>
        {
            var (step, set) = ctx.UseState(0);
            update = set;
            return TeachingTip("Help", "Details").ActionButtonClick(() => invoked++).Closed(() => closed++)
                with { IsOpen = step != 2, ActionButtonContent = "Next", Content = TextBlock("Info") };
        });
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var tip = (TeachingTip)host.Content;
        if (!tip.IsOpen || tip.Child is not Border { Child: StackPanel panel }) throw new Exception("Missing teaching tip.");
        ((Button)panel.Children[3]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        ((Button)panel.Children[4]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        update(1);
        await host.WaitForIdleAsync();
        if (tip.IsOpen || invoked != 1 || closed != 1) throw new Exception("Tip reopened or lost events.");
        update(2);
        await host.WaitForIdleAsync();
        update(3);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (!tip.IsOpen) throw new Exception("Tip did not reopen.");
        host.Mount(_ => TextBlock("done"));
        if (tip.IsOpen) throw new Exception("Unmount leaked a popup.");

        var one = new TextBox();
        var two = new TextBox();
        host.Mount(ctx =>
        {
            var (step, set) = ctx.UseState(0);
            update = set;
            return new WpfNativeInstanceElement(step == 0 ? one : two);
        });
        update(1);
        await host.WaitForIdleAsync();
        if (!ReferenceEquals(two, host.Content)) throw new Exception("Native instance swap retained old control.");
    }
}
