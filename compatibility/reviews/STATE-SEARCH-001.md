# STATE-SEARCH-001 待处理的构造与防抖差异

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。现有 `state.search` 只证明正常查询的稳定状态。独立诊断发现以下差异，任务暂不接受。

| 输入 | WinUI | WPF |
| --- | --- | --- |
| `new SearchManager<int>(null!, 1)` | 构造成功 | 构造抛出 `ArgumentNullException:search` |
| 防抖值为 `-2` 后执行 `Search("query")` | 抛出 `ArgumentOutOfRangeException:dueTime` | 安排查询 |
| 执行 `Search(null!)` | Idle | Idle |

上游入口为 `src/Reactor/Controls/AutoSuggest/AutoSuggestElement.cs`，WPF 入口为 `src/Avaron.UI.Reactor/Controls/SearchManager.cs`。上游直接保存委托和防抖值。WPF 构造时检查委托，并将防抖值限制为非负数。

影响涉及依赖参数校验时机的调用方。实现方需核对这两个输入的兼容要求，并补充双端场景。修复后还需核对取消和过期查询。运行 `tools/run-independent-review.ps1` 可复现，存在差异时脚本返回 1。
