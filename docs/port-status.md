# 移植与验收手册

目标是让同一份 C# 业务组件通过项目级导入在 WPF 和 WinUI 上编译，保留可观察的状态、回调和生命周期行为。两个宿主可以使用各自平台的原生控件与样式。当前对标 Microsoft.UI.Reactor v0.1.0-preview.19，尚未完成全量验收。

## 当前可用范围

开发版本 `0.1.0-dev.19.3` 使用上游 `2a8138ba741b0c8f300f6346802bd551aa415f98`。两个宿主的 26 组观察项均与固定预期相符。按公开索引的定义，7,791 条 API 声明中有 7,520 条匹配签名、237 条签名不同、34 条未找到同名声明。另有 313 条规格和项目记录。已完成独立行为复核的 44 条声明包括字符串 key、36 个主题资源键和 [7 个输入掩码与格式化方法](../compatibility/decisions/INPUT-FORMATTING-001.md)。共 8,104 条记录，8,060 条待复核，未批准任何例外。

`signature-gaps.csv` 中有 99 行涉及记录类型的 `Equals(Element)`。WPF 的不少记录继承自 `WpfElement`，编译器生成的相等方法使用直接基类型。还有一些声明在基类上提供，例如 `ReactorHostControl.WaitForIdleAsync`。比对器只接受在指定类型上直接声明的成员。其余差异涉及原生事件、控件、WinRT 存储、XAML 元数据、Composition 及尚未覆盖的功能。具体调用应结合两端源码和测试判断。

共享场景对照修饰器合并、Canvas 附加值、输入控件、拖放数据，以及 FitParent 的三次尺寸变化与卸载。状态测试比较缓存容量、最近访问、裁剪与释放，具名参数、解构和网格轨道解析，以及连续搜索的成功、失败、恢复、清空与取消。上游搜索失败时保留上次结果，成功后仍保留最近错误文本。应用应只在 `SearchState.Error` 时显示错误。

WPF 已有组件宿主、不可变元素、按 key 协调、基本 Hooks、异步资源、数据源、Yoga、部分输入控件、工厂生成器、本地化与源码映射、三项 Hooks 诊断。五个回归项目包含 543 个上游 Yoga 用例、Gallery 的 77 份示例语法及导航检查和真实 WPF 窗口交互。Gallery 的代码片段检查不等于所有片段都已独立编译执行。

第一批共享场景覆盖具名参数、文本输入控制权、事件回调、控件复用、key 不可变性、状态、嵌套组件的 Props、局部刷新、重排与清理。两个项目直接编译同一目录里的源码，由项目级 using 选择平台。WPF 另测上下文、根控件替换、提示和标题层级。输入测试通过控件属性写入，尚未验证键盘输入法、焦点及所有无障碍行为。TextBox 的 header 当前映射为自动化名称，没有 WinUI 同款的可见标题。placeholder 在有 AdornerLayer 的 WPF 窗口中显示。

新增的共享场景比较 CheckBox 和 Slider 的控制权、回调、文本布局、条件与分组构造、GridSize、36 个主题资源键和导航栈的入栈、返回、前进、重置及快照恢复。Advanced 的同源场景对照停靠布局的 JSON 往返、选中页、损坏输入、D3 比例尺和 Markdown 回调顺序及 UTF-8 字节限制。微软一侧直接编译子模块中的 Reactor.Advanced 项目。WPF 专项测试还覆盖以下内容。

| 测试入口 | 检查内容 |
| --- | --- |
| HostChecks、DialogChecks、DesktopChecks | 组件引用、Memo、错误边界、原生控件复用、导航与取消、FitParent、十万条数据的虚拟列表、命令、弹层、窗口、显示器、隐藏托盘图标 |
| HookChecks、ValidationChecks、IntlChecks | 可观察状态、持久化、表单规则、属性检查器、焦点和无障碍通知、不同语言下的消息与格式 |
| ControlChecks、CollectionChecks | WPF 输入、菜单、集合、页签、树、导航、滚动、布局等控件的挂载和事件 |
| DockChecks、ChartChecks、MarkdownChecks | 文档标签、布局保存、图表交互、异步画布资源、Markdown 块与行内样式、表格和渲染回调 |
| ModifierChecks | 文本行数、方向边距、扩展面板、交互样式和输入控件的 WPF 映射 |
| FormattingChecks | 掩码与格式化器的编辑、重绘、解析、失焦和卸载。双端还比较掩码、格式化顺序及光标位置 |
| DataGridChecks | 核对按范围预取，双端比较状态模型的首屏加载、选择、乐观提交和失败回滚。WPF 原生 DataGrid 的渲染层另测 |
| ReferenceChecks | 控件注册、前向引用、目标替换、列表、无障碍标签与卸载 |
| CommandPickerChecks | 标准命令、快捷键、禁用与解绑，文件和文件夹选择器的配置、已知目录、取消和错误输入 |
| FluentChecks | WPF 原生 Set 参数、事件订阅和清理、命令与具名参数 |
| EmbeddedHostChecks、ServiceChecks、ScrollChecks | 嵌入现有窗口、目标替换和释放、异常日志、文字属性重置、连接动画清理、网格间距、滚动与缩放 |
| EditorChecks、FormContractChecks、FocusValidationChecks | DataGrid 编辑器提交与回滚、表单编辑器选择、校验、焦点重验与异步内容 |
| SuggestChecks、TemplateChecks、NavigationCacheChecks | 查询取消和过期结果、模板回收与更新、导航缓存保留和淘汰 |
| CommandRuntimeChecks、PopupContractChecks、MediaRuntimeChecks | 命令、弹出菜单、九宫格像素、媒体控件开关、无效地址与异步加载错误 |
| ChartRuntimeChecks、CanvasProtocolChecks | 图表交互、原生画布的挂载与重绘、释放、停靠渲染器注册 |

## 平台差异与剩余工作

- 648 条基础修饰器声明里有 57 条签名差异，其中 40 条涉及 Set，14 条涉及事件参数，另外三条涉及文字装饰和富文本选区。WPF 使用 TextDecorationCollection。富文本选区颜色仍保留为附加值，不能保证选区显示与 WinUI 一致。
- Image 的九宫格通过 WPF 绘图实现。媒体播放、暂停和停止按钮需要 AdornerLayer。测试覆盖按钮附加与移除、相对路径、非法 URI 和本地文件缺失。实际音视频播放需要可用的 Windows 媒体组件与解码器，未验证所有格式。
- 列表工厂支持显式创建与回收，部分集合仍会预先构建全部子项。大数据列表优先使用经过十万行测试的 VirtualList。连接动画在同一轮更新内按键匹配，用二维平移实现，尊重系统关闭动画的设置。跨窗口动画、进程间拖放、跳转列表的桌面发布仍需实机验证。
- 文件选择器用 WPF 公共对话框实现。文件类型过滤、初始目录和选择结果有自动化测试。按钮标题、视图偏好、历史设置和虚拟位置受系统对话框限制，未自动操作可见的文件窗口。密码预览需要 AdornerLayer。字符间距、原生无障碍行为和复杂字形仍需人工核对。

- 业务组件可参考 tests/Compatibility.Shared 的同源写法。在应用入口分别设置命名空间导入。原生控件的 `.Set`、路由事件参数、主题资源对象和窗口类型会随平台变化。不要将 WPF 专属参数放进共用组件。
- ContentDialog 使用受所有者窗口约束的 WPF 模态窗口。教学提示使用 Popup，角落位置会归入对应边。虚拟列表按估计行尺寸计算可见区，不保证可变高度滚动与 WinUI 一致。多屏遮挡是窗口顺序提示。托盘图标的自动化测试不向桌面通知区写入可见图标。
- WPF 使用系统颜色和本地资源。AcrylicBrush 使用着色或高对比度回退，没有背景模糊。动画通过 WPF 属性动画和位图帧实现。二维变换忽略 Z 轴，退出动画、WinUI Composition、动画源格式、触摸惯性、视觉细节及读屏体验仍需对照。
- WebView2 依赖 Microsoft.Web.WebView2 及 Edge WebView2 Runtime。MapControl 使用 Azure Maps Web SDK，只有应用显式提供令牌才加载在线资源。应用方负责服务权限、用量和密钥管理。离线测试不验证在线服务、浏览器进程和实际地图画面。
- WPF 将 Advanced 工厂放在根 Factories 中。WinUI 应用需额外导入 Microsoft.UI.Reactor.Advanced.Factories。命名空间映射可参考两个 Compatibility 项目的 Using。WPF 画布用 DrawingContext 绘制，设备、虚拟分区和帧调度仍有差异。图表辅助功能、停靠跨窗口拖放及 Markdown 多行选择定位需进一步对照。Markdown 跨块复制测试使用内存写入器验证成功和失败路径，未验证系统剪贴板或所有复杂排版。
- Advanced 的交互细节、工具链、工作台及上游分析器没有完整迁移。尚未为每个签名和所有公开类型建立双端场景。Wpf 前缀的原生工厂单独列示。报告中的未分配项保留为待验证。

## 开发包

在仓库根目录执行 `.\verify.cmd package`。它先执行 full，再用 Release 配置打包。tools/test-package.ps1 核对源提交、生成器、分析器、构建目标、许可证和依赖白名单。随后把已还原的微软 WebView2 SDK 与新包放入临时源，使用空的 NuGet 缓存和独立项目离线还原。用例分别从构建目录和发布目录启动 WPF，验证生成控件、部署 .resw、状态更新、清理和 Advanced 控件，并检查故意在条件分支调用 Hook 时的诊断编号。仅成功后才复制包、符号包和 SHA256 文件至 artifacts/packages。干净提交还会生成 *-verified.zip，包含相同提交的比对报告、原始记录和 signature-gaps.csv。该表只列当前版本中缺少同名声明或签名存在差异的条目。尚未验证行为的匹配项需查阅完整报告。

构建开发包不会打 tag，也不会上传到 NuGet 源。同一开发版本可能有多个构建，按源提交和 SHA256 区分。对外分发前使用干净提交，切换同版本构建时用独立包缓存避免复用旧版本。

## 本地和 CI

运行 `.\verify.ps1 full`。需要能启动 Windows UI 的桌面、.NET 11 SDK 和 .NET 10 运行时。WinUI 项目独立按 x64 或 ARM64 构建，引用固定的微软源码，并携带 Windows App Runtime。主解决方案只包含 WPF、跨平台回归项目和核对工具。

- `artifacts/compatibility/index.html` 是离线看板，含签名、原始行号、变更文件、任务和实际记录。
- `report.json` 提供同一批结构化数据。`summary.md` 用于 GitHub Actions，两个宿主各写自己的 JSON 文件。
- 失败时先看具体的检查名和观察项。两端都要满足 `compatibility/expected.json`，缺项、额外项、值错、顺序错、无输出或进程超时都会失败。
- `.\verify.ps1 compare <WPF文件> <WinUI文件>` 只回放历史数据，不产生新的通过记录。完整运行后执行 `.\tools\verify-instruments.ps1`，确认故意丢失文字和同时缺少观察项都会被拒绝。
- `inventory`、`wpf`、`full`、`release` 每次都生成各自的新快照。只有当前运行的结果计入状态。验证过程中避免其他进程切换源码。

## 如何认定完成

`tools/PortVerifier` 从两个 Git 对象读取微软生成的 API 索引。身份包含分区、所属类型和完整签名。类型声明、自定义控件引用、主题、枚举、Advanced、规格文档、源项目和测试项目也进入清单。签名改动会显示为旧条目移除和新条目增加。变更文件关闭了重命名推断，移动体现为删除和新增。跨区可能重复表达同一能力，不能用条目总数估计剩余工时。

基础和 Advanced 工厂、修饰器与 Hooks 从本次编译的程序集反射得到候选签名。扫描包括 Element 扩展、Component 和 RenderContext 的实例方法及相关 Hook 扩展。比较包含参数名、参数顺序、默认值、泛型名称和返回类型，省略命名空间、引用类型可空标注、泛型约束等细节。Component 上的 Hooks 按上游 RenderContext 形式显示。主题条目比较资源键，枚举比对成员名和顺序，数值单独验证。日常检查要求基础工厂、基础 Hooks、引用构建器、主题键和 Advanced 的工厂、修饰器、Hooks 均能匹配。

公开类型、构造函数、属性、方法、事件及引用构建器按照微软 ApiIndex 的文本格式检查。先定位声明类型，再比对该类型自己声明的公开成员。不同命名空间出现同名类型时保留歧义，类型标题匹配不会自动覆盖成员。一个功能可能同时出现在工厂、类型和多个成员条目中，签名相似也可能只是平台类型恰好同名。具体调用用共享源码检验。规格、项目和测试项目只做清点，保留待比对状态。

1. 验收方在 `compatibility/tasks.json` 中指定稳定编号、契约键、上游出处、范围、观察项及未决差异。在 `tests/Compatibility.Shared` 建立可复现的场景，先跑微软参考实现并结合源码确认预期。通过文件范围约束的实现任务才分配给执行者。
2. 实现者通过 `.\verify.ps1 task <ID>` 领取上下文，使用 `task/<ID>` 分支。CI 从 PR 基线提交读取规则，禁止在同一实现任务中修改自己的验收依据。维护验收标准使用单独的维护 PR，CODEOWNERS 指定复核责任人。
3. 实现问题应记录两端输出、影响和后续工作。场景通过后由复核方检查未覆盖路径。接受时在 `compatibility/decisions` 新建包含任务号和目标完整 SHA 的记录，任务的 `review` 填文件名。例见 KEY-001。必须有匹配的签名、通过本轮双端与全部回归、具备复核记录才能计入已验收。
4. 例外放入 `compatibility/exceptions.json`，每项需要 contract、commit、reason 和 review，决定文件必须包含完整契约键和目标 SHA。不能同时登记为任务与例外。批准的例外继续显示，不能计为兼容。
5. 日常运行要求已接入的行为和声明通过。release 还要求工作树干净且所有当前条目均已验收或具备已批准例外。该命令只检查，不发布包或创建 tag。GitHub 的 tag 工作流是在推送后检查，正式打 tag 前应先对同一提交执行 release。

## 升级固定版本

日常检查还会逐条保护 `compatibility/signature-baseline.json` 列出的签名。它按上游 API 索引的 Git 对象和行号标识声明。丢失已匹配的重载、参数名或默认值时，即使新增同等数量的匹配项也会失败。该文件不授予行为验收。运行 inventory 或 full 会生成 `artifacts/compatibility/signature-baseline.next.json`，仅供复核。实施任务禁止更新基线。维护者在独立变更中检查差异，并在升级索引时按完整声明重新核对保护范围。

保留主仓库与上游子模块的独立历史。首次运行脚本会拉取锁定的两个 tag，之后复用本地版本。若子模块已初始化却与主仓库记录不一致，先确认无本地工作，再执行 `git submodule update --init -- upstream/Microsoft.UI.Reactor`。

先用 `git -C upstream/Microsoft.UI.Reactor fetch --depth=1 origin tag <新tag>` 获取明确版本，再运行 `.\verify.ps1 upgrade <新tag>`。检查输出的 `artifacts/compatibility/upgrade.json`、上游 CHANGELOG、规格、源码及测试差异，尤其要看没有改 API 的行为变化。

在独立维护 PR 中更新上游子模块和锁文件，暂存 gitlink。清点增删、迁移任务和复核记录，逐项重评平台例外。运行完整历史回归和新增场景，核对后再接受基线。升级提案不会自动覆盖已有预期。
