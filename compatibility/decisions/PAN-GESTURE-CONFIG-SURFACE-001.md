# PAN-GESTURE-CONFIG-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`PanGestureConfig` 的公开构造、回调、轴向、距离、惯性和记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。

## 证据

- `review.pan.gesture.config` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.pan.gesture.config`。
- 任务的 13 条声明对应上游索引第 4143—4155 行。

## 限制

没有创建手势、发送指针序列、执行轴向或最小距离过滤、触发回调，或检查惯性与控件生命周期。公开形状匹配不代表手势识别和平台输入语义等价。
