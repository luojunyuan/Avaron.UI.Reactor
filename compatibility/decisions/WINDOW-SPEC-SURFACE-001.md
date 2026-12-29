# WINDOW-SPEC-SURFACE-001

Target baseline commit: `2a8138ba741b0c8f300f6346802bd551aa415f98`.

## 结论

`WindowSpec` 的构造函数、窗口选项属性、记录生成方法、验证入口和持久化入口在 WPF 与 WinUI 两个宿主上匹配。

## 证据

- `review.window.spec` 的两个宿主输出逐字匹配。
- `tools/run-independent-review.ps1 -NoBuild` 报告 `MATCH review.window.spec`。
- 这项检查只记录公开反射表面，不把记录方法存在计为窗口行为等价。

## 限制

没有创建窗口、验证参数、应用持久化、检查 DPI、位置、嵌入或错误处理行为。
