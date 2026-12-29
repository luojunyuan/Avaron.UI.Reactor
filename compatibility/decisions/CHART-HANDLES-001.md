# CHART-HANDLES-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 13 条图表句柄声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `ChartHandle<T>`、`PieChartHandle<T>`、`TreeChartHandle` 和 `ForceGraphHandle` 的公开属性与 `SyncPositions` 方法形状，双端一致。

该决定只覆盖 CLR 声明形状。探针没有挂载句柄或读取原生画布，因此不接受同步后的坐标、元素树或渲染行为。
