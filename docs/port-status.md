# WPF port status

The source submodule is the complete Microsoft.UI.Reactor repository at `v0.1.0-preview.18`. The WPF runtime is a native adaptation; it is not a binary-compatible re-targeting of the WinUI assembly. This matrix tracks the port itself, not the presence of the upstream source in the submodule.

| Upstream area | WPF status |
| --- | --- |
| Component rendering and element reconciliation | WPF `ReactorHost`, immutable elements, keyed children, dependency-property and CLR-property updates, event cleanup, and native child collections are implemented. |
| Core component hooks | State, reducers, memo, callbacks, refs, context, effect cleanup, cancellable `UseResource`, and imperative `UseMutation` are implemented. Async tests cover completion, errors, dependency changes, stale completions, mutation results, and unmount cancellation. Query caching, retries, infinite resources, and Pending boundaries are not implemented. |
| WPF control factories | The Roslyn generator emits typed factories for selected WPF controls and can be used for additional public `FrameworkElement` types. It discovers dependency properties, settable CLR properties, and events; generated code compiles against the WPF reference assemblies. This is the WPF factory model, not the upstream V1 descriptor/decorator protocol. |
| WPF focus and announcements | `UseElementRef`, `UseFocus`, and `UseAnnounce` use WPF element refs, `Focus()`, and UI Automation live-region events. The upstream accessibility scanner and full focus-trap/keyboard-input APIs are not implemented. |
| Gallery | All 52 catalog entries, the additional Media section, and 41 dedicated sample pages are represented in C#. Source support pages, catalog assets and paths are contract-tested; the app contains no XAML. |
| Localization generator | Adapted to emit Avaron `MessageKey` fields from `.resw` files and report missing locale keys; generated code and diagnostics are tested. |
| Source-map generator | Registers a deterministic index of Avaron factory call sites per assembly; read it with `AvaronSourceMap.GetEntries(assembly)`. Generated WPF factories also attach caller file/line data to elements. Runtime visual-tree overlays and DevTools integration are not implemented. |
| Analyzer suite | Three WPF-relevant hook diagnostics are implemented and tested: conditional hooks, hooks outside Render/custom hooks, and async-void UseEffect callbacks. The upstream analyzer/code-fix suite is not ported. |
| Animation and transition system | Not ported to WPF equivalents. |
| Input, gestures, accessibility scanning, theme resources and windowing | Only the WPF focus/live-announcement hooks above are adapted; the upstream systems are not ported. |
| Data system, virtualization, Yoga/flex layout, charting, docking and Markdown | Not ported. |
| CLI, DevTools UI, hot reload, Visual Studio extension and VS Code extension | Not ported. |
| WinForms interop | The upstream WinUI interop project is retained in the source submodule; a WPF interop port is not included. |

The generators and analyzer ship with the Avaron package under `analyzers/dotnet/cs`. The Gallery references them directly so its own source map and hook diagnostics are generated in the repository build. Tests compile generated factories, localization keys, source maps, and analyzer fixtures. Builds use the .NET 11 WPF reference assemblies and do not launch a WPF window.
