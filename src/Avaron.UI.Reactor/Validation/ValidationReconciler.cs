using System.Windows;
using System.Windows.Controls;

namespace Avaron.UI.Reactor;

/// <summary>Reconciles validators and cross-field rules into a ValidationContext.</summary>
public static class ValidationReconciler
{
    public static void ValidateField(
        ValidationContext ctx,
        string fieldName,
        object? value,
        params IValidator[] validators)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(validators);
        ctx.RegisterField(fieldName);
        ctx.SetInitialValue(fieldName, value);
        ctx.ApplyValidation(fieldName, value, Run(validators, value, fieldName));
    }

    public static Task ValidateFieldAsync(
        ValidationContext ctx,
        string fieldName,
        object? value,
        IAsyncValidator[] asyncValidators,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(asyncValidators);
        return ValidateFieldAsyncCore(ctx, fieldName, value, asyncValidators, cancellationToken);
    }

    private static async Task ValidateFieldAsyncCore(
        ValidationContext context,
        string fieldName,
        object? value,
        IAsyncValidator[] validators,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        context.RegisterField(fieldName);
        context.SetInitialValue(fieldName, value);
        var generation = context.BeginAsyncValidation(fieldName);
        var messages = new List<ValidationMessage>();
        foreach (var validator in validators)
        {
            ArgumentNullException.ThrowIfNull(validator);
            var message = await validator.ValidateAsync(value, fieldName, cancellationToken)
                .ConfigureAwait(false);
            if (message is not null) messages.Add(message with { Field = fieldName });
        }
        context.ApplyAsyncValidation(fieldName, generation, messages);
    }

    public static void ValidateAttached(
        ValidationContext ctx,
        ValidationAttached attached,
        object? value)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(attached);
        ctx.RegisterField(attached.FieldName);
        ctx.SetInitialValue(attached.FieldName, value);
        ctx.ApplyValidation(attached.FieldName, value, attached.RunValidators(value));
    }

    public static void EvaluateRules(ValidationContext ctx, params ValidationRuleElement[] rules)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(rules);
        for (var index = 0; index < rules.Length; index++)
            EvaluateRule(ctx, rules[index], $"rules:{index}");
    }

    public static void EvaluateRules(ValidationContext ctx, string setId,
        params ValidationRuleElement[] rules)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(setId);
        ArgumentNullException.ThrowIfNull(rules);
        for (var index = 0; index < rules.Length; index++)
            EvaluateRule(ctx, rules[index], $"rules:{setId}:{index}");
    }

    public static Task EvaluateRulesAsync(ValidationContext ctx,
        CancellationToken cancellationToken, params ValidationRuleElement[] rules) =>
        EvaluateRulesAsync(ctx, string.Empty, cancellationToken, rules);

    public static Task EvaluateRulesAsync(ValidationContext ctx, params ValidationRuleElement[] rules) =>
        EvaluateRulesAsync(ctx, string.Empty, CancellationToken.None, rules);

    public static Task EvaluateRulesAsync(ValidationContext ctx, string setId,
        CancellationToken cancellationToken, params ValidationRuleElement[] rules)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(setId);
        ArgumentNullException.ThrowIfNull(rules);
        return EvaluateRulesAsyncCore(ctx, setId, cancellationToken, rules);
    }

    public static Task EvaluateRulesAsync(ValidationContext ctx, string setId,
        params ValidationRuleElement[] rules) =>
        EvaluateRulesAsync(ctx, setId, CancellationToken.None, rules);

    private static async Task EvaluateRulesAsyncCore(
        ValidationContext context,
        string setId,
        CancellationToken cancellationToken,
        ValidationRuleElement[] rules)
    {
        var tasks = rules.Select((rule, index) => EvaluateRuleAsync(
            context, rule, string.IsNullOrEmpty(setId) ? $"rules:{index}" : $"rules:{setId}:{index}", cancellationToken));
        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private static void EvaluateRule(ValidationContext context, ValidationRuleElement rule, string producer)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (rule.AsyncPredicate is not null)
            throw new InvalidOperationException("Use EvaluateRulesAsync for asynchronous validation rules.");
        context.RegisterField(rule.Field);
        context.ApplyOwned(rule.Field, producer,
            rule.Predicate() ? Array.Empty<ValidationMessage>() :
            [new ValidationMessage(rule.Field, rule.Message, rule.Severity)]);
    }

    private static async Task EvaluateRuleAsync(
        ValidationContext context,
        ValidationRuleElement rule,
        string producer,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rule);
        context.RegisterField(rule.Field);
        var passed = rule.AsyncPredicate is null
            ? rule.Predicate()
            : await rule.AsyncPredicate().WaitAsync(cancellationToken).ConfigureAwait(false);
        context.ApplyOwned(rule.Field, producer, passed ? [] :
            [new ValidationMessage(rule.Field, rule.Message, rule.Severity)]);
    }

    private static IReadOnlyList<ValidationMessage> Run(
        IValidator[] validators, object? value, string field)
    {
        var messages = new List<ValidationMessage>();
        foreach (var validator in validators)
        {
            ArgumentNullException.ThrowIfNull(validator);
            var message = validator.Validate(value, field);
            if (message is not null) messages.Add(message with { Field = field });
        }
        return messages;
    }
}

/// <summary>A non-visual element carrying a cross-field validation rule.</summary>
public sealed record ValidationRuleElement(
    string Field,
    Func<bool> Predicate,
    string Message,
    Severity Severity = Severity.Error) : WpfElement
{
    public new bool Equals(Element? other) => Equals((object?)other);

    public Func<Task<bool>>? AsyncPredicate { get; init; }
    internal override FrameworkElement Create() => new Border { Visibility = Visibility.Collapsed };
    internal override void Patch(FrameworkElement control, Element? previous) => control.Visibility = Visibility.Collapsed;
}

public static class ValidationRuleDsl
{
    public static ValidationRuleElement ValidationRule(
        Func<bool> predicate,
        string message,
        string field,
        Severity severity = Severity.Error)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        var rule = new ValidationRuleElement(field, predicate, message, severity);
        var context = ValidationRenderScope.Current;
        if (context is not null)
        {
            var producer = RuleProducer(rule);
            rule.Evaluate(context);
            var stamp = context.GetProducerStamp(field, producer);
            rule = rule with
            {
                Unmounted = _ => context.RetireProducer(field, producer, stamp)
            };
        }
        return rule;
    }

    public static ValidationRuleElement ValidationRuleAsync(
        Func<Task<bool>> asyncPredicate,
        string message,
        string field,
        Severity severity = Severity.Error)
    {
        ArgumentNullException.ThrowIfNull(asyncPredicate);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        return new ValidationRuleElement(field, static () => true, message, severity)
        {
            AsyncPredicate = asyncPredicate,
        };
    }

    public static void Evaluate(this ValidationRuleElement rule, ValidationContext ctx)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(ctx);
        if (rule.AsyncPredicate is not null)
            throw new InvalidOperationException("Use EvaluateAsync for asynchronous rules.");
        ctx.RegisterField(rule.Field);
        ctx.ApplyOwned(rule.Field, RuleProducer(rule),
            rule.Predicate() ? [] : [new ValidationMessage(rule.Field, rule.Message, rule.Severity)]);
    }

    public static async Task EvaluateAsync(this ValidationRuleElement rule,
        ValidationContext ctx, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(ctx);
        ctx.RegisterField(rule.Field);
        var passed = rule.AsyncPredicate is null
            ? rule.Predicate()
            : await rule.AsyncPredicate().WaitAsync(cancellationToken).ConfigureAwait(false);
        ctx.ApplyOwned(rule.Field, RuleProducer(rule), passed ? [] :
            [new ValidationMessage(rule.Field, rule.Message, rule.Severity)]);
    }

    private static string RuleProducer(ValidationRuleElement rule) =>
        $"rule:{rule.Field}:{rule.Predicate.Method.DeclaringType?.FullName}.{rule.Predicate.Method.Name}";
}
