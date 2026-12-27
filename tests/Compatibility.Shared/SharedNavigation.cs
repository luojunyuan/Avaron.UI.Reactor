namespace Compatibility;

internal sealed class SharedNavigation : Component
{
    internal static Func<string[]> Exercise = null!;
    internal static string LastPage = "";

    public override Element Render()
    {
        var nav = UseNavigation(initial: "home");
        Exercise = () =>
        {
            var events = new List<string>();
            void Capture() => events.Add($"{nav.CurrentRoute}/{nav.Depth}/{nav.CanGoBack}/{nav.CanGoForward}");
            Capture();
            nav.Navigate("editor");
            nav.Navigate("details");
            Capture();
            var saved = nav.GetState();
            nav.GoBack();
            Capture();
            nav.GoForward();
            nav.Replace("about");
            Capture();
            nav.Reset("start");
            Capture();
            nav.SetState(saved);
            Capture();
            return events.ToArray();
        };
        return NavigationHost(nav: nav, routeMap: route =>
        {
            LastPage = route;
            return TextBlock(route);
        });
    }
}
