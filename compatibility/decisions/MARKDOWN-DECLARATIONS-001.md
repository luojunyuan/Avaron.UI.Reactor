# MARKDOWN-DECLARATIONS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 42 条 Markdown 声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `MarkdownOptions`、`MarkdownAdmonition`、`MarkdownLink`、`MarkdownTextSelection`、`MarkdownTextSelectionOptions` 和 `MarkdownAttribute` 的公开构造函数、属性与静态方法形状，双端一致。

该决定只覆盖 CLR 声明形状。探针没有解析或渲染 Markdown，也没有创建文本选择宿主或执行链接、表格、提示块和复制回调，因此不接受这些运行时行为。
