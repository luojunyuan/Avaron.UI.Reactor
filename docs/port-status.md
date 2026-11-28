# WPF port status

The source submodule is the complete Microsoft.UI.Reactor repository at `v0.1.0-preview.18`. A WPF port needs native implementations for APIs that depend on WinUI controls, dispatching, windowing and tooling. The current Avaron assembly is the WPF runtime and Gallery described below; it does not include every project from the upstream repository.

| Upstream area | WPF status |
| --- | --- |
| Component rendering and element reconciliation | Adapted to WPF controls with keyed children and dependency-property updates. |
| Core component hooks | State, reducers, memo, callback, refs, context and effect cleanup are implemented and covered by cross-platform tests. |
| WPF control wrappers | Roslyn source generator emits typed factories for the controls used by the Gallery; generated output is compiled as part of the solution build. |
| Gallery | All 52 catalog entries, the additional Media section, and 41 dedicated sample pages are represented in C#. Source support pages, catalog assets and paths are contract-tested. |
| Async resource hooks and pending boundaries | Not ported. |
| Focus, announcement, accessibility and WinUI-specific input hooks | Not ported to WPF equivalents. |
| Localization generator | Adapted to emit Avaron `MessageKey` fields from `.resw` files and report missing locale keys; generated code and diagnostics are tested. |
| Source-map generator | Not ported. |
| Upstream analyzers and analyzer test suites | Not ported. |
| Advanced controls, charting, docking, Yoga layout and Markdown | Not ported. |
| CLI, DevTools UI, Visual Studio extension and VS Code extension | Not ported. |
| WinForms interop | The upstream WinUI interop project is retained in the source submodule; a WPF interop port is not included. |

The WPF factory generator is a WPF-targeted adaptation, not a direct reuse of the WinUI descriptor generator. Its tests compile generated source against a control fixture, and the WPF library build compiles the generated factories against the .NET 11 WPF reference assemblies. The localization generator is adapted from the upstream `.resw` generator and has tests for generated keys, identifier collisions, missing-key diagnostics and compilation.
