namespace Avaron.UI.Reactor;

/// <summary>Controls caching and retry behavior for <see cref="Component.UseResource{T}"/>.</summary>
/// <param name="StaleTime">How long a cached value is fresh. Defaults to zero.</param>
/// <param name="CacheTime">How long an unused entry is retained. Defaults to five minutes.</param>
/// <param name="RetryCount">Number of retries after a failed fetch.</param>
/// <param name="RefetchOnMount">Whether a cache miss starts a fetch when this hook is first rendered.</param>
/// <param name="CacheKey">Optional stable key for sharing this resource across component instances.</param>
/// <param name="RefetchOnWindowFocus">Whether stale entries are invalidated when a host window is activated.</param>
public sealed record ResourceOptions(
    TimeSpan? StaleTime = null,
    TimeSpan? CacheTime = null,
    int RetryCount = 0,
    bool RefetchOnMount = true,
    string? CacheKey = null,
    bool RefetchOnWindowFocus = false)
{
    public static readonly ResourceOptions Default = new();

    internal TimeSpan EffectiveStaleTime => StaleTime ?? TimeSpan.Zero;
    internal TimeSpan EffectiveCacheTime => CacheTime ?? TimeSpan.FromMinutes(5);

    internal void Validate()
    {
        if (EffectiveStaleTime < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(StaleTime), "StaleTime must not be negative.");
        if (EffectiveCacheTime < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(CacheTime), "CacheTime must not be negative.");
        if (RetryCount < 0)
            throw new ArgumentOutOfRangeException(nameof(RetryCount), "RetryCount must not be negative.");
        if (CacheKey is { Length: 0 })
            throw new ArgumentException("CacheKey must not be empty when provided.", nameof(CacheKey));
    }
}
