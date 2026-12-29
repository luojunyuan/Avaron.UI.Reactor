# PREVIEW19-BEHAVIOR-001 行为场景复核

目标上游提交为 `2a8138ba741b0c8f300f6346802bd551aa415f98`。本决定覆盖 `COLLECTION-SET-001`、`LAZY-SET-001`、`LAYOUT-CHILDREN-001`、`FRAME-CTOR-001`、`NUMBERBOX-FORMATTER-001`、`RICHTEXT-FONT-001` 和 `DATA-CULTURE-001`。

共享场景 `review.preview19.behavior` 在两个宿主中运行。WPF 集合场景让每个 `Set` 回调写入真实宿主控件的 `Tag`，覆盖 ItemsView、四个模板集合以及横向和纵向延迟集合，并检查了 WPF 适配目标。WinUI 端先显式调用锁定参考实现的 `RegisterAllBuiltIns()`，再验证对应的 ItemsView、ListView、GridView、FlipView、TreeView 和 ScrollViewer 已真实挂载。WinUI 参考工程采用惰性注册，直接构造集合记录而不注册内置 handler 会显示错误 fallback，因此不能把未注册结果当成控件或 setter 失败。布局场景检查七种布局的 Children 数量、原对象保留和 `with` 重排。Frame、NumberFormatter 和 RichText 场景检查构造、清空和字符串字体继承。

数据源场景补齐了 `DataRequest.Culture`。`CultureTextComparison` 采用请求文化的大小写规则、规范等价和字符串排序，`ListDataSource` 的分页、筛选、搜索、排序以及 `ObservableListDataSource` 的通知和 Dispose 结果在两端一致。精确 Equals 仍保持精确比较。

证据来自 `artifacts/compatibility/Wpf.json`、WinUI 对应输出和 `dotnet run --no-build --project tools/PortVerifier -- full`。本决定不把跨平台控件类型当成 WinRT 对象身份，WPF 适配层的本地类型边界继续保留在文档中。
