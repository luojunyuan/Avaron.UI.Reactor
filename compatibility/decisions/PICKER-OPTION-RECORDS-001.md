# PICKER-OPTION-RECORDS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 33 条 `FilePickerOptions` 和 `SaveFilePickerOptions` 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、初始化属性和记录方法，双端结果一致。

该决定只覆盖公开声明形状。探针没有打开系统选择器、读取文件系统或验证默认目录、过滤器和保存覆盖行为。
