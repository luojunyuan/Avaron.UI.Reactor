# POPUP-ELEMENT-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`PopupElement` 的公开构造、内容、偏移、开关、回调属性和记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。WPF 适配器额外的相等重载不属于上游声明，探针已排除。

## 证据

- `review.popup.element` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.popup.element`。
- 任务的 14 条声明对应上游索引第 4344—4357 行。

## 限制

没有创建弹出层、打开或关闭窗口、应用偏移、触发回调，或检查焦点、输入和宿主生命周期。公开形状匹配不代表弹出层定位、交互、清理或平台资源语义等价。
