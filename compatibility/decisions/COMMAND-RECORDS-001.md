# COMMAND-RECORDS-001

参考提交 2a8138ba741b0c8f300f6346802bd551aa415f98。

本次复核上游列出的 20 条 Command 和 Command<T> 声明。WPF 与 WinUI 宿主通过公开反射比较属性和记录方法，双端结果一致。

该决定只覆盖公开声明形状。探针没有执行命令、验证防抖生命周期、检查 CanExecute 绑定或创建图标和键盘加速器。
