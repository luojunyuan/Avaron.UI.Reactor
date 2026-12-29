# MODIFIER-DATA-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核任务包含 58 条尚未分配的通用修饰器声明。另有 8 条使用同一探针，已由先前任务负责。探针在两个宿主上构造同一文本描述对象，调用每个重载两次，记录布局、视觉、无障碍和附加属性的变化，并检查原对象及首次结果保持不变。含可选参数的重载还以默认值调用一次。

固定参考结果位于 `compatibility/expected.json` 的 `review.modifier-data`。签名清单位于 `tests/Compatibility.Shared/ReviewModifierContracts.cs`，探针实现位于 `ReviewElementModifiers.cs`。参考结果取自锁定的 WinUI 宿主，并与 WPF 逐项比较。

复核覆盖参数到描述数据的映射，包括网格、画布、弹性布局、边距、尺寸、对齐、可见性、变换和无障碍字段。原生控件渲染、平台事件、系统主题以及无效输入仍需独立验证。源码入口另见 `GridExtensions.cs`、`CanvasExtensions.cs` 和 `FlexExtensions.cs`。
