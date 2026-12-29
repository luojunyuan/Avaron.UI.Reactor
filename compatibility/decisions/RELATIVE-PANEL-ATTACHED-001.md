# RELATIVE-PANEL-ATTACHED-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 23 条 `RelativePanelAttached` 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、初始化属性和记录方法，双端结果一致。

该决定只覆盖公开声明形状。探针没有解析相对约束、排列子元素或验证循环依赖、尺寸和卸载行为。
