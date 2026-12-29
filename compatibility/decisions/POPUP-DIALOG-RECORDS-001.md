# POPUP-DIALOG-RECORDS-001

参考提交 2a8138ba741b0c8f300f6346802bd551aa415f98。

本次复核上游列出的 34 条 ContentDialogElement 和 FlyoutElement 声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、属性和记录方法，双端结果一致。

探针排除 WPF 适配器额外的 Children、OverlayInputPassThrough 别名和 Equals(WpfElement)。该决定没有验证弹层打开、按钮回调、焦点、动画、遮罩或卸载行为。
