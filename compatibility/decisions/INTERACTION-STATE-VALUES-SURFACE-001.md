# INTERACTION-STATE-VALUES-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`InteractionStateValues` 的公开构造、八个可选数值和 Brush 属性及四个记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。

## 证据

- `review.interaction.state.values` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.interaction.state.values`。
- 任务的 14 条声明对应上游索引第 3148—3161 行。

## 限制

没有创建状态转换、应用动画、合并 Brush、检查 nullable 默认值或执行渲染。公开形状匹配不代表动画插值、优先级、资源和生命周期语义等价。
