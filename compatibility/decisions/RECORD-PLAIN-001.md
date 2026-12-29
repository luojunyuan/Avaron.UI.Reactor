# RECORD-PLAIN-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 134 条配置与描述数据属性。自动属性和位置属性由源码定位；分部属性同时定位声明与生成实现。修饰器的转发属性核对了读取路径及写入分组。

双端检查必需成员、可空性、映射类型、枚举形状、默认值、两次赋值、复制、哈希及清除后的相等性。另用已设置的关联属性检查写入是否保留原值。回调用受控参数直接调用。

固定结果位于 `review.record-plain`，清单位于 `ReviewPlainRecordContracts.cs`。窗口参数验证和修饰器合并的异常差异记录在 [RECORD-PLAIN-DIFFERENCES-001](../reviews/RECORD-PLAIN-DIFFERENCES-001.md)。原生行为及其他输入仍需单独复核。
