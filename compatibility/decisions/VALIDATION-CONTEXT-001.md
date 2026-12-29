# VALIDATION-CONTEXT-001

参考提交 2a8138ba741b0c8f300f6346802bd551aa415f98。

本次复核上游列出的 29 条 ValidationContext 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、只读属性、公开方法和 Changed 事件，双端结果一致。

该决定只覆盖公开声明形状。探针没有添加验证消息、执行异步验证、触发事件或验证线程同步和状态清理。
