# ADVANCED-HOOKS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 10 条高级 Hook 声明。WPF 与 WinUI 宿主从导出的扩展方法中筛选首参数为 `RenderContext` 的停靠和 Win2D Hook，比较公开方法签名，双端一致。

该决定只覆盖 Hook 的 CLR 声明形状。探针没有执行停靠上下文、资源创建、绘制、释放或状态 Hook，因此不接受 Hook 的生命周期、线程和状态语义。
