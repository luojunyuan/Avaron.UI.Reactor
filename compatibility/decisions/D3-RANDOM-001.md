# D3-RANDOM-001 随机分布工厂

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 15 条声明。

上游 `Random/Random.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。核对 14 个工厂的参数、生成委托、退化值和校验时机。

两端分别采样 64 次，比较输出边界是否成立，并核对确定性结果与无效参数的异常类型和参数名。随机样本本身不要求相同。复现见 `tools/run-independent-review.ps1` 和 `tools/build-d3-evidence.ps1`。

本次未验证分布的统计拟合、极端参数和随机序列可重复性。
