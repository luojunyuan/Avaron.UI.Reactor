# RECORD-PROPERTIES-004

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 15 条跨平台自定义转发属性。WPF 的 SplitButton、Stack、TextBlock、ToggleSplitButton 和 WindowSpec 实现包含显式转发或可空状态存储，WinUI 端对应成员来自自动、位置或自定义实现。两端在 `review.record-properties` 中用固定值、复制和可空清除逐项输出相同结果。

该决定只覆盖场景中的输入和记录语义。Stack 的默认间距、文本属性的所有默认值、原生控件映射以及未列出的无效输入仍需单独复核。
