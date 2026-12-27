using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

namespace Compatibility;

internal static class SuggestChecks
{
    private sealed class SingleElement(Element element) : Component
    {
        public override Element Render() => element;
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        await CheckSearchManager();
        await CheckMountedComboBox(host);
    }

    private static async Task CheckSearchManager()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<IReadOnlyList<string>> Search(string query, CancellationToken token)
        {
            if (query == "old")
            {
                try
                {
                    started.TrySetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                catch (OperationCanceledException)
                {
                    cancelled.TrySetResult();
                    throw;
                }
            }
            else
            {
                await Task.Delay(10, token);
            }

            return query == "empty" ? [] : [query];
        }

        using var manager = new SearchManager<string>(Search, debounceMs: 5);
        manager.Search("old");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        manager.Search("new");
        await WaitUntil(() => manager.State == SearchState.Results);
        Require(manager.Results is ["new"], "SearchManager published a stale result.");
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));

        manager.Search("empty");
        await WaitUntil(() => manager.State == SearchState.Empty);
        Require(manager.Results.Count == 0, "SearchManager did not publish an empty result set.");

        manager.Search("failure");
        await WaitUntil(() => manager.State == SearchState.Results);
        // A second manager covers the error path without changing the search
        // delegate used above for the cancellation assertion.
        using var failing = new SearchManager<string>(
            (_, _) => throw new InvalidOperationException("broken"), debounceMs: 0);
        failing.Search("failure");
        await WaitUntil(() => failing.State == SearchState.Error);
        Require(failing.ErrorText == "broken", "SearchManager did not expose the search error.");
        failing.Cancel();
        Require(failing.State == SearchState.Idle && failing.Results.Count == 0,
            "SearchManager.Cancel did not reset its state.");
    }

    private static async Task CheckMountedComboBox(ReactorHost host)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var chosen = string.Empty;
        async Task<IReadOnlyList<string>> Search(string query, CancellationToken token)
        {
            if (query == "pending")
            {
                try
                {
                    started.TrySetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                }
                catch (OperationCanceledException)
                {
                    cancelled.TrySetResult();
                    throw;
                }
            }
            else
            {
                await Task.Delay(10, token);
            }

            return [$"{query}-one", $"{query}-two"];
        }

        host.Mount(new SingleElement(AutoSuggestDsl.AutoSuggest<string>(
            selected: null,
            onSelected: value => chosen = value ?? string.Empty,
            search: Search,
            displayText: value => value.ToUpperInvariant(),
            placeholderText: "Find",
            debounceMs: 5) with
        {
            Suggestions = ["seed"],
        }));
        await host.WaitForIdleAsync();

        var combo = host.Content as ComboBox ?? throw new Exception("AutoSuggest did not mount a ComboBox.");
        Require(combo.IsEditable && combo.Items.Count == 1 &&
                AutomationProperties.GetHelpText(combo) == "Find",
            "AutoSuggest did not patch its editable ComboBox or placeholder.");

        combo.Text = "a";
        await WaitUntil(() => combo.Items.Count == 2 &&
            combo.Items[0] is "a-one" && combo.Items[1] is "a-two");
        combo.SelectedIndex = 1;
        Require(chosen == "a-two", "AutoSuggest did not report the selected suggestion.");

        combo.Text = "pending";
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        host.Mount(new SingleElement(TextBlock("replacement")));
        await host.WaitForIdleAsync();
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 150; i++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }

        throw new Exception("Timed out waiting for AutoSuggest state.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
