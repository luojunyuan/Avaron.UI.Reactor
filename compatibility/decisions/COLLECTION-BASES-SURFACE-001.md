# COLLECTION-BASES-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`TemplatedListElementBase`、`ItemsViewElementBase`、`ItemsRepeaterElementBase` 及其两个类型化记录在 WPF 与 WinUI 两个宿主上的公开反射表面匹配。包括项计数、布局和选择属性、项工厂方法、记录相等性和回调入口。

## 证据

- `review.collection.bases` 的 WPF 与 WinUI 输出逐字匹配。
- WPF 端额外的 `Equals(WpfElement)` 被明确排除，因为它不是上游公开声明。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.collection.bases`。

## 限制

没有构造 ItemsView 或 ItemsRepeater，也没有验证项工厂复用、虚拟化、选择回调、布局应用、`Set`、重绘或卸载生命周期。
