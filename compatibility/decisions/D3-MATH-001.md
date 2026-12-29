# D3-MATH-001 缓动、统计与二分查找

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 49 条声明。

上游 `Ease/Ease.cs`、`Array/Statistics.cs`、`Array/Bisect.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。核对缓动函数和参数工厂、统计量及选择器重载、左右和中心二分的边界。

共享场景比较 37 组缓动输出、9 组统计输出和 4 组二分输出。包含端点、中间值、默认及自定义参数、NaN、空集、重复值与搜索范围。两端的上游 D3 测试也通过。复现见 `tools/run-independent-review.ps1` 和 `tools/build-d3-evidence.ps1`。

浮点极值、所有参数组合和性能仍需按实际使用场景验证。
