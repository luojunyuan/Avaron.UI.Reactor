# RECORD-PLAIN-DIFFERENCES-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

双端诊断 `plain.groups` 中，布局、视觉和元素合并的选定有效输入一致。对 `AccessibilityModifiers.Merge(null)`，WPF 抛出 `ArgumentNullException:other`，上游抛出 `NullReferenceException`。

`plain.window-validation` 中，负宽度和 NaN 高度在 WPF 抛出 `ArgumentOutOfRangeException:value`，上游分别抛出 `ArgumentException:Width` 和 `ArgumentException:Height`。透明度、点击穿透和尺寸约束的异常类型或参数名也不同。`WithPersistence(null)` 在 WPF 抛出 `ArgumentNullException:id`，上游抛出 `ArgumentException:id`。

属性探针还发现 `FieldDescriptor.Name` 的默认值和必需成员标记不同。键盘导航与提示定位的枚举成员存在差异。相关声明及上述方法保持待复核。
