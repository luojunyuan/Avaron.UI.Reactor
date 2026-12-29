# TEMPLATED-TREE-BASE-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`TemplatedTreeViewElementBase` 的 17 个公开树操作方法和记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。WPF 适配层额外声明的 `Equals(WpfElement)` 不在上游 17 条声明中，探针已明确排除。

## 证据

- `review.templated.tree.base` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.templated.tree.base`。
- 任务的 17 条声明对应上游索引第 5920—5936 行。

## 限制

没有创建树节点、执行选择或展开回调、应用原生控件配置，或检查递归子项、拖放、重排、虚拟化和生命周期行为。WPF 专有的 `Equals(WpfElement)` 适配器重载只在本地实现中存在，不计入上游表面匹配。
