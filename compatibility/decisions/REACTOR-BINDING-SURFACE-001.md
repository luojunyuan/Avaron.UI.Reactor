# REACTOR-BINDING-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`ReactorBinding<TElement>` 与静态 `ReactorBinding` 的公开入口在 WPF 与 WinUI 两个宿主上匹配。泛型事件绑定、键盘和指针事件、引用绑定以及抑制回写方法均已由相同探针核对。

## 证据

- `review.reactor.binding` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.reactor.binding`。
- 这项检查只记录公开反射表面，不把方法存在计为事件路由或引用生命周期等价。

## 限制

没有挂载事件、触发输入、检查事件取消、引用解析、回写抑制、重复订阅或卸载清理。WPF 事件适配器与 WinUI 路由事件对象的行为仍需平台场景单独确认。
