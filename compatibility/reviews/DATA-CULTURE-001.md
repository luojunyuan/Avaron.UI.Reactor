# DATA-CULTURE-001 文化敏感的数据查询

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`。当前不接受任务所列 8 条声明。

上游 `src/Reactor/Data/Providers/ListDataSource.cs` 使用请求的 `Culture` 和 `CultureTextComparison` 处理搜索、字符串过滤和排序。WPF 的同名数据源使用序数忽略大小写匹配，并以默认比较器排序。可观察数据源继承该查询实现。

在 Windows 上，使用名称依次为 `I`、`ı`、`İ`、`i`、`café`、`cafe\u0301` 的六行，按行号 1 至 6 查询。

| 请求 | WinUI | WPF |
| --- | --- | --- |
| tr-TR 搜索 `ı` | 1,2 | 2 |
| tr-TR StartsWith `ı` | 1,2 | 2 |
| fr-FR Contains `café` | 5,6 | 5 |
| fr-FR EndsWith `é` | 5,6 | 5 |
| tr-TR 按名称升序 | 5,6,2,1,4,3 | 5,6,4,1,3,2 |
| fr-FR Equals `café` | 5 | 5 |

运行 `tools/run-independent-review.ps1` 查看 `data.culture`。差异会使脚本返回 1。实现方需核对显式文化、默认文化及精确匹配，再补充双端回归。
