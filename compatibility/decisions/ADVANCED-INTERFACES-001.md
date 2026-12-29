# ADVANCED-INTERFACES-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 19 条高级接口声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `ICurve`、`ISymbolType`、`IDockAdapter`、`IDockLayoutMigration` 和 `IDockLayoutStrategy` 的公开方法与属性形状，双端一致。

该决定只覆盖接口的 CLR 声明形状。探针没有实现或调用曲线、符号、停靠适配、迁移和布局策略回调，因此不接受这些接口的运行时语义。
