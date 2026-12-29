# STANDARD-COMMAND-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 32 条 `StandardCommand` 声明。WPF 与 WinUI 宿主通过公开反射比较同步和异步工厂重载，双端结果一致。

该决定只覆盖公开声明形状。探针没有执行命令、检查本地化标签、图标、快捷键或 `CanExecute` 状态。
