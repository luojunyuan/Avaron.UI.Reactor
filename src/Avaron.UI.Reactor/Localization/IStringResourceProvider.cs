namespace Avaron.UI.Reactor.Localization;

/// <summary>Loads a localized string by locale, resource namespace, and key.</summary>
public interface IStringResourceProvider
{
    /// <summary>
    /// Returns the value for <paramref name="key"/> or <see langword="null"/> when the
    /// resource is not present in <paramref name="locale"/>.
    /// </summary>
    string? GetString(string locale, string ns, string key);
}
