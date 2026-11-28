namespace Avaron.UI.Reactor;

/// <summary>Observable state of an imperative asynchronous mutation.</summary>
public abstract record MutationValue<T>
{
    /// <summary>No mutation has been submitted.</summary>
    public sealed record Idle : MutationValue<T>
    {
        public static Idle Instance { get; } = new();
    }

    /// <summary>A mutation is running.</summary>
    public sealed record Pending : MutationValue<T>
    {
        public static Pending Instance { get; } = new();
    }

    /// <summary>The latest mutation completed successfully.</summary>
    public sealed record Success(T Value) : MutationValue<T>;

    /// <summary>The latest mutation failed.</summary>
    public sealed record Error(Exception Exception) : MutationValue<T>;
}
