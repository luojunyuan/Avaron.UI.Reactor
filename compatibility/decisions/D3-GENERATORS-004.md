# D3-GENERATORS-004

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 80 条 D3 工厂、setter、布局配置和可见节点成员。场景实际调用面积、分箱、聚类、Delaunay、密度、曲线链接、打包、分区、路径工厂、饼图、径向、Ribbon、Sankey、符号和 Treemap 的配置链，并读取节点属性。WPF 与 WinUI 的固定结果追加在 `review.d3.generators`，逐项一致。

范围只覆盖固定参数和小型数据。布局边界、随机输入、无效参数、深层树和并发修改仍需单独验证。
