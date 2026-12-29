# TRANSITION-RECORDS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 18 条 `CombinedTransition` 和 `Curve` 声明。WPF 与 WinUI 宿主通过公开反射比较记录成员、记录方法和 `Ease`、`Linear`、`Spring` 静态工厂，双端结果一致。

该决定只覆盖公开声明形状。探针没有运行缓动或动画帧，也没有验证时长、弹簧参数、嵌套转换、线程和清理行为。
