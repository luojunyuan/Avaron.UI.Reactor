# D3-GENERATORS-003

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 39 条 D3 结构成员。场景直接构造并解构 `ForceLink`、`PieArc` 和 `StackPoint`，调用 Chord 记录结构的强类型与对象相等、哈希和文本方法，并遍历 Pack、Partition、Treemap 和 Tree 节点的后代或祖先。WPF 与 WinUI 的固定结果追加在 `review.d3.generators`，字段和遍历数量逐项一致。

只覆盖固定的浅层记录和小型树。集合后续修改、深层循环、并发、随机值及无效输入仍需另行验证。
