using System.Text.Json;

namespace Compatibility;

internal interface IDriver
{
    object Input(int index);
    string Read(int index);
    void Write(int index, string text);
    void Click(int index);
    Task SettleAsync();
}

internal static class Scenarios
{
    public static async Task<string> RunAsync(IDriver ui)
    {
        await ui.SettleAsync();
        await SharedFitParent.ObserveAsync(ui, 0);
        var first = ui.Input(0);
        var second = ui.Input(1);
        var omitted = TextBox().Value;
        var empty = TextBox("").Value;
        var original = Button(label: "identity");
        ButtonElement keyed = original.WithKey(key: "a");
        var same = keyed.WithKey("a");
        var changed = ElementExtensions.WithKey(el: keyed, key: "b");
        var states = new List<string>();
        var identity = new List<string>();

        void Capture()
        {
            states.Add(ui.Read(0));
            states.Add(ui.Read(1));
            identity.Add(ReferenceEquals(first, ui.Input(0)) && ReferenceEquals(second, ui.Input(1))
                ? "retained" : "replaced");
        }

        Capture();
        SharedControls.Edit();
        ui.Write(0, "abc");
        await ui.SettleAsync();
        ui.Write(1, "edited");
        await ui.SettleAsync();
        Capture();
        ui.Click(0); // first retains user input, second becomes explicitly empty
        await ui.SettleAsync();
        await SharedFitParent.ObserveAsync(ui, 1);
        SharedControls.Capture();
        Capture();
        ui.Write(0, "中文");
        await ui.SettleAsync();
        ui.Click(0); // release second to the native control
        await ui.SettleAsync();
        await SharedFitParent.ObserveAsync(ui, 2);
        SharedControls.Capture();
        SharedControls.Edit();
        ui.Write(1, "local");
        await ui.SettleAsync();
        Capture();
        ui.Click(0); // take control again
        await ui.SettleAsync();
        SharedControls.Capture();
        Capture();

        // The first button is still Next, the second belongs to Family.
        // Click a, swap [a,b] to [b,a], click a in its new position, then b.
        // Change b's props and remove a, then remount a with fresh state.
        foreach (int button in new[] { 2, 1, 3, 2, 1, 1, 3 })
        {
            ui.Click(button);
            await ui.SettleAsync();
        }

        var routes = SharedNavigation.Exercise();
        await ui.SettleAsync();
        return JsonSerializer.Serialize(new Dictionary<string, string[]>
        {
            ["advanced.docking"] = AdvancedCases.Docking(),
            ["advanced.grid"] = await AdvancedCases.GridAsync(),
            ["advanced.scaling"] = AdvancedCases.Scaling(),
            ["advanced.markdown"] = AdvancedCases.RenderMarkdown(),
            ["input.formatting"] = AdvancedCases.Formatting(),
            ["preview19.calls"] = Preview19Calls.Run(),
            ["navigation.stack"] = [.. routes, SharedNavigation.LastPage],
            ["dsl.named"] = [
                TextBlock(content: "body").Content, Heading(content: "title").Content,
                SubHeading(content: "section").Content, Caption(content: "note").Content,
                (original with { Label = "new" }).Label, original.Label
            ],
            ["input.optional"] = [omitted.HasValue ? "set" : "unset", empty.HasValue ? empty.Value : "unset"],
            ["input.values"] = states.ToArray(),
            ["input.identity"] = identity.ToArray(),
            ["input.callbacks"] = InputCase.Events.ToArray(),
            ["controls.ownership"] = SharedControls.Values.ToArray(),
            ["controls.events"] = SharedControls.Events.ToArray(),
            ["runtime.modifiers"] = RuntimeCases.MergeModifiers(),
            ["runtime.attached"] = RuntimeCases.AttachedState(),
            ["runtime.controls"] = RuntimeCases.ControlState(),
            ["state.persistence"] = SharedServices.Persistence(),
            ["state.descriptors"] = SharedServices.Descriptors(),
            ["state.search"] = await SharedServices.SearchAsync(),
            ["runtime.drag"] = await RuntimeCases.DragFormats(),
            ["layout.fitparent"] = await SharedFitParent.FinishAsync(ui),
            ["layout.fluent"] = SharedControls.Layout(),
            ["theme.resources"] = SharedControls.ThemeResources(),
            ["hooks.effects"] = InputCase.Effects.ToArray(),
            ["component.lifecycle"] = Family.Log.ToArray(),
            ["key.immutable"] = [
                original.Key ?? "unset", keyed.Key ?? "unset", changed.Key ?? "unset",
                ReferenceEquals(same, keyed) ? "retained" : "replaced",
                ReferenceEquals(changed, keyed) ? "retained" : "replaced"
            ]
        });
    }
}
