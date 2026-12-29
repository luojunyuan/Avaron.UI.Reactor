# ACCESSIBILITY-SCANNER-001

参考提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。

本次复核 2 条扫描器入口声明。WPF 与 WinUI 宿主的 `AccessibilityScanner` 反射结果一致，并用空诊断列表实际调用 `ExportJson`，两端均产生零计数、空严重级别字典、空检查字典和空诊断数组。

`Scan(Element)` 的参数涉及 WPF/WinUI 的 `Element` 类型映射，本批次只记录其入口形状，不接受扫描器遍历、规则判断、原生无障碍树或 WCAG 行为。
