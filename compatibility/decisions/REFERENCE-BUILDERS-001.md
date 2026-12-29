# REFERENCE-BUILDERS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 5 条 `ControlDescriptor` 和 `ReactorBinding` 的 `Reference`/`ReferenceList` 声明。WPF 与 WinUI 宿主加载各自程序集后，通过公开反射成员比较方法名、泛型参数、参数类型和返回类型，双端结果一致。

该决定只覆盖 CLR 声明形状。探针没有创建元素引用、读取或写入目标控件，也没有运行 reconciler，因此不接受引用生命周期、清理顺序、集合更新或控件赋值行为。
