# ADVANCED-FACTORIES-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 9 条高级工厂声明。WPF 与 WinUI 宿主从各自导出的高级 `Factories` 类型中按方法名筛选并比较数据网格、Markdown 和 Win2D 工厂签名，双端一致。

该决定只覆盖工厂方法的 CLR 声明形状。探针没有调用工厂，也没有创建数据网格、Markdown 元素或 Win2D 控件，因此不接受参数校验、元素构造、渲染或回调行为。
