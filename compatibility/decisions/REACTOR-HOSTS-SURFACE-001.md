# REACTOR-HOSTS-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`ReactorHost` 和 `ReactorHostControl` 的公开构造、属性和挂载方法在 WPF 与 WinUI 两个宿主上匹配。WPF 端额外的适配器构造函数没有纳入上游表面。

## 证据

- `review.reactor.hosts` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.reactor.hosts`。
- 这项检查只记录公开反射表面，不把方法存在计为宿主生命周期等价。

## 限制

没有创建宿主控件、挂载组件、等待空闲、触发错误、检查内容目标或释放线程资源。WPF 端额外构造函数被排除为适配器成员。
