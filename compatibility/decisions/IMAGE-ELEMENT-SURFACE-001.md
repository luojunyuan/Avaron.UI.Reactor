# IMAGE-ELEMENT-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`ImageElement` 的公开构造、尺寸、九宫格、显示和图片回调属性以及记录成员在 WPF 与 WinUI 两个宿主上的反射表面逐字匹配。WPF 适配器额外的相等重载不属于上游声明，探针已排除。

## 证据

- `review.image.element` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.image.element`。
- 任务的 14 条声明对应上游索引第 3030—3043 行。

## 限制

没有加载图片、执行九宫格绘制、触发打开或失败回调、解析 `Stretch` 或检查图像资源生命周期。公开形状匹配不代表图像解码、布局、绘制或资源清理语义等价。
