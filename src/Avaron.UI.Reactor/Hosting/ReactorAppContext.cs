using Avaron.UI.Reactor.Navigation;

namespace Avaron.UI.Reactor.Hosting;

public enum LaunchKind { Normal, JumpList, Toast, Protocol, File }

public sealed record LaunchActivation(LaunchKind Kind, string? Arguments, IReadOnlyList<string> Files)
{
    public static LaunchActivation Normal { get; } = new(LaunchKind.Normal, null, Array.Empty<string>());

    public bool TryResolve<TRoute>(DeepLinkMap<TRoute> map, out DeepLinkResult<TRoute> result)
        where TRoute : notnull
    {
        ArgumentNullException.ThrowIfNull(map);
        result = string.IsNullOrEmpty(Arguments) ? default : map.Resolve(Arguments);
        return result.Matched;
    }

    internal static LaunchActivation FromCommandLine(IReadOnlyList<string> arguments) => arguments.Count switch
    {
        0 => Normal,
        1 => new(LaunchKind.JumpList, arguments[0], Array.Empty<string>()),
        _ => new(LaunchKind.JumpList, JumpListItem.EncodeArguments(arguments), Array.Empty<string>())
    };
}

public sealed class ReactorAppContext
{
    public ReactorAppContext(LaunchActivation? activation = null) =>
        LaunchActivation = activation ?? Hosting.LaunchActivation.Normal;

    public LaunchActivation LaunchActivation { get; }
}

public enum WindowEmbedStyle { Child, Owner }
public sealed record EmbedRequest(WindowEmbedStyle Style, int HostPid, bool InitialVisibility);
