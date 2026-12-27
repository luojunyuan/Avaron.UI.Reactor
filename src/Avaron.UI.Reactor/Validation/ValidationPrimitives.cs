namespace Avaron.UI.Reactor;

/// <summary>Severity level for a validation message.</summary>
public enum Severity
{
    Info,
    Warning,
    Error,
}

/// <summary>Controls when validation feedback is displayed.</summary>
public enum ShowWhen
{
    Always,
    WhenTouched,
    WhenDirty,
    AfterFirstSubmit,
    Never,
}

/// <summary>An immutable validation message associated with a field.</summary>
public sealed record ValidationMessage(
    string Field,
    string Text,
    Severity Severity = Severity.Error,
    string? Code = null);

/// <summary>Synchronous validator contract.</summary>
public interface IValidator
{
    ValidationMessage? Validate(object? value, string field);
}

/// <summary>Asynchronous validator contract.</summary>
public interface IAsyncValidator
{
    Task<ValidationMessage?> ValidateAsync(
        object? value,
        string field,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Validation metadata attached to an element. The metadata is immutable so element
/// records remain safe to reuse while a render is being reconciled.
/// </summary>
public sealed record ValidationAttached(
    string FieldName,
    IValidator[] Validators,
    IAsyncValidator[] AsyncValidators)
{
    public object? Value { get; init; }
    public bool HasValue { get; init; }

    public IReadOnlyList<ValidationMessage> RunValidators(object? value)
    {
        var messages = new List<ValidationMessage>();
        foreach (var validator in Validators ?? Array.Empty<IValidator>())
        {
            ArgumentNullException.ThrowIfNull(validator);
            var message = validator.Validate(value, FieldName);
            if (message is not null)
                messages.Add(message with { Field = FieldName });
        }
        return messages;
    }

    public async Task<IReadOnlyList<ValidationMessage>> RunAsyncValidators(
        object? value,
        CancellationToken cancellationToken = default)
    {
        var messages = new List<ValidationMessage>();
        foreach (var validator in AsyncValidators ?? Array.Empty<IAsyncValidator>())
        {
            ArgumentNullException.ThrowIfNull(validator);
            var message = await validator.ValidateAsync(value, FieldName, cancellationToken)
                .ConfigureAwait(false);
            if (message is not null)
                messages.Add(message with { Field = FieldName });
        }
        return messages;
    }
}

/// <summary>
/// Element storage for validation metadata. Keeping the property on the partial record
/// means normal record <c>with</c> expressions preserve validators through modifier chains.
/// </summary>
public abstract partial record Element
{
    internal ValidationAttached? ValidationMetadata { get; init; }
    internal ErrorStylingAttached? ErrorStylingMetadata { get; init; }
    internal FocusAttached? FocusMetadata { get; init; }
}
