# D3-SCALES-002 比例尺行为

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 26 条声明。

上游 `src/Reactor.Advanced/Charting/D3/Scale/LinearScale.cs` 和 `LogScale.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。核对了构造与属性、输入数组及返回数组的复制、映射和反变换、链式设置、夹取、未知值、复制隔离、刻度与 Nice。

两端分别运行 755 个上游 D3 测试，均通过且无跳过。`review.d3.scales` 对照 14 组结果，覆盖递减分段、NaN、零或负值输入和对数刻度的实际输出。复现见 `tools/run-independent-review.ps1` 和 `tools/run-upstream-d3-review.ps1`。

此次接受限于任务声明。浮点极值、所有非法参数组合及图表绘制不在本次验证范围。
