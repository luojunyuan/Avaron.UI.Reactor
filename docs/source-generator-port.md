# Source generator 移植清单

对照上游 Microsoft.UI.Reactor 锁定提交 `2a8138ba741b0c8f300f6346802bd551aa415f98` 的 `src` 目录，当前 WPF 版本把可复用的生成能力集中到 `src/Avaron.UI.Reactor.Generators`。

## 已迁移能力

| 上游项目 | WPF 对应实现 | 状态 |
| --- | --- | --- |
| `Reactor.Localization.Generator` | `Localization/LocSourceGenerator.cs` 与 `Localization/ReswParser.cs` | 已迁移。支持 `.resw` 读取、默认语言、缺失键诊断、标识符冲突和 XML 安全限制。 |
| `Reactor.SourceMap.Generator` | `SourceMapGenerator.cs` 与 `Diagnostics/SourceMap.cs` | 已迁移适用于 WPF 的调用点注册。生成模块初始化器、工厂条目和 `ReactorSourceMap` 静态名称索引。 |
| `Reactor.Wrappers.Generator` 的控件属性和事件部分 | `WpfControlFactoryGenerator.cs`、`GenerateWpfControlFactoryAttribute` 和 `NativeControlElement` | 已迁移 WPF 可用部分。支持依赖属性、普通 CLR 属性、事件回调、子元素和调用点。 |
| `Reactor.Compile.Analyzer` 的 `OnCustomEvent` 类型检查 | `Avaron.UI.Reactor.Analyzers/CustomEventDelegateTypeAnalyzer.cs` 和 `ReactorCompileDiagnostics.cs` | 已迁移。规则检查 WPF `ReactorBinding<T>.OnCustomEvent<TArgs>` 的订阅与取消订阅事件参数，并由分析器测试覆盖。 |

## 平台边界

上游包装器生成器还包含 WinUI `ControlDescriptor`、`GenerateReactorWrapper`、`WrapDecorator`、`WrapPolymorphic`、WinRT 元数据提供程序和 C# Interceptors。WPF 没有这些 WinUI 类型和编译开关，直接复制会生成无法绑定的代码。对应行为由 WPF 的 `GenerateWpfControlFactory` 和 `WpfNativeControlBuilder` 提供，未把 WinUI 类型伪装成 WPF 类型。

`Reactor.Compile.Analyzer` 属于独立的 Roslyn 分析器项目，不是源生成器。当前已经迁移其中与 WPF `ReactorBinding` 形状相符的 `REACTOR1002` 规则，并保留 WPF 专用的 `HookRulesAnalyzer`。依赖 WinUI 专属事件类型或包装器元数据的规则仍不直接复制。

## 验证

生成器测试覆盖 WPF 工厂生成、重复工厂诊断、资源生成、缺失语言诊断、源映射生成和生成代码编译。

```powershell
dotnet run --project tests/Avaron.UI.Reactor.Generators.Tests --no-restore
dotnet run --project tests/Avaron.UI.Reactor.Analyzers.Tests --no-restore
```
