using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;
using Avaron.UI.Reactor.Localization;

namespace Avaron.UI.Reactor;

/// <summary>Factory methods for common validation rules.</summary>
public static class Validate
{
    public static IValidator Required(string? message = null) => new RequiredValidator(message);

    internal sealed class RequiredValidator(string? message) : IValidator
    {
        public ValidationMessage? Validate(object? value, string field)
        {
            var invalid = value is null || value is string s && string.IsNullOrWhiteSpace(s);
            return invalid ? Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationRequired), "REQUIRED") : null;
        }
    }

    public static IValidator MinLength(int n, string? message = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        return new DelegateValidator((value, field) =>
            value is string s && s.Length < n
                ? Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationMinLength, ("n", n.ToString(CultureInfo.InvariantCulture))), "MIN_LENGTH") : null);
    }

    public static IValidator MaxLength(int n, string? message = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        return new DelegateValidator((value, field) =>
            value is string s && s.Length > n
                ? Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationMaxLength, ("n", n.ToString(CultureInfo.InvariantCulture))), "MAX_LENGTH") : null);
    }

    public static IValidator Range(double min, double max, string? message = null)
    {
        if (min > max) throw new ArgumentException("Minimum cannot exceed maximum.");
        return new DelegateValidator((value, field) =>
        {
            if (!TryNumber(value, out var number)) return null;
            return number < min || number > max
                ? Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationRange, ("min", min.ToString(CultureInfo.InvariantCulture)), ("max", max.ToString(CultureInfo.InvariantCulture))), "RANGE") : null;
        });
    }

    public static IValidator Match(string regex, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(regex);
        if (regex.Length > 4096)
            throw new ArgumentException("Match pattern too long (maximum 4096 characters).", nameof(regex));
        var pattern = new Regex(regex, RegexOptions.Compiled, TimeSpan.FromSeconds(1));
        return new DelegateValidator((value, field) =>
        {
            if (value is not string s || s.Length == 0) return null;
            var matched = false;
            try { matched = pattern.IsMatch(s); }
            catch (RegexMatchTimeoutException) { }
            return matched ? null : Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationInvalidFormat), "MATCH");
        });
    }

    public static IValidator Email(string? message = null) =>
        new DelegateValidator((value, field) =>
        {
            if (value is not string s || string.IsNullOrEmpty(s)) return null;
            var valid = Regex.IsMatch(s,
                @"^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*$",
                RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            return valid ? null : Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationEmail), "EMAIL");
        });

    public static IValidator Url(string? message = null) =>
        new DelegateValidator((value, field) =>
        {
            if (value is not string s || string.IsNullOrEmpty(s)) return null;
            var valid = Uri.TryCreate(s, UriKind.Absolute, out var uri) &&
                        (uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
                         uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase));
            return valid ? null : Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationUrl), "URL");
        });

    public static IValidator Must<T>(Func<T, bool> predicate, string message)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(message);
        return new DelegateValidator((value, field) =>
            value is T typed && !predicate(typed) ? Failure(field, message, "MUST") : null);
    }

    public static IAsyncValidator MustAsync<T>(Func<T, Task<bool>> predicate, string message)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(message);
        return new DelegateAsyncValidator(async (value, field, cancellationToken) =>
        {
            if (value is not T typed) return null;
            var valid = await predicate(typed).WaitAsync(cancellationToken).ConfigureAwait(false);
            return valid ? null : Failure(field, message, "MUST_ASYNC");
        });
    }

    public static IValidator MustBeTrue(string? message = null) =>
        new DelegateValidator((value, field) =>
            value is true ? null : Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationMustBeChecked), "MUST_BE_TRUE"));

    public static IValidator EqualTo<T>(T otherValue, string? message = null) =>
        new DelegateValidator((value, field) =>
            value is T typed && !EqualityComparer<T>.Default.Equals(typed, otherValue)
                ? Failure(field, message ?? ReactorStrings.Format(ReactorStringKeys.ValidationValuesMustMatch), "EQUAL_TO") : null);

    private static ValidationMessage Failure(string field, string message, string code) =>
        new(field, message, Severity.Error, code);

    private static bool TryNumber(object? value, out double number)
    {
        switch (value)
        {
            case byte b: number = b; return true;
            case sbyte b: number = b; return true;
            case short s: number = s; return true;
            case ushort s: number = s; return true;
            case int i: number = i; return true;
            case uint i: number = i; return true;
            case long l: number = l; return true;
            case ulong l: number = l; return true;
            case float f: number = f; return true;
            case double d: number = d; return true;
            case decimal d: number = (double)d; return true;
            default: number = default; return false;
        }
    }

    private sealed class DelegateValidator(Func<object?, string, ValidationMessage?> validate) : IValidator
    {
        public ValidationMessage? Validate(object? value, string field) => validate(value, field);
    }

    private sealed class DelegateAsyncValidator(
        Func<object?, string, CancellationToken, Task<ValidationMessage?>> validate) : IAsyncValidator
    {
        public Task<ValidationMessage?> ValidateAsync(object? value, string field, CancellationToken cancellationToken = default) =>
            validate(value, field, cancellationToken);
    }
}
