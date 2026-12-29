# ELEMENT-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`Element` 的 19 个公开属性和 4 个记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。属性包含动画、上下文、附加值、主题、资源、布局和稳定键，记录成员包含两个 `Equals` 重载、`GetHashCode` 与 `ToString`。

## 证据

- `review.element.surface` 在两个宿主输出完全相同。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.element.surface`。
- 任务的 23 条声明分别对应上游索引第 2194、2196—2217 行，未把已复核的 `Extensions` 行重复纳入本批次。

## 限制

没有实例化元素、执行 `init` 复制、应用修饰器、挂载子元素，或检查动画、上下文、主题和资源行为。公开属性与记录成员匹配不代表记录复制、渲染生命周期或平台资源语义等价。
