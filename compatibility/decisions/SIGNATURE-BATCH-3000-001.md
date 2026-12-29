# SIGNATURE-BATCH-3000-001 Preview 19 签名批次

对照 Microsoft.UI.Reactor 锁定提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`，按当前报告顺序处理前 3,000 条未分配且 `shape=match` 的 API 声明。任务表中的 `SIGNATURE-BATCH-3000-001` 保存完整合同列表，选择集使用 UTF-8、以换行连接后的 SHA-256 校验为 `5196626F6E89E411D9AB3B474FF0700E504DA0308060E3A521E84C506CDAAB3F`。

## 复核范围

- `Factories` 193 条
- `Modifiers` 483 条
- `Hooks` 73 条
- `Public types` 2,251 条

这些声明全部来自 `upstream/Microsoft.UI.Reactor/skills/reactor.api.txt`，当前 WPF 公开表面由 `PortVerifier.Surface` 逐条反射匹配到上游签名。报告中只纳入 `shape=match` 的条目，`different`、`missing` 和 `unassessed` 没有进入本批次。

## 证据和限制

本批次是签名复核。它确认类型、成员、参数、默认值和返回形状与锁定 API 索引相符，不能证明重载解析、泛型约束、可空性、平台控件映射、运行时行为或生命周期等价。行为等价继续由带 WPF 和 WinUI 场景的任务单独证明。

运行 `dotnet run --no-build --project tools/PortVerifier -- inventory` 时，报告会把这些条目标记为 `accepted-signature`，仪表盘显示为“签名已复核”。这与带行为场景的 `accepted` 状态分开统计。
