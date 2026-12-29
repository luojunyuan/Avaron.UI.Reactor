# CHART-ACCESSIBILITY-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 32 条图表无障碍主题与调色板结果声明。WPF 与 WinUI 宿主使用同一个反射探针核对 `ForcedColorsTheme`、`HardenDiff`、`HardenOptions` 和 `HardenResult` 的公开构造函数、属性与记录方法，并比较 `HardenOptions.MaxPasses` 的固定默认值。

WPF 额外提供 `ForcedColorsTheme.Default`，WinUI 没有该属性，因此该差异保留待复核。此决定不调用系统颜色或调色板硬化算法，也不接受原生无障碍控件行为。
