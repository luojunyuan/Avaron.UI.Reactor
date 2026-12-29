# RECORD-PROPERTIES-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本任务复核 153 条元素描述记录的初始化属性。源码中每条均为两端相同类别的自动属性或位置属性。工具 `ReviewModifierSource records` 定位源码并记录来源。双端探针检查默认值、两次赋值、可空值清除、复制对象独立性、相等与哈希，以及键的保留。

固定参考结果位于 `review.record-properties`，声明清单位于 `ReviewRecordPropertyContracts.cs`。本次仅覆盖所列属性和输入。构造重载、集合、原生渲染、事件及未测平台值另行复核。
