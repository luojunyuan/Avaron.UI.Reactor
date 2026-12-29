# DATAGRID-DECLARATIONS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 165 条数据网格声明。WPF 与 WinUI 宿主运行同一个反射探针，比较 `DataGridState<T>`、`DataGridElement<T>`、`CellContext<T>`、`RowContext<T>`、`ColumnBuilder<T>`、`TypedColumns` 和 `DataGridComponent<T>` 的公开构造函数、属性与方法形状，双端一致。

该决定只覆盖 CLR 声明形状。探针没有挂载数据网格，也没有调用数据加载、选择、编辑、验证、排序、筛选或渲染路径，因此不接受这些运行时行为。后续验收应使用真实数据源和交互场景分别核对这些路径。
