# CHART-SERIES-DESCRIPTOR-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 9 条 `ChartSeriesDescriptor` 声明。WPF 端新增了上游对应的 `Charting.Accessibility` 记录，WinUI 端使用上游同名记录。两个宿主通过反射比较 `ChartPointDescriptor` 与 `ChartSeriesDescriptor` 的构造函数、属性、记录方法，并创建两个相同值的序列记录验证相等性，结果一致。

该决定不覆盖图表渲染、无障碍自动化、点集合变更、数据格式化或图表生命周期行为。WPF 原有 `Charting` 命名空间记录仍保留，供既有调用继续使用。
