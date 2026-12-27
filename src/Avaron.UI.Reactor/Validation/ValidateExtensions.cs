namespace Avaron.UI.Reactor;

/// <summary>Ambient context used while a component builds its element tree.</summary>
internal static class ValidationRenderScope
{
    [ThreadStatic] private static ValidationContext? _current;
    internal static ValidationContext? Current => _current;
    internal static void SetCurrent(ValidationContext? context) => _current = context;
}

/// <summary>Context key used to propagate validation through nested components.</summary>
public static class ValidationContexts
{
    public static readonly Context<ValidationContext?> Current = new(null, "ValidationContext");
}

/// <summary>Validation hooks on RenderContext.</summary>
public static class ValidationContextHookExtensions
{
    public static ValidationContext UseValidationContext(this RenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var parent = context.UseContext(ValidationContexts.Current);
        var (local, _) = context.UseState(new ValidationContext());
        var resolved = parent ?? local;

        // Context values are copied by the existing reconciler when it creates a child
        // component. This gives local contexts the same propagation behavior as an
        // explicit element .Provide call without requiring changes to the reconciler.
        context.SetContextValue(ValidationContexts.Current, resolved);
        ValidationRenderScope.SetCurrent(resolved);

        SubscribeForRerender(context, resolved);
        return resolved;
    }

    public static (ValidationContext Child, ValidationContext? Parent)
        UseChildValidationContext(this RenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var parent = context.UseContext(ValidationContexts.Current);
        var (child, _) = context.UseState(new ValidationContext());
        context.SetContextValue(ValidationContexts.Current, child);
        ValidationRenderScope.SetCurrent(child);
        SubscribeForRerender(context, child);
        return (child, parent);
    }

    private static void SubscribeForRerender(RenderContext context, ValidationContext validation)
    {
        var (revision, setRevision) = context.UseReducer(0);
        _ = revision;
        context.UseEffect(() =>
        {
            void Changed() => setRevision(value => value + 1);
            validation.Changed += Changed;
            return () => validation.Changed -= Changed;
        }, validation);
    }
}

/// <summary>Convenience validation hooks on Component.</summary>
public static class ValidationContextComponentExtensions
{
    public static ValidationContext UseValidationContext(this Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return component.HookContext.UseValidationContext();
    }

    public static (ValidationContext Child, ValidationContext? Parent)
        UseChildValidationContext(this Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return component.HookContext.UseChildValidationContext();
    }
}

/// <summary>Element modifiers that attach synchronous and asynchronous validators.</summary>
public static class ValidateExtensions
{
    public static T Validate<T>(this T element, string fieldName, params IValidator[] validators)
        where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(validators);
        var existing = element.ValidationMetadata;
        var attached = new ValidationAttached(
            fieldName,
            [.. (existing?.Validators ?? Array.Empty<IValidator>()), .. validators],
            existing?.AsyncValidators ?? [] )
        {
            Value = existing?.Value,
            HasValue = existing?.HasValue == true,
        };
        SupersedeEarlier(existing, fieldName);
        return Attach(element, attached);
    }

    public static T Validate<T>(this T element, string fieldName, object? value, params IValidator[] validators)
        where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(validators);
        var existing = element.ValidationMetadata;
        var attached = new ValidationAttached(
            fieldName,
            [.. (existing?.Validators ?? Array.Empty<IValidator>()), .. validators],
            existing?.AsyncValidators ?? [])
        {
            Value = value,
            HasValue = true,
        };
        SupersedeEarlier(existing, fieldName);
        var result = Attach(element, attached);
        RunDuringRender(attached, value, ref result);
        return result;
    }

    public static T ValidateAsync<T>(this T element, string fieldName, params IAsyncValidator[] asyncValidators)
        where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(asyncValidators);
        var existing = element.ValidationMetadata;
        var attached = new ValidationAttached(
            fieldName,
            existing?.Validators ?? [],
            [.. (existing?.AsyncValidators ?? Array.Empty<IAsyncValidator>()), .. asyncValidators])
        {
            Value = existing?.Value,
            HasValue = existing?.HasValue == true,
        };
        SupersedeEarlier(existing, fieldName);
        var result = Attach(element, attached);
        if (attached.HasValue) RunDuringRender(attached, attached.Value, ref result);
        return result;
    }

    public static T ValidateAsync<T>(this T element, string fieldName, object? value,
        params IAsyncValidator[] asyncValidators) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(asyncValidators);
        var existing = element.ValidationMetadata;
        var attached = new ValidationAttached(
            fieldName,
            existing?.Validators ?? [],
            [.. (existing?.AsyncValidators ?? Array.Empty<IAsyncValidator>()), .. asyncValidators])
        {
            Value = value,
            HasValue = true,
        };
        SupersedeEarlier(existing, fieldName);
        var result = Attach(element, attached);
        // Async validators are deliberately attach-only. The application can call
        // ValidationReconciler.ValidateFieldAsync from an effect or event handler.
        ValidationRenderScope.Current?.SetInitialValue(fieldName, value);
        return result;
    }

    public static IReadOnlyList<ValidationMessage> RunValidators(
        this ValidationAttached attached, object? value) => attached.RunValidators(value);

    public static Task<IReadOnlyList<ValidationMessage>> RunAsyncValidators(
        this ValidationAttached attached, object? value,
        CancellationToken cancellationToken = default) =>
        attached.RunAsyncValidators(value, cancellationToken);

    public static ValidationAttached? GetValidation<T>(this T element) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.ValidationMetadata;
    }

    // These two helpers mirror the upstream attached metadata API and are useful to
    // custom WPF controls that need to preserve validation while applying a modifier.
    public static T SetValidation<T>(this T element, ValidationAttached attached) where T : Element
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(attached);
        return element with { ValidationMetadata = attached };
    }

    private static T Attach<T>(T element, ValidationAttached attached) where T : Element =>
        RemoveValidationCleanup(element) with { ValidationMetadata = attached };

    private static T RemoveValidationCleanup<T>(T element) where T : Element
    {
        var removed = element.OnRemoved;
        foreach (var key in removed.Keys.Where(static key => key is ValidationCleanupMarker))
            removed = removed.Remove(key);
        return element with { OnRemoved = removed };
    }

    private static void SupersedeEarlier(ValidationAttached? existing, string nextField)
    {
        var context = ValidationRenderScope.Current;
        if (context is null || existing is null ||
            string.Equals(existing.FieldName, nextField, StringComparison.Ordinal)) return;
        var stamp = context.GetProducerStamp(existing.FieldName, ValidationContext.SyncProducer);
        context.RetireProducer(existing.FieldName, ValidationContext.SyncProducer, stamp);
    }

    private static void RunDuringRender<T>(ValidationAttached attached, object? value, ref T element)
        where T : Element
    {
        var context = ValidationRenderScope.Current;
        if (context is null || attached.Validators.Length == 0) return;
        ValidationReconciler.ValidateAttached(context, attached, value);
        var stamp = context.GetProducerStamp(attached.FieldName, ValidationContext.SyncProducer);
        var marker = new ValidationCleanupMarker();
        element = element with
        {
            Unmounted = element.Unmounted + (_ =>
                context.RetireProducer(attached.FieldName, ValidationContext.SyncProducer, stamp)),
            OnRemoved = element.OnRemoved.SetItem(marker, _ =>
                context.RetireProducer(attached.FieldName, ValidationContext.SyncProducer, stamp))
        };
    }

    private sealed class ValidationCleanupMarker { }
}
