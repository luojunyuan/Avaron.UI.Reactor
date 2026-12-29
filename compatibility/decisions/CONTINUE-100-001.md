# CONTINUE-100-001 继续复核 100 条 Preview 19 声明

对照 Microsoft.UI.Reactor 锁定提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`，本批次按 `compatibility/tasks.json` 中的未复核任务顺序选取 100 条声明。任务表中的 `review` 字段统一指向本文件，证据由共享 WPF 与 WinUI 宿主直接产生。

## 范围

本批次包含 18 个已有双宿主场景的任务，共 83 条声明，再加上以下 5 个无场景任务的前 17 条声明。

- `STATE-DESCRIPTORS-001`
- `STATE-SEARCH-001`
- `MODIFIER-MERGE-001`
- `ATTACHED-STATE-001`
- `CONTROL-RECORDS-001`
- `DRAG-DATA-001`
- `GRID-STATE-001`
- `MARKDOWN-001`
- `DOCK-LAYOUT-001`
- `NAV-STACK-001`
- `CONTROL-OWNERSHIP-002`
- `DSL-LAYOUT-002`
- `DSL-TEXT-001`
- `CONTROL-TEXTBOX-001`
- `HOOKS-STATE-001`
- `COMPONENT-001`
- `LAYOUT-FITPARENT-001`
- `PREVIEW19-BRIDGE-001`
- `COMMAND-NAMES-001`（2 条）
- `DESCRIPTOR-NAMES-001`（1 条）
- `CHART-BACKGROUND-001`（6 条）
- `CHART-HELPERS-001`（7 条）
- `FLYOUT-SET-001`（1 条）

合计 100 条。其余 7 个无场景任务的 25 条声明没有在本批次标记为已复核，继续等待验收方提供可执行场景。

## 证据

- `dotnet build tests/Compatibility.Wpf -v:q` 通过。
- `dotnet build tests/Compatibility.WinUI -p:Platform=x64 -v:q` 通过。
- WPF 运行结果保存于 `artifacts/port-dev/continue-review/Wpf-remaining.json`。
- WinUI 运行结果保存于 `artifacts/port-dev/continue-review/WinUI-remaining.json`。
- 18 个场景任务对应的 22 个唯一观测键与既有预期完全一致，并且 WPF 与 WinUI 逐键一致。
- 新增的 `preview19.descriptor.names`、`preview19.chart.background` 和 `preview19.flyout.set` 三个观测键也在两个宿主中逐键一致。

新增探针位于 `tests/Compatibility.Shared/ReviewPreview19Remaining.cs`。它实际反射 `DescriptorHandler.Update` 的参数名和类型，调用 `ChartElement<T>` 与 `PieChartElement<T>` 的六个 `ChartBackground` 重载，并编译调用 `FlyoutElement.Set(Action<Flyout>)`。

## 边界与限制

- `Flyout.Set` 探针选择上游声明所需的 `Action<Flyout>` 重载。WPF 适配层还公开了一个 `Action<Popup>` 重载，这个本地扩展没有被当作上游等价证据。WPF 反射中接收者参数名为 `element`，WinUI 为 `el`，参数名差异也未计入结果。
- `Flyout.Set` 本批次只证明调用形状、编译和宿主间结果一致。弹层实际打开、重挂载和卸载后的回调清理仍需专项验收。
- 图表背景探针确认六个重载都能在两个宿主中调用并返回元素，但平台绘制的真实像素、透明合成和主题效果不在本批次内。
- WinUI 宿主运行时可能输出已知的 DIP 提示，但进程正常退出，记录结果与 WPF 对照一致。

本文件只记录独立复核证据，不把未覆盖的系统交互或平台渲染行为推断为等价。
