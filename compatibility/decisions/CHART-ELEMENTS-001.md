# CHART-ELEMENTS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 61 条图表元素声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `PieChartElement<T>`、`PieSliceLayout`、`ForceGraphElement` 和 `TreeChartElement<T>` 的公开构造函数、属性与方法形状，双端一致。

该决定只覆盖 CLR 声明形状。探针没有渲染图表、创建句柄、执行布局或读取几何结果，因此不接受图表渲染、交互、动画和布局行为。
