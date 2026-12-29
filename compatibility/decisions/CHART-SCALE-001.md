# CHART-SCALE-001 线性比例尺

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 6 条声明。

上游 `src/Reactor.Advanced/Charting/D3/Scale/LinearScale.cs` 与 WPF `Advanced/Charting/D3/Scale/LinearScale.cs` 在统一换行并替换命名空间后逐字相同。核对构造、正反变换、复制、夹取和未知值设置。共享场景 `advanced.scaling` 在两端通过。

`IndependentReviewCases.LinearScaleCases` 另测递减值域、零宽值域、越界、NaN 和副本的设置隔离。三组输入的七个结果逐项相同。复现见 `tools/run-independent-review.ps1`。其他比例尺和屏幕坐标不在本任务范围内。
