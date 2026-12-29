# RECORD-PROPERTIES-002

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本任务复核 174 条元素记录属性。两端源码均为相同类别的自动初始化或位置属性。源码位置和分类由 `ReviewModifierSource records` 生成，枚举成员及数值经过比较。

探针对标量和少量内存集合执行复制与赋值，对回调传入受控参数并直接调用。检查原对象、前一次复制和键的保留。固定结果位于 `review.record-properties-002`，声明清单位于 `ReviewRecordPropertyContractsNext.cs`。

原生事件派发、控件渲染、集合变更通知和其他构造路径仍需独立验证。
