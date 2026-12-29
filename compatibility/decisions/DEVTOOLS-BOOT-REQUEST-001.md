# DEVTOOLS-BOOT-REQUEST-001

参考提交 2a8138ba741b0c8f300f6346802bd551aa415f98。

本次复核上游列出的 15 条 ReactorDevtoolsBootRequest 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、初始化属性和记录方法，双端结果一致。

该决定只覆盖公开声明形状。探针没有启动开发工具、创建宿主窗口、调用根工厂或验证调试命令行生命周期。
