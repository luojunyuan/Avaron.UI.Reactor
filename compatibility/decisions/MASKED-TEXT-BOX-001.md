# MASKED-TEXT-BOX-001

参考提交 2a8138ba741b0c8f300f6346802bd551aa415f98。

本次复核上游列出的 14 条 MaskedTextBoxElement 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、属性和记录方法，双端结果一致。

探针排除 WPF 适配器额外的 PlaceholderText、IsReadOnly、IsEnabled 和 WPF 控件基类相等重载。该决定没有验证掩码格式化、光标、用户输入或完成状态运行时行为。
