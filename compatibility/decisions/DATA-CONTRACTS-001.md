# DATA-CONTRACTS-001 数据契约与集合变更

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 47 条声明。

上游 `DataPage.cs`、`FilterDescriptor.cs`、`SortDescriptor.cs`、`RowKey.cs` 和 `IDataSource.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。核对记录的构造、复制、解构、相等、哈希与文本，行键转换和枚举值。

共享场景从真实内存数据源读取分页和能力标志，订阅集合及属性变化，检查移除和重复释放后的通知，并通过可变接口创建、更新、删除和取消。两端的 9 组结果一致。文化敏感查询另有差异，相关 8 条声明见 [DATA-CULTURE-001](../reviews/DATA-CULTURE-001.md)，暂不接受。复现见 `tools/run-independent-review.ps1`。

远程数据源、事务和多线程行为仍需单独验证。
