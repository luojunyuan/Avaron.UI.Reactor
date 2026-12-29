# D3-SCALES-003 其他比例尺

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 89 条声明。

上游 `PowScale.cs`、`OrdinalScale.cs`、`BandScale.cs`、`QuantizeScale.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。后两份文件也包含点、分位数、阈值及静态工厂。核对属性和方法、域与值域、反向映射、边界、未知值、隐式增长、复制和链式设置。

两端分别运行 755 个上游 D3 测试，均通过且无跳过。共享场景 `review.d3.scale-families` 的 18 组输出一致。其中序数副本没有继承关闭隐式增长的设置，两端均如此。复现见 `tools/run-independent-review.ps1` 和 `tools/run-upstream-d3-review.ps1`。

接受范围限于任务声明。空数组、非法参数与浮点极值组合尚未穷举。
