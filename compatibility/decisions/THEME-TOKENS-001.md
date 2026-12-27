# THEME-TOKENS-001 — 主题属性与资源键

本次核对的 Microsoft.UI.Reactor 提交为 `2a8138ba741b0c8f300f6346802bd551aa415f98`。范围为任务列出的 36 个 `Theme` 属性各自返回的 `ThemeRef.ResourceKey` 字符串。

逐项提取上游 `src/Reactor/Core/Theme.cs` 和 WPF `src/Avaron.UI.Reactor/Elements/Theme.cs` 中的公开静态属性。两边均有 36 个属性，每个名字对应的资源键字面量均与任务契约一致。`tests/Compatibility.Shared/SharedControls.cs` 中有 36 个不同的调用，覆盖了两份清单的每个属性。

按调用顺序核对 `theme.resources`，微软 WinUI 和 WPF 实际返回的 36 个字符串逐项等于固定预期。包括 `Theme.SystemSolidAttention` 的 `SystemFillColorSolidAttentionBackgroundBrush`，它和普通注意色的键不同。

该结论仅涉及属性和键。主题字典查找、自定义资源的解析顺序、颜色、画面、高对比度及主题切换均需单独验证。
