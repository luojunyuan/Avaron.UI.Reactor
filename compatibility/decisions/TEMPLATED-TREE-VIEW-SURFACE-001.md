# TEMPLATED-TREE-VIEW-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`TemplatedTreeViewElement<T>` 的公开表面在 WPF 与 WinUI 两个宿主上通过同一运行时探针核对。构造函数、11 个初始化属性和 18 个公开方法的签名均匹配，记录生成的 `Equals`、`GetHashCode`、`ToString` 与 `Deconstruct` 也匹配。

## 证据

- WPF 探针输出 `templated-tree-view:TemplatedTreeViewElement<!0>`。
- WinUI 探针输出相同的类型、构造函数、属性读写标记和方法签名。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.templated.tree.view`。
- 本次探针未修改产品代码，也未把结构匹配计入运行时行为通过。

## 限制

这项检查没有创建树控件，也没有验证节点渲染、层级差分、展开和选择回调、拖放、重排、虚拟化、`Set` 配置或卸载后的资源释放。WPF 的实际 `TreeView` 与 WinUI 的 `TreeView` 仍需要平台级生命周期测试和人工验收。
