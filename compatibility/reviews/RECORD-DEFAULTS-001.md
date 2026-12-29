# RECORD-DEFAULTS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

双端记录属性探针发现以下默认值差异，相关声明继续待复核。

| 属性 | WinUI | WPF |
| --- | --- | --- |
| `NavigationViewElement.OpenPaneLength` | `NaN` | `320` |
| `NavigationViewElement.CompactPaneLength` | `NaN` | `48` |
| `SliderElement.TickPlacement` | `Inline` | `None` |

前两项分别位于上游 `src/Reactor/Core/Element.cs` 和本地 `Collections/NavigationElements.cs`。WPF 挂载时也将 `NaN` 映射为 320 和 48，描述对象仍可直接观察到差异。滑块还存在枚举成员差异，上游提供 `Inline` 和 `Outside`，WPF 枚举提供 `Both`。实现方需核对默认值和平台映射。

运行 `tools/run-independent-review.ps1` 生成属性观测，再运行 `tools/build-record-source-evidence.ps1` 定位源码和差异。
