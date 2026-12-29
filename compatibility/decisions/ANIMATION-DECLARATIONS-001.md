# ANIMATION-DECLARATIONS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 17 条动画声明。WPF 与 WinUI 宿主通过公开反射比较 `AnimationConfig` 记录、`AnimationScope` 状态属性和 `Animations` 静态入口，双端结果一致。

该决定只覆盖公开声明形状。探针没有运行动画、异步动画或嵌套作用域，也没有验证缓动计算、线程限制、异常处理和清理语义。
