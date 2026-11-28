namespace Avaron.UI.Reactor.Localization;

/// <summary>Identifies a localized message by resource file and key.</summary>
/// <param name="Namespace">The name of the <c>.resw</c> resource file.</param>
/// <param name="Key">The message key within that resource file.</param>
public readonly record struct MessageKey(string Namespace, string Key)
{
    public override string ToString() => $"{Namespace}.{Key}";
}
