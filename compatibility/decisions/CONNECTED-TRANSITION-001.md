# CONNECTED-TRANSITION-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 7 条 `ConnectedTransition` 声明。WPF 与 WinUI 宿主通过公开反射比较 `AnimationKey` 属性和记录相等方法，双端结果一致。

该决定只覆盖公开声明形状。探针没有运行连接动画，也没有验证共享元素匹配、导航状态、窗口切换或清理行为。
