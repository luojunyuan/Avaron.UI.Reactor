# ACCESSIBILITY-RECORDS-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 42 条 `A11yContext`、`A11yDiagnostic` 和 `A11yFixSuggestion` 记录声明。WPF 与 WinUI 宿主通过公开反射比较构造函数、初始化属性和编译器生成的记录方法，双端结果一致。

该决定只覆盖记录的公开声明形状。探针没有运行无障碍扫描器、生成诊断、导出 JSON，也没有验证原生无障碍树、WCAG 判断或修复建议的运行时语义。
