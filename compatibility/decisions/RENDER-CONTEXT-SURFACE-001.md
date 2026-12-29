# RENDER-CONTEXT-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`RenderContext` 的公开构造和 63 个标准 Hook、拾取器、窗口、导航、状态及持久化入口在 WPF 与 WinUI 两个宿主上匹配。探针只记录上游公开的无参构造，宿主内部使用的带调度器构造未纳入公开表面。

## 证据

- `review.render.context` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.render.context`。
- 这项检查只记录公开反射表面，不把方法存在计为 Hook 或资源生命周期等价。

## 限制

没有执行渲染上下文、拾取器、窗口、持久化、订阅、导航、动画或清理行为。参数返回形状匹配不代表 Hook 顺序、线程、取消或平台资源语义等价。
