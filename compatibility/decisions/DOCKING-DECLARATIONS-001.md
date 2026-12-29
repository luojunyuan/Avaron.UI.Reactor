# DOCKING-DECLARATIONS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 259 条停靠布局声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `DockManager`、停靠节点和内容记录、布局快照、浮动窗口、`DockHostModel`、`DockLayoutLoadResult`、操作日志及其相关值类型的公开构造函数、属性和方法形状，双端的上游声明一致。

WPF 的 `DockManager` 记录继承本地 `WpfElement`，编译器会额外生成 `Equals(WpfElement)`。探针只排除这个宿主适配器生成的重载，保留上游 `Equals(Element)`，以便核对共同的 preview.19 API。该决定没有接受这个额外重载，也没有接受浮动窗口、拖放、停靠、拆分、持久化或恢复行为。后续验收应使用真实窗口和布局操作场景分别核对这些路径。
