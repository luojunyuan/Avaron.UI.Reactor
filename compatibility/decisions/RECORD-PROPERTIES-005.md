# RECORD-PROPERTIES-005

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 4 条形状记录属性。上游 `Element.cs` 的 `GenerateReactorWrapper` Include 清单分别列出 Rectangle 的 `RadiusX`、`RadiusY`、`StrokeThickness` 和 Ellipse 的 `StrokeThickness`，生成记录体没有以普通属性声明出现在源文件中，因此源码定位器标为缺失。WPF 的显式记录属性、WinUI 的生成属性和两端 `review.record-properties` 固定场景结果均已核对。

范围仅限生成器清单、固定赋值、复制和可空清除。生成器其他选项、原生形状渲染以及极端值仍需单独复核。
