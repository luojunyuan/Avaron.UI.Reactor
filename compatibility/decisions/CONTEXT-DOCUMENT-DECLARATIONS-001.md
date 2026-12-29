# CONTEXT-DOCUMENT-DECLARATIONS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 35 条表头上下文和停靠文档声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `HeaderContext`、`Document`、`Document<TState>` 和 `DockTabGroupContext` 的公开构造函数、属性与方法形状，双端一致。

探针排除了 WPF 适配基类生成的 `Equals(WpfElement)` 重载。该决定没有挂载文档、改变停靠状态或执行表头回调，因此不接受文档生命周期、停靠交互或表头行为。
