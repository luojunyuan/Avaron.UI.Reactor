# Avaron.UI.Reactor

A WPF-native port of the component and reconciliation model from [Microsoft.UI.Reactor](https://github.com/microsoft/microsoft-ui-reactor). The upstream project is pinned as a submodule at `v0.1.0-preview.18` under `upstream/Microsoft.UI.Reactor`.

This first WPF backend includes immutable element records, a C# factory DSL, a component root with `UseState`, keyed child reconciliation, and native WPF controls for text, buttons, text inputs, checkboxes, sliders, progress bars, borders, panels, grids, and scrolling. The gallery exercises the implemented surface without XAML.

## Build

Requires the .NET 11 SDK. Build the library and gallery with:

```sh
dotnet build Avaron.UI.Reactor.slnx
```

The projects set `EnableWindowsTargeting` so they can compile on Linux. The WPF gallery itself requires Windows to run.

## Gallery

The sample is entirely C# code. Its entry point creates a WPF `Application` and `Window`, mounts a `ReactorHost`, and renders the element tree returned by `GalleryRoot`.

## Example

```csharp
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

public sealed class Counter : Component
{
    public override Element Render()
    {
        var (count, setCount) = UseState(0);
        return VStack(
            TextBlock($"Count: {count}"),
            Button("Increment", () => setCount(count + 1)));
    }
}
```

Mount it in a code-only WPF window with `new ReactorHost(new Counter())`.

## Upstream source

Initialize the source submodule after cloning:

```sh
git submodule update --init --recursive
```

The upstream library is licensed under MIT; its license and source are available in the submodule.
