# D3-ARRAY-GEOMETRY-001 数组、几何和插值

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 29 条声明。

任务中的七份上游文件与 WPF 对应文件在替换命名空间、统一换行后逐字相同。核对范围和分组的顺序、重复键、缺失数值、正反刻度、退化多边形和凸包，以及数值、颜色、数组和日期插值。

共享场景 `review.d3.arrays` 与 `review.d3.geometry-interpolation` 分别有 7 组和 8 组输出，两端一致。上游 D3 测试也通过。复现见 `tools/run-independent-review.ps1` 和 `tools/build-d3-evidence.ps1`。

极大数组、所有浮点值和任意日期范围未穷举。
