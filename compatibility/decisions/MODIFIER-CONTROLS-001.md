# MODIFIER-CONTROLS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本任务复核 88 条控件修饰器声明。两端源码均为相同的直接记录赋值，参数位置和赋值顺序一致。工具 `ReviewModifierSource` 通过 Git 对象定位方法，输出源码位置、赋值和代码。复杂、歧义及枚举元数据不同的声明均未纳入本任务。

双端探针构造控件描述对象，调用修饰器两次，记录输入、可观测属性、复制后的原对象状态和可选参数默认值。参考结果来自锁定的 WinUI 宿主，固定在 `review.modifier-controls`。签名范围位于 `ReviewSpecificModifierContracts.cs`。

本次覆盖描述对象赋值。实际控件渲染、平台事件、系统资源、输入法和未测输入仍需分别验证。源码证据和运行记录可以通过 `tools/ReviewModifierSource` 与 `tools/run-independent-review.ps1` 重新生成。
