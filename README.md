# Avaron.UI.Reactor

A .NET 11 WPF adaptation of the declarative component and reconciliation model in [Microsoft.UI.Reactor](https://github.com/microsoft/microsoft-ui-reactor). The upstream repository is pinned at `v0.1.0-preview.18` as a submodule under `upstream/Microsoft.UI.Reactor`.

## WPF runtime

The library renders immutable element trees into native WPF controls. It includes a WPF host and reconciler, keyed children, generated factories for WPF controls, dependency properties, CLR properties and events, and component hooks for state, reducers, memoized values, callbacks, refs, context, effects, cached async resources with retries, infinite resources, mutations, pending boundaries, keyboard focus, focus traps, and UI Automation announcements. The data namespace provides request/filter/sort contracts, in-memory and observable list providers, an LRU page cache, and a hook that connects data sources to infinite resources. The layout namespace adapts Yoga and exposes a WPF `FlexPanel`.

The Roslyn generators live in `src/Avaron.UI.Reactor.Generators`. The declarations in `GeneratedWpfFactories.cs` generate typed WPF factory methods and attach source locations to mounted elements. A source-map generator registers factory call sites when each consumer assembly loads; query them with `AvaronSourceMap.GetEntries(typeof(MyComponent).Assembly)`. The localization generator creates typed `MessageKey` fields from `.resw` files and reports missing keys across locales. `Avaron.UI.Reactor.Analyzers` reports unsafe hook ordering and async-void effects. The NuGet package ships the generators and analyzer; it also adds embedded `.resw` files as generator inputs. Set `AvaronLocDefaultLocale` and `AvaronLocMissingKeySeverity` to configure localization diagnostics.

## Gallery

`samples/Avaron.UI.Reactor.Gallery` builds its Reactor shell, navigation tree, history, and window controls in C#. It compiles the pinned [WPF-Samples](https://github.com/microsoft/WPF-Samples) views, controls, and resource dictionaries directly from commit `428feec619ff748a7c98f53bb6f757ee7dc6b7c7`, then hosts each source page as an opaque native WPF element. This preserves the source page templates, bindings, validation, resources, and code-behind behavior. Navigation follows the pinned app's 52-entry catalog; every source Page, Window, control, and asset is compiled, including source-only views that are not listed in that catalog.

The gallery runs on Windows. The projects enable Windows targeting, so the full solution can be compiled from Linux without launching a WPF window. Linux builds verify markup compilation but cannot provide a Windows screenshot comparison; visual acceptance still needs a Windows run.

## Build and verify

Requires the .NET 11 SDK.

```sh
dotnet build Avaron.UI.Reactor.slnx
dotnet run --project tests/Avaron.UI.Reactor.Core.Tests
dotnet run --project tests/Avaron.UI.Reactor.Generators.Tests
dotnet run --project tests/Avaron.UI.Reactor.Analyzers.Tests
dotnet run --project tests/Avaron.UI.Reactor.Gallery.Tests
```

The core, generator, analyzer, and gallery checks run as cross-platform console programs. Core checks cover hooks, async-resource cache/retry/pending behavior, data providers, infinite paging, and all 543 generated Yoga layout fixtures from the pinned source. Generator checks compile generated WPF factories, localization keys, and source maps. The analyzer check exercises the hook diagnostics. The gallery contract check confirms the upstream views, code-behind, resource dictionaries, and catalog are included, every catalog image resolves, and copied assets match the pinned source.

## Source and license notes

Initialize both upstream submodules after cloning:

```sh
git submodule update --init --recursive
```

The WPF port is an adaptation of the upstream runtime rather than a WinUI binary-compatible implementation. Current coverage and the upstream areas that still need WPF-specific ports are listed in [docs/port-status.md](docs/port-status.md). Third-party notices and license texts are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and `third-party-licenses/`.
