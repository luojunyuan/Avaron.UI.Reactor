# CONTROL-DESCRIPTOR-SURFACE-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核上游列出的 29 条 `ControlDescriptor<TElement, TControl>` 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、属性和静态工厂重载，双端结果一致。

该决定只覆盖公开声明形状，没有创建描述器、挂载控件、执行 setter、订阅事件或验证引用和集合差分行为。
