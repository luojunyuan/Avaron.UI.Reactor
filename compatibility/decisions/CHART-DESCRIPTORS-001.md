# CHART-DESCRIPTORS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 54 条图表描述记录和调色板声明。WPF 与 WinUI 宿主运行同一个反射探针，核对 `ChartAxisDescriptor`、`ChartPointDescriptor`、`ChartRange`、`ChartViewport` 和 `ChartPalette` 的公开构造函数、属性与方法。探针还实例化四个记录，比较固定 `ToString` 和相等性，双端结果一致。

`ChartSeriesDescriptor` 刻意保留待复核。上游 WinUI 的 `Points` 解析到 `Microsoft.UI.Reactor.Charting.Accessibility.ChartPointDescriptor`，本地 WPF 的同名声明解析到 `Avaron.UI.Reactor.Charting.ChartPointDescriptor`，这项跨命名空间差异不能被本批次接受。图表挂载、渲染、调色板算法边界和原生控件行为也不在本决定范围内。
