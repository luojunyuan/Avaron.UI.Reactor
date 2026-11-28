using System.Collections.ObjectModel;
using System.Reflection;
using Avaron.UI.Reactor;
using Avaron.UI.Reactor.Data;
using Avaron.UI.Reactor.Layout;
using Avaron.UI.Reactor.Data.Providers;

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
await VerifyResourceCacheRetryAndPending();
await VerifyMutations();
VerifyQueryCache();
await VerifyInfiniteResourceCancellation();
VerifyYogaLayout();
await VerifyDataSources();
VerifyDataSourceHook();
var upstreamYogaFixtureCount = RunUpstreamYogaFixtures();
Console.WriteLine($"PASS: hooks, cached async resources, query cache, infinite paging, mutations, data sources, and {upstreamYogaFixtureCount} upstream Yoga layout fixtures.");

static int RunUpstreamYogaFixtures()
{
    const string fixtureNamespace = "Microsoft.UI.Reactor.Tests.YogaGenerated";
    var fixtureMethods = typeof(YogaNode).Assembly.GetTypes()
        .Where(type => StringComparer.Ordinal.Equals(type.Namespace, fixtureNamespace))
        .OrderBy(static type => type.FullName, StringComparer.Ordinal)
        .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(static method => method.GetCustomAttribute<Xunit.FactAttribute>() is not null)
            .Select(method => (Type: type, Method: method)))
        .ToArray();

    foreach (var (type, method) in fixtureMethods)
    {
        try
        {
            method.Invoke(Activator.CreateInstance(type), null);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            throw new InvalidOperationException($"Upstream Yoga fixture '{type.Name}.{method.Name}' failed.", exception.InnerException);
        }
    }

    if (fixtureMethods.Length != 543)
    {
        throw new InvalidOperationException($"Expected 543 upstream Yoga fixture cases, found {fixtureMethods.Length}.");
    }

    return fixtureMethods.Length;
}

static async Task VerifyDataSources()
{
    var rows = new List<DataRow>
    {
        new(1, "alpha", 15),
        new(2, "beta", 20),
        new(3, "gamma", 5),
        new(4, "delta", 25)
    };
    var source = new ListDataSource<DataRow>(rows, static row => row.Id);
    var request = new DataRequest
    {
        PageSize = 2,
        Filters = [new FilterDescriptor(nameof(DataRow.Score), FilterOperator.GreaterThanOrEqual, 10)],
        Sort = [new SortDescriptor(nameof(DataRow.Score), SortDirection.Descending)]
    };

    var firstPage = await source.GetPageAsync(request);
    Require(firstPage.Items.Select(static row => row.Id).SequenceEqual([4, 2]) &&
            firstPage.TotalCount == 3 && firstPage.ContinuationToken == "2",
        "the list source filters, sorts, counts, and returns a continuation token");
    var secondPage = await source.GetPageAsync(request with { ContinuationToken = firstPage.ContinuationToken });
    Require(secondPage.Items.Select(static row => row.Id).SequenceEqual([1]) && secondPage.ContinuationToken is null,
        "the list source returns the final page from its continuation token");

    var cache = new DataPageCache<DataRow>(source, blockSize: 2, maxBlocks: 2);
    var block0 = await cache.GetBlockAsync(0);
    var block1 = await cache.GetBlockAsync(1);
    _ = await cache.GetBlockAsync(2);
    Require(block0.Status == BlockStatus.Loaded && block1.Items.Count == 2 && cache.TotalCount == 4,
        "the page cache loads blocks and tracks the total count");
    Require(cache.CachedBlockCount == 2 && cache.PeekItem(0) is null,
        "the page cache evicts its least-recently-used block without fetching during peek");

    cache.SetState(request);
    Require(cache.CachedBlockCount == 0 && cache.TotalCount is null,
        "changing sort and filter state invalidates cached blocks");
    var filteredBlock = await cache.GetBlockAsync(0);
    Require(filteredBlock.Items.Select(static row => row.Id).SequenceEqual([4, 2]) && cache.TotalCount == 3,
        "the cache sends the active query state to its source");

    var collection = new ObservableCollection<DataRow>(rows);
    using var observable = new ObservableListDataSource<DataRow>(collection, static row => row.Id);
    var changes = 0;
    observable.DataChanged += (_, _) => changes++;
    collection.Add(new DataRow(5, "epsilon", 30));
    Require(changes == 1, "observable list changes notify data-source consumers");
    observable.Dispose();
    collection.Add(new DataRow(6, "zeta", 35));
    Require(changes == 1, "disposing an observable source detaches its collection handler");
}

static void VerifyQueryCache()
{
    var previousPollInterval = QueryCache.EvictionPollInterval;
    QueryCache.EvictionPollInterval = TimeSpan.FromHours(1);
    try
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        using var cache = new QueryCache { UtcNow = () => now };
        var changedKeys = new List<string>();
        cache.EntryChanged += changedKeys.Add;

        cache.Set("users/list", new[] { "Ada", "Linus" }, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5));
        Require(cache.TryGet<string[]>("users/list", out var firstEntry) &&
                firstEntry.Value.SequenceEqual(["Ada", "Linus"]) &&
                firstEntry.StaleTime == TimeSpan.FromSeconds(2),
            "the query cache stores typed values with stale-time metadata");
        Require(cache.Subscribe("users/list") == 1 &&
                cache.TryGet<string[]>("users/list", out var subscribedEntry) && subscribedEntry.SubscriberCount == 1,
            "query subscriptions update the cached entry's subscriber count");

        cache.InvalidatePattern("users/");
        Require(!cache.TryGet<string[]>("users/list", out _) && changedKeys.Contains("users/list"),
            "prefix invalidation removes matching values and publishes a change");
        cache.Set("users/list", new[] { "Grace" }, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        Require(cache.TryGet<string[]>("users/list", out var replacedEntry) &&
                replacedEntry.Value.SequenceEqual(["Grace"]) && replacedEntry.SubscriberCount == 1,
            "replacing an invalidated value preserves active subscribers");

        Require(cache.Unsubscribe("users/list") == 0, "the last unsubscribe starts the eviction clock");
        now += TimeSpan.FromSeconds(6);
        var evicted = cache.EvictNow();
        Require(evicted.SequenceEqual(["users/list"]) && cache.Count == 0,
            "the deterministic eviction sweep expires unused cache entries");
    }
    finally
    {
        QueryCache.EvictionPollInterval = previousPollInterval;
    }
}

static async Task VerifyInfiniteResourceCancellation()
{
    var renderRequests = 0;
    using var cache = new QueryCache();
    using var context = new RenderContext(static action => action(), () => Interlocked.Increment(ref renderRequests));
    context.SetContextValue(AppContexts.QueryCache, cache);

    var oldResponse = new TaskCompletionSource<Page<int, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
    var newResponse = new TaskCompletionSource<Page<int, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
    var component = new InfiniteResourceHarness
    {
        Fetcher = (key, _, _) => key == "old" ? oldResponse.Task : newResponse.Task
    };
    component.Attach(context);

    Render(component, context);
    Require(component.Resource?.LoadState is LoadState.Loading && component.RequestTokens.Count == 1,
        "the infinite resource requests its first page after mounting");

    component.Dependency = "new";
    Render(component, context);
    Require(component.RequestTokens.Count == 2 && component.RequestTokens[0].IsCancellationRequested,
        "changing infinite-resource dependencies cancels the stale page request");

    var requestsBeforeStaleCompletion = Volatile.Read(ref renderRequests);
    oldResponse.SetResult(new Page<int, string>([1], null, 1));
    await Task.Delay(50);
    Require(Volatile.Read(ref renderRequests) == requestsBeforeStaleCompletion &&
            cache.Count == 0,
        "a stale page completion neither rerenders nor populates the query cache");

    newResponse.SetResult(new Page<int, string>([2], null, 1));
    await WaitFor(() => Volatile.Read(ref renderRequests) > requestsBeforeStaleCompletion,
        "the current page completion requests a render");
    var resource = component.Resource ?? throw new InvalidOperationException("The infinite resource was not created.");
    Require(resource.LoadState is LoadState.EndOfList && resource.Items[0] == 2 && cache.Count == 1,
        "the active infinite-resource page populates the list and query cache");
}

static void VerifyDataSourceHook()
{
    var source = new ListDataSource<DataRow>(
        [new(1, "alpha", 15), new(2, "beta", 20), new(3, "gamma", 5), new(4, "delta", 25)],
        static row => row.Id);
    var request = new DataRequest
    {
        PageSize = 2,
        Filters = [new FilterDescriptor(nameof(DataRow.Score), FilterOperator.GreaterThanOrEqual, 10)],
        Sort = [new SortDescriptor(nameof(DataRow.Score), SortDirection.Descending)]
    };
    using var cache = new QueryCache();
    using var context = new RenderContext(static action => action(), static () => { });
    context.SetContextValue(AppContexts.QueryCache, cache);
    var component = new DataSourceHarness(source, request);
    component.Attach(context);

    Render(component, context);
    var resource = component.Resource ?? throw new InvalidOperationException("The data-source resource was not created.");
    Require(resource.LoadState is LoadState.Idle && resource.ItemAt(0)?.Id == 4 && resource.TotalCount == 3,
        "the data-source hook fetches the first filtered and sorted page");

    resource.EnsureRange(2, 2);
    Require(resource.LoadState is LoadState.EndOfList && resource.ItemAt(2)?.Id == 1 && cache.Count == 2,
        "the data-source hook fetches an offset page and exposes the final row");
}

static void VerifyYogaLayout()
{
    var alignedRow = new YogaNode
    {
        FlexDirection = FlexDirection.Row,
        JustifyContent = FlexJustify.SpaceBetween,
        AlignItems = FlexAlign.Center,
        Width = YogaValue.Point(500),
        Height = YogaValue.Point(120)
    };
    var alignedChildren = Enumerable.Range(0, 3)
        .Select(_ => new YogaNode { Width = YogaValue.Point(50), Height = YogaValue.Point(10) })
        .ToArray();
    for (var index = 0; index < alignedChildren.Length; index++)
    {
        alignedRow.InsertChild(alignedChildren[index], index);
    }

    alignedRow.CalculateLayout(500, 120);
    Require(Near(alignedRow.LayoutWidth, 500) && Near(alignedRow.LayoutHeight, 120),
        "Yoga resolves the root's definite dimensions");
    Require(Near(alignedChildren[1].LayoutX, 225) && Near(alignedChildren[2].LayoutX, 450),
        "Yoga distributes free row space with space-between alignment");
    Require(Near(alignedChildren[0].LayoutY, 55), "Yoga centers children on the cross axis");

    var growingRow = new YogaNode
    {
        FlexDirection = FlexDirection.Row,
        Width = YogaValue.Point(500),
        Height = YogaValue.Point(40)
    };
    var firstGrower = new YogaNode
    {
        FlexBasis = YogaValue.Point(100),
        FlexGrow = 1,
        Height = YogaValue.Point(20)
    };
    var secondGrower = new YogaNode
    {
        FlexBasis = YogaValue.Point(100),
        FlexGrow = 2,
        Height = YogaValue.Point(20)
    };
    growingRow.InsertChild(firstGrower, 0);
    growingRow.InsertChild(secondGrower, 1);
    growingRow.CalculateLayout(500, 40);
    Require(Near(firstGrower.LayoutWidth, 200) && Near(secondGrower.LayoutWidth, 300),
        "Yoga distributes remaining width in proportion to flex-grow");

    var wrappingRow = new YogaNode
    {
        FlexDirection = FlexDirection.Row,
        FlexWrap = FlexWrap.Wrap,
        Width = YogaValue.Point(210),
        Height = YogaValue.Point(80),
        AlignItems = FlexAlign.FlexStart
    };
    wrappingRow.SetGap(YogaGutter.Column, 10);
    wrappingRow.SetGap(YogaGutter.Row, 10);
    var wrappedChildren = Enumerable.Range(0, 3)
        .Select(_ => new YogaNode { Width = YogaValue.Point(100), Height = YogaValue.Point(20) })
        .ToArray();
    for (var index = 0; index < wrappedChildren.Length; index++)
    {
        wrappingRow.InsertChild(wrappedChildren[index], index);
    }

    wrappingRow.CalculateLayout(210, 80);
    Require(Near(wrappedChildren[1].LayoutX, 110) && Near(wrappedChildren[2].LayoutY, 30),
        "Yoga wraps children and applies column and row gaps");
}

static bool Near(float actual, float expected) => MathF.Abs(actual - expected) < 0.01f;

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

static async Task VerifyResourceCacheRetryAndPending()
{
    var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    using var cache = new QueryCache { UtcNow = () => now };
    cache.Set("resource/fresh", "cached", TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5));
    using (var freshContext = new RenderContext(static action => action(), static () => { }))
    {
        freshContext.SetContextValue(AppContexts.QueryCache, cache);
        var fresh = new ConfiguredResourceHarness
        {
            Options = new ResourceOptions(StaleTime: TimeSpan.FromMinutes(1), CacheKey: "resource/fresh"),
            Fetcher = (_, _) => Task.FromResult("unexpected")
        };
        fresh.Attach(freshContext);
        Render(fresh, freshContext);
        Require(fresh.Value is AsyncValue<string>.Data { Value: "cached" } && fresh.RequestTokens.Count == 0,
            "a fresh shared cache entry avoids a network request");
    }

    cache.Set("resource/stale", "previous", TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5));
    now += TimeSpan.FromMinutes(2);
    var staleRenderRequests = 0;
    using (var staleContext = new RenderContext(static action => action(), () => Interlocked.Increment(ref staleRenderRequests)))
    {
        staleContext.SetContextValue(AppContexts.QueryCache, cache);
        var response = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stale = new ConfiguredResourceHarness
        {
            Options = new ResourceOptions(StaleTime: TimeSpan.FromSeconds(30), CacheKey: "resource/stale"),
            Fetcher = (_, _) => response.Task
        };
        stale.Attach(staleContext);
        Render(stale, staleContext);
        Require(stale.Value is AsyncValue<string>.Reloading { Previous: "previous" } && stale.RequestTokens.Count == 1,
            "a stale cache entry stays visible while a revalidation request starts");
        response.SetResult("updated");
        await WaitFor(() => Volatile.Read(ref staleRenderRequests) > 0, "stale cache revalidation requests a render");
        Render(stale, staleContext);
        Require(stale.Value is AsyncValue<string>.Data { Value: "updated" }, "stale cache revalidation completes");
        Require(cache.TryGet<string>("resource/stale", out var updated) && updated.Value == "updated",
            "a successful resource response replaces its query-cache entry");
    }

    var pendingRenderRequests = 0;
    using var pendingContext = new RenderContext(static action => action(), () => Interlocked.Increment(ref pendingRenderRequests));
    pendingContext.SetContextValue(AppContexts.QueryCache, cache);
    var pendingScope = new Avaron.UI.Reactor.Hooks.PendingScope();
    pendingContext.SetContextValue(AppContexts.PendingScope, pendingScope);
    var retryCount = 0;
    var retryResponse = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    var retrying = new ConfiguredResourceHarness
    {
        Options = new ResourceOptions(RetryCount: 1, CacheKey: "resource/retry"),
        Fetcher = (_, _) =>
        {
            var attempt = Interlocked.Increment(ref retryCount);
            return attempt == 1
                ? Task.FromException<string>(new InvalidOperationException("temporary"))
                : retryResponse.Task;
        }
    };
    retrying.Attach(pendingContext);
    Render(retrying, pendingContext);
    Require(pendingScope.AnyLoading && Volatile.Read(ref retryCount) == 1,
        "an initial resource load registers with its nearest pending scope");
    await WaitFor(() => Volatile.Read(ref retryCount) == 2, "a failed resource retries after its backoff");
    retryResponse.SetResult("recovered");
    await WaitFor(() => Volatile.Read(ref pendingRenderRequests) > 0, "the retried resource requests a render");
    Render(retrying, pendingContext);
    Require(retrying.Value is AsyncValue<string>.Data { Value: "recovered" }, "the retried resource completes");
    Require(!pendingScope.AnyLoading && cache.TryGet<string>("resource/retry", out var retried) &&
            retried.Value == "recovered",
        "resource completion clears pending state and stores the retried value");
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

sealed class ConfiguredResourceHarness : Component
{
    public ResourceOptions Options { get; set; } = ResourceOptions.Default;
    public Func<string?, CancellationToken, Task<string>> Fetcher { get; set; } = (_, _) => Task.FromResult(string.Empty);
    public List<CancellationToken> RequestTokens { get; } = [];
    public string? Dependency { get; set; }
    public AsyncValue<string>? Value { get; private set; }

    public override Element Render()
    {
        var dependency = Dependency;
        Value = UseResource(token =>
        {
            RequestTokens.Add(token);
            return Fetcher(dependency, token);
        }, Options, dependency);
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

sealed class InfiniteResourceHarness : Component
{
    public string Dependency { get; set; } = "old";
    public Func<string, string?, CancellationToken, Task<Page<int, string>>> Fetcher { get; set; } =
        (_, _, _) => Task.FromResult(new Page<int, string>([], null));
    public List<CancellationToken> RequestTokens { get; } = [];
    public InfiniteResource<int>? Resource { get; private set; }

    public override Element Render()
    {
        var dependency = Dependency;
        Resource = UseInfiniteResource<int, string>(
            (cursor, token) =>
            {
                RequestTokens.Add(token);
                return Fetcher(dependency, cursor, token);
            },
            [dependency],
            new InfiniteResourceOptions(PageSize: 2, CacheKeyPrefix: "infinite-resource-tests"),
            new InlineHookDispatcher());
        return new TestElement();
    }
}

sealed class DataSourceHarness(IDataSource<DataRow> source, DataRequest request) : Component
{
    public InfiniteResource<DataRow>? Resource { get; private set; }

    public override Element Render()
    {
        Resource = UseDataSource(source, request, new InfiniteResourceOptions(PageSize: 2), new InlineHookDispatcher());
        return new TestElement();
    }
}

sealed class InlineHookDispatcher : IHookDispatcher
{
    public void Post(Action action) => action();
}

sealed record DataRow(int Id, string Name, int Score);
