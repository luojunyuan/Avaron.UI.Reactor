# TEMPLATED-COLLECTIONS-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`TemplatedListViewElement<T>`、`TemplatedGridViewElement<T>` 和 `TemplatedFlipViewElement<T>` 的公开表面在 WPF 与 WinUI 两个宿主上通过同一运行时探针核对。构造函数、初始化属性、只读计数属性、记录生成方法和选择访问方法均匹配。

## 证据

- WPF 与 WinUI 的 `review.templated.collections` 输出包含三个类型，且每条输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.templated.collections`。
- 这项检查只记录公开反射表面，不把签名匹配计为控件行为等价。

## 限制

没有创建列表、网格或翻页控件，也没有验证选择同步、回调、虚拟化、项工厂、`Set` 配置、复用或卸载生命周期。WPF 控件身份和 WinUI 专有属性仍需平台级行为测试单独确认。
