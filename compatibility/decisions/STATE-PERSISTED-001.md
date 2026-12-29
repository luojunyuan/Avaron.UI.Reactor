# STATE-PERSISTED-001 缓存容量与最近访问

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 11 条声明。

核对上游 `WindowPersistedScope`、`ApplicationPersistedScope`、`Core/Internal/LruCache.cs` 与 WPF 的 `Hooks/PersistedStateScope.cs`。两端构造时拒绝非正容量，读取会更新最近访问顺序，类型不匹配返回 false，插入会淘汰最久未访问的项。核对键校验、释放和按容量四分之一裁剪的路径。

`state.persistence` 对照默认和自定义容量、访问、删除、键长度、裁剪与释放。`IndependentReviewCases.Persistence` 另对照无效容量、类型不匹配后的淘汰顺序、空值、过长键和释放后的裁剪。两端 11 个诊断值一致。复现见 `tools/run-independent-review.ps1`。

范围限于任务所列公开方法。系统内存压力事件由上游注册到 Windows API，WPF 没有对应注册。事件触发与进程内并发行为不在本次接受范围内。
