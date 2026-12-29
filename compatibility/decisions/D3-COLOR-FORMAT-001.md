# D3-COLOR-FORMAT-001 颜色与格式

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 19 条声明。

上游 `Color/D3Color.cs` 和 `Format/Format.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。核对通道、透明度、明暗、十六进制、RGB、HSL、命名和错误输入，以及格式工厂、直接格式化、前缀与精度。

两端比较 14 组颜色和 15 组格式输出。颜色场景使用法语区域设置，验证 CSS 输出的文化不变性。上游 D3 测试覆盖两端。复现见 `tools/run-independent-review.ps1` 和 `tools/build-d3-evidence.ps1`。

未穷举全部 CSS 语法、格式字符串和浮点极值。
