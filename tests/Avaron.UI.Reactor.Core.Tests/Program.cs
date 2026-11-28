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
await VerifyAsyncResources();
await VerifyMutations();
Console.WriteLine("PASS: state, reducers, memo, callbacks, refs, context, effects, async resources, mutations, and hook-order checks.");

static async Task VerifyAsyncResources()
{
    var renderRequests = 0;
    using var context = new RenderContext(static action => action(), () => Interlocked.Increment(ref renderRequests));
    var component = new ResourceHarness();
    component.Attach(context);

    var firstResponse = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var secondResponse = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var thirdResponse = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var fourthResponse = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    component.Fetcher = (key, _) => key switch
    {
        1 => firstResponse.Task,
        2 => secondResponse.Task,
        3 => thirdResponse.Task,
        _ => fourthResponse.Task
    };

    Render(component, context);
    Require(component.Value is AsyncValue<int>.Loading, "a resource starts in the loading state");
    Require(component.RequestTokens.Count == 1, "the resource fetch starts after commit");

    firstResponse.SetResult(42);
    await WaitFor(() => Volatile.Read(ref renderRequests) == 1, "resource completion requests a render");
    Render(component, context);
    Require(component.Value is AsyncValue<int>.Data { Value: 42 }, "a successful resource exposes its value");

    component.Key = 2;
    Render(component, context);
    Require(component.Value is AsyncValue<int>.Loading, "changing resource dependencies returns to loading");
    Require(component.RequestTokens.Count == 2, "changed dependencies start a new request");

    component.Key = 3;
    Render(component, context);
    Require(component.RequestTokens.Count == 3, "a second dependency change starts another request");
    Require(component.RequestTokens[1].IsCancellationRequested, "changing dependencies cancels the old request");

    secondResponse.SetResult(-1);
    await Task.Delay(50);
    Require(Volatile.Read(ref renderRequests) == 1, "a stale request result is ignored after dependencies change");

    thirdResponse.SetException(new InvalidOperationException("resource fixture failure"));
    await WaitFor(() => Volatile.Read(ref renderRequests) == 2, "resource failure requests a render");
    Render(component, context);
    Require(component.Value is AsyncValue<int>.Error { Exception.Message: "resource fixture failure" }, "a failed resource exposes its exception");

    component.Key = 4;
    Render(component, context);
    Require(component.RequestTokens.Count == 4, "a later dependency change can restart a failed resource");
    context.Dispose();
    Require(component.RequestTokens[3].IsCancellationRequested, "unmount cancels an in-flight resource request");
}

static async Task VerifyMutations()
{
    var renderRequests = 0;
    using var context = new RenderContext(static action => action(), () => Interlocked.Increment(ref renderRequests));
    var component = new MutationHarness();
    component.Attach(context);
    var success = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var failure = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    component.Mutation = (input, token) =>
    {
        component.RequestTokens.Add(token);
        return input switch
        {
            "success" => success.Task,
            "failure" => failure.Task,
            _ => pending.Task
        };
    };

    Render(component, context);
    Require(component.Value is MutationValue<int>.Idle, "a mutation starts idle");
    var successfulMutation = component.Mutate!("success");
    Render(component, context);
    Require(component.Value is MutationValue<int>.Pending, "executing a mutation marks it pending");
    success.SetResult(7);
    Require(await successfulMutation == 7, "the mutation task returns the result to its caller");
    await WaitFor(() => Volatile.Read(ref renderRequests) == 2, "mutation completion requests a render");
    Render(component, context);
    Require(component.Value is MutationValue<int>.Success { Value: 7 }, "a successful mutation exposes its result");

    var failedMutation = component.Mutate!("failure");
    Render(component, context);
    Require(component.Value is MutationValue<int>.Pending, "a later mutation returns to pending");
    failure.SetException(new InvalidOperationException("mutation fixture failure"));
    try
    {
        _ = await failedMutation;
        throw new InvalidOperationException("A failing mutation should propagate its exception to the caller.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "mutation fixture failure")
    {
    }

    await WaitFor(() => Volatile.Read(ref renderRequests) == 4, "mutation failure requests a render");
    Render(component, context);
    Require(component.Value is MutationValue<int>.Error { Exception.Message: "mutation fixture failure" }, "a failed mutation exposes its exception");

    var pendingMutation = component.Mutate!("pending");
    var pendingToken = component.RequestTokens[^1];
    context.Dispose();
    Require(pendingToken.IsCancellationRequested, "unmount cancels an in-flight mutation");
    pending.SetResult(99);
    Require(await pendingMutation == 99, "a mutation task still completes for its caller after unmount");
}

static async Task WaitFor(Func<bool> predicate, string description)
{
    var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
    while (!predicate() && DateTime.UtcNow < deadline)
    {
        await Task.Delay(10);
    }

    Require(predicate(), description);
}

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

sealed class ResourceHarness : Component
{
    public int Key { get; set; } = 1;
    public AsyncValue<int>? Value { get; private set; }
    public List<CancellationToken> RequestTokens { get; } = [];
    public Func<int, CancellationToken, Task<int>> Fetcher { get; set; } = (_, _) => Task.FromResult(0);

    public override Element Render()
    {
        var key = Key;
        Value = UseResource(cancellationToken =>
        {
            RequestTokens.Add(cancellationToken);
            return Fetcher(key, cancellationToken);
        }, key);
        return new TestElement();
    }
}

sealed class MutationHarness : Component
{
    public MutationValue<int>? Value { get; private set; }
    public Func<string, CancellationToken, Task<int>> Mutation { get; set; } = (_, _) => Task.FromResult(0);
    public Func<string, Task<int>>? Mutate { get; private set; }
    public List<CancellationToken> RequestTokens { get; } = [];

    public override Element Render()
    {
        var (value, mutate) = UseMutation(Mutation);
        Value = value;
        Mutate = mutate;
        return new TestElement();
    }
}
