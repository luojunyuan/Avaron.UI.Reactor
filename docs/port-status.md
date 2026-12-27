# 移植与验收手册

目标是让同一份 C# 业务组件通过项目级导入在 WPF 和 WinUI 上编译，保留可观察的状态、回调和生命周期行为。两个宿主可以使用各自平台的原生控件与样式。当前对标 Microsoft.UI.Reactor v0.1.0-preview.19，尚未完成全量验收。

## 当前可用范围

WPF 已有组件宿主、不可变元素、按 key 协调、基本 Hooks、异步资源、数据源、Yoga、部分输入控件、工厂生成器、本地化与源码映射、三项 Hooks 诊断。五个回归项目包含 543 个上游 Yoga 用例、Gallery 的 77 份示例语法及导航检查和真实 WPF 窗口交互。Gallery 的代码片段检查不等于所有片段都已独立编译执行。

第一批共享场景覆盖具名参数、文本输入控制权、事件回调、控件复用、key 不可变性、状态、嵌套组件的 Props、局部刷新、重排与清理。两个项目直接编译同一目录里的源码，由项目级 using 选择平台。WPF 另测上下文、根控件替换、提示和标题层级。输入测试通过控件属性写入，尚未验证键盘输入法、焦点及所有无障碍行为。TextBox 的 header 当前映射为自动化名称，没有 WinUI 同款的可见标题。placeholder 在有 AdornerLayer 的 WPF 窗口中显示。

目前仍缺少大量控件、修饰器、Hooks、动画、主题、窗口与输入能力、Advanced、开发工具和上游分析器。Wpf 前缀的原生工厂与上游同名 DSL 分开核对。报告中的未分配项不能视作已完成，已有实现也要补证据。

## 本地和 CI

运行 `.\verify.ps1 full`。需要能启动 Windows UI 的桌面、.NET 11 SDK 和 .NET 10 运行时。WinUI 项目独立按 x64 或 ARM64 构建，引用固定的微软源码，并携带 Windows App Runtime。主解决方案只包含 WPF、跨平台回归项目和核对工具。

- `artifacts/compatibility/index.html` 是离线看板，含签名、原始行号、变更文件、任务和实际记录。
- `report.json` 提供同一批结构化数据。`summary.md` 用于 GitHub Actions，两个宿主各写自己的 JSON 文件。
- 失败时先看具体的检查名和观察项。两端都要满足 `compatibility/expected.json`，缺项、额外项、值错、顺序错、无输出或进程超时都会失败。
- `.\verify.ps1 compare <WPF文件> <WinUI文件>` 只回放历史数据，不产生新的通过记录。完整运行后执行 `.\tools\verify-instruments.ps1`，确认故意丢失文字和同时缺少观察项都会被拒绝。
- `inventory`、`wpf`、`full`、`release` 每次都生成各自的新快照。只有当前运行的结果计入状态。验证过程中避免其他进程切换源码。

## 如何认定完成

`tools/PortVerifier` 从两个 Git 对象读取微软生成的 API 索引。身份包含分区、所属类型和完整签名。类型声明、自定义控件引用、主题、枚举、Advanced、规格文档、源项目和测试项目也进入清单。签名改动会显示为旧条目移除和新条目增加。变更文件关闭了重命名推断，移动体现为删除和新增。跨区可能重复表达同一能力，不能用条目总数估计剩余工时。

基础工厂、修饰器与 Hooks 从本次编译的程序集反射得到候选签名。比较包含参数名、参数顺序、默认值、泛型名称和返回类型，省略命名空间、引用类型可空标注、泛型约束等细节。Component 上的 Hooks 按上游 RenderContext 形式显示。编译共享源码检验具体调用。其他分区先记录为待比对，正式验收前需要补相应映射与检验器。

1. 验收方在 `compatibility/tasks.json` 中指定稳定编号、契约键、上游出处、范围、观察项及未决差异。在 `tests/Compatibility.Shared` 建立可复现的场景，先跑微软参考实现并结合源码确认预期。通过文件范围约束的实现任务才分配给执行者。
2. 实现者通过 `.\verify.ps1 task <ID>` 领取上下文，使用 `task/<ID>` 分支。CI 从 PR 基线提交读取规则，禁止在同一实现任务中修改自己的验收依据。维护验收标准使用单独的维护 PR，CODEOWNERS 指定复核责任人。
3. 实现问题应记录两端输出、影响和后续工作。场景通过后由复核方检查未覆盖路径。接受时在 `compatibility/decisions` 新建包含任务号和目标完整 SHA 的记录，任务的 `review` 填文件名。例见 KEY-001。必须有匹配的签名、通过本轮双端与全部回归、具备复核记录才能计入已验收。
4. 例外放入 `compatibility/exceptions.json`，每项需要 contract、commit、reason 和 review，决定文件必须包含完整契约键和目标 SHA。不能同时登记为任务与例外。批准的例外继续显示，不能计为兼容。
5. 日常运行要求已接入的行为和声明通过。release 还要求工作树干净且所有当前条目均已验收或具备已批准例外。该命令只检查，不发布包或创建 tag。GitHub 的 tag 工作流是在推送后检查，正式打 tag 前应先对同一提交执行 release。

## 升级固定版本

保留主仓库与上游子模块的独立历史。首次运行脚本会拉取锁定的两个 tag，之后复用本地版本。若子模块已初始化却与主仓库记录不一致，先确认无本地工作，再执行 `git submodule update --init -- upstream/Microsoft.UI.Reactor`。

先用 `git -C upstream/Microsoft.UI.Reactor fetch --depth=1 origin tag <新tag>` 获取明确版本，再运行 `.\verify.ps1 upgrade <新tag>`。检查输出的 `artifacts/compatibility/upgrade.json`、上游 CHANGELOG、规格、源码及测试差异，尤其要看没有改 API 的行为变化。

在独立维护 PR 中更新上游子模块和锁文件，暂存 gitlink。清点增删、迁移任务和复核记录，逐项重评平台例外。运行完整历史回归和新增场景，核对后再接受基线。升级提案不会自动覆盖已有预期。
