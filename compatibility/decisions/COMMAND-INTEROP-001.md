# COMMAND-INTEROP-001 命令桥接

对照 Microsoft.UI.Reactor `2a8138ba741b0c8f300f6346802bd551aa415f98`，接受任务列出的 3 条声明。

上游 `Core/CommandInterop.cs` 与 WPF 对应文件在替换命名空间、统一换行后逐字相同。共享场景核对普通命令创建时调用 `CanExecute`、禁用状态、执行参数，以及泛型命令默认启用和参数转发。

两端的 4 组结果一致。桥接器未订阅 `CanExecuteChanged`，重新创建普通命令才更新其状态。复现见 `tools/run-independent-review.ps1`。宿主控件路由与异步生命周期另测。
