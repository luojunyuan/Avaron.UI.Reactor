# Avaron.UI.Reactor

A .NET 11 WPF adaptation of the declarative component and reconciliation model in [Microsoft.UI.Reactor](https://github.com/microsoft/microsoft-ui-reactor). The upstream repository is pinned at `v0.1.0-preview.18` as a submodule under `upstream/Microsoft.UI.Reactor`.

## WPF runtime

The library renders immutable element trees into native WPF controls. It includes a WPF host and reconciler, keyed children, generated factories for WPF controls, dependency properties, CLR properties and events, and component hooks for state, reducers, memoized values, callbacks, refs, context, effects, cancellable async resources and imperative async mutations, keyboard focus and UI Automation announcements.

The Roslyn generators live in `src/Avaron.UI.Reactor.Generators`. The declarations in `GeneratedWpfFactories.cs` generate typed WPF factory methods and attach source locations to mounted elements. A source-map generator registers factory call sites when each consumer assembly loads; query them with `AvaronSourceMap.GetEntries(typeof(MyComponent).Assembly)`. The localization generator creates typed `MessageKey` fields from `.resw` files and reports missing keys across locales. `Avaron.UI.Reactor.Analyzers` reports unsafe hook ordering and async-void effects. The NuGet package ships the generators and analyzer; it also adds embedded `.resw` files as generator inputs. Set `AvaronLocDefaultLocale` and `AvaronLocMissingKeySeverity` to configure localization diagnostics.

## Gallery

`samples/Avaron.UI.Reactor.Gallery` is a code-only WPF application with no XAML files. It uses the pinned [WPF-Samples](https://github.com/microsoft/WPF-Samples) submodule at commit `428feec619ff748a7c98f53bb6f757ee7dc6b7c7`. Its routes cover all 52 catalog entries, the source app's additional Media section, and all 41 dedicated control and sample pages. The original Frame, Page1/Page2, NavigationWindow, color guidance sections, and Settings samples are represented in C#.

The gallery runs on Windows. The projects enable Windows targeting, so the full solution can be compiled from Linux without launching a WPF window.

## Build and verify

Requires the .NET 11 SDK.

```sh
dotnet build Avaron.UI.Reactor.slnx
dotnet run --project tests/Avaron.UI.Reactor.Core.Tests
dotnet run --project tests/Avaron.UI.Reactor.Generators.Tests
dotnet run --project tests/Avaron.UI.Reactor.Analyzers.Tests
dotnet run --project tests/Avaron.UI.Reactor.Gallery.Tests
```

The core, generator, analyzer, and gallery checks run as cross-platform console programs. Generator checks compile generated WPF factories, localization keys, and source maps. The analyzer check exercises the hook diagnostics. The gallery contract check confirms every catalog page and source view is represented, every catalog image resolves, copied assets match the pinned source, the WPF focus and live-announcement hooks are exercised, and the gallery contains no XAML.

## Source and license notes

Initialize both upstream submodules after cloning:

```sh
git submodule update --init --recursive
```

The WPF port is an adaptation of the upstream runtime rather than a WinUI binary-compatible implementation. Current coverage and the upstream areas that still need WPF-specific ports are listed in [docs/port-status.md](docs/port-status.md). Third-party notices and license texts are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and `third-party-licenses/`.
