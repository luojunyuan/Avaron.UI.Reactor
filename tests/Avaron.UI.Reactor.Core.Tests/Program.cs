using Avaron.UI.Reactor;

var context = new Context<string>("default", "theme");
var component = new HookHarness(context);
var requestCount = 0;
using var renderContext = new RenderContext(static action => action(), () => requestCount++);
component.Attach(renderContext);
renderContext.SetContextValue(context, "provided");

Render(component, renderContext);
Require(component.Value == 0, "state initializes");
Require(component.MemoValue == 0 && component.MemoFactoryCalls == 1, "memo initializes once");
Require(component.Total == 10, "reducer initializes");
Require(component.ContextValue == "provided", "context uses the provided value");
Require(component.StartedEffects.SequenceEqual([0]), "effect runs after commit");

component.SetValue!(1);
Require(requestCount == 1, "state update requests a render");
Render(component, renderContext);
Require(component.Value == 1 && component.MemoValue == 2, "state and memo update");
Require(component.MemoFactoryCalls == 2, "memo recalculates when its dependency changes");
Require(component.CleanedEffects.SequenceEqual([0]), "effect cleanup runs before its replacement");
Require(component.StartedEffects.SequenceEqual([0, 1]), "effect reruns for changed dependencies");

component.SetValue!(1);
Require(requestCount == 1, "setting an equal state value skips a render");
component.Dispatch!(5);
Require(requestCount == 2, "reducer dispatch requests a render");
Render(component, renderContext);
Require(component.Total == 15, "reducer applies its action");
Require(component.MemoFactoryCalls == 2, "memo stays cached when dependencies are unchanged");
Require(component.CleanedEffects.SequenceEqual([0]), "unchanged effect dependencies preserve the current effect");

var stableReference = component.Reference;
var stableCallback = component.Callback;
renderContext.SetContextValue(context, "updated");
Render(component, renderContext);
Require(component.ContextValue == "updated", "context changes are visible on the next render");
Require(renderContext.RemoveContextValue(context), "provided context can be removed");
Render(component, renderContext);
Require(component.ContextValue == "default", "removing a context restores its default value");
Render(component, renderContext);
Require(ReferenceEquals(stableReference, component.Reference), "ref identity stays stable across renders");
Require(ReferenceEquals(stableCallback, component.Callback), "callback identity stays stable across renders");

component.Detach();
renderContext.Dispose();
Require(component.CleanedEffects.SequenceEqual([0, 1]), "the last effect cleans up on unmount");

VerifyHookOrder();
Console.WriteLine("PASS: state, reducers, memo, callbacks, refs, context, effects, and hook-order checks.");

static void Render(Component component, RenderContext context)
{
    context.BeginRender();
    try
    {
        _ = component.Render();
        context.EndRender();
        context.CommitEffects();
    }
    catch
    {
        context.AbortRender();
        throw;
    }
}

static void VerifyHookOrder()
{
    var component = new ConditionalHookComponent();
    using var context = new RenderContext(static action => action(), static () => { });
    component.Attach(context);
    context.BeginRender();
    _ = component.Render();
    context.EndRender();

    component.AddAnotherHook = true;
    context.BeginRender();
    try
    {
        _ = component.Render();
        throw new InvalidOperationException("Adding a conditional hook should have failed.");
    }
    catch (InvalidOperationException exception) when (exception.Message.Contains("hook order changed", StringComparison.OrdinalIgnoreCase))
    {
        context.AbortRender();
    }
}

static void Require(bool condition, string description)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + description);
    }
}

sealed class HookHarness(Context<string> theme) : Component
{
    public int Value { get; private set; }
    public int Total { get; private set; }
    public int MemoValue { get; private set; }
    public int MemoFactoryCalls { get; private set; }
    public string ContextValue { get; private set; } = string.Empty;
    public Action<int>? SetValue { get; private set; }
    public Action<int>? Dispatch { get; private set; }
    public Ref<List<int>>? Reference { get; private set; }
    public Action? Callback { get; private set; }
    public List<int> StartedEffects { get; } = [];
    public List<int> CleanedEffects { get; } = [];

    public override Element Render()
    {
        var (value, setValue) = UseState(0);
        Value = value;
        SetValue = setValue;

        var (total, dispatch) = UseReducer<int, int>(static (current, action) => current + action, 10);
        Total = total;
        Dispatch = dispatch;

        MemoValue = UseMemo(() =>
        {
            MemoFactoryCalls++;
            return value * 2;
        }, value);

        Reference = UseRef(new List<int>());
        Callback = UseCallback(static () => { }, "stable");
        ContextValue = UseContext(theme);

        UseEffect(() =>
        {
            StartedEffects.Add(value);
            return () => CleanedEffects.Add(value);
        }, value);

        return new TestElement();
    }
}

sealed class ConditionalHookComponent : Component
{
    public bool AddAnotherHook { get; set; }

    public override Element Render()
    {
        _ = UseState(0);
        if (AddAnotherHook)
        {
            _ = UseRef(0);
        }

        return new TestElement();
    }
}
