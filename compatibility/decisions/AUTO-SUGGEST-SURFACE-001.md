# AUTO-SUGGEST-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`AutoSuggestElement<T>` 的公开构造、异步搜索属性、显示与占位文本属性以及 6 个记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。当前 WPF 实现还有本地 `Suggestions` 属性和适配器基类相等重载，它们不属于上游 16 条声明，探针没有把它们计入基线。

## 证据

- `review.auto.suggest` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.auto.suggest`。
- 任务的 16 条声明对应上游索引第 1380—1395 行。

## 限制

没有实例化搜索运行时、执行取消和防抖、应用模板、更新建议列表，或检查 ComboBox、错误和空结果生命周期。公开表面匹配不代表异步搜索、线程、资源回收或控件交互语义等价。
