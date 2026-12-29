# DIAGNOSTIC-RECORDS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 21 条 `Callbacks<T>` 和 `ComponentSnapshot` 记录声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、初始化属性和记录方法，双端结果一致。

该决定只覆盖记录的公开声明形状。探针没有执行回调、采集组件快照或验证诊断序列化和生命周期行为。
