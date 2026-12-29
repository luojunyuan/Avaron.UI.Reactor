# preview.19 签名差异与处理决定

本页保留 271 条改动的处理快照。后续独立复核进度见[独立复核记录](independent-review-preview19.md)，实时状态以完整验证报告为准。

## PREVIEW19-BRIDGE-001 复核入口

产品提交 `0c73e40`，测试基点 `bc2f947`。原差异中的 237 条签名不同、34 条缺失均已逐行对照。该产品提交运行 `.\verify.cmd full` 后，7,791 条声明的 `shape` 均为 `match`，27 组双端观察符合固定预期。当时 8,104 条总记录中有 44 条独立复核，8,060 条待复核，例外为 0。该产品提交没有新增验收决定，也没有替换签名基线。

1. 用 [271 条复核清单](preview19-luna.csv) 的 `Line` 定位锁定版 `skills/reactor.api.txt`。用 `git diff bc2f947 0c73e40 -- src/Avaron.UI.Reactor` 隔离产品改动。CSV 保存本轮结果。最新结果以 `artifacts/compatibility/report.json` 的 `rows` 为准。
2. 从仓库根目录运行文末的双端命令，再执行 `.\tools\verify-instruments.ps1` 检查比较器。签名比较会省略类型命名空间，不能据此推断 WinRT 类型身份、程序集兼容性或行为一致。
3. 先复核 P1 的 34 条调用，再按 P2 的控件与宿主功能核对 119 条平台映射，最后核对 P3 的 118 条声明。逐项记录上游行号、最小调用、两端结果和未决差异。待补场景或未分配的条目仍须按[移植手册](port-status.md)处理。

[共享场景](../tests/Compatibility.Shared/Preview19Calls.cs) 对比命令、记录复制、相等性、构造、行内字体和图表等 19 个值。[WPF 补充检查](../tests/Compatibility.Wpf/Preview19AdapterChecks.cs) 覆盖 40 个 Set 挂载、文件和位图往返、队列、XAML 查找、缓动、连续导航及卸载。后者只验证 WPF。仍需独立核对跨进程拖放、真实设备和不同 DPI 的窗口、第三方 XAML 组件及完整动画效果。

### 旧 WPF 调用迁移

- 具名参数改为 `command → cmd`、`control → ctrl`、`ChartBackground(color) → ChartBackground(background)`、D3 颜色重载 `Brush(color) → Brush(c)`、`index → seriesIndex`、`Fmt/Gray(value) → Fmt/Gray(v)`。透明度 0.5 现在得到 127。
- `WpfAdapters` 下的回调对象把操作转到实际 WPF 控件，可经 `Native` 取回控件。重载同时可用时优先原生 WPF 回调。事件包装器保留 `Original`，按键使用 `VirtualKey`。宿主、合成器、XAML 和拖放均使用本地实现，直接使用微软平台专有类型的调用须调整。
- `GetFilesAsync` 与 `GetBitmapAsync` 现在返回存储项和流引用。需要旧类型时调用 `GetFilePathsAsync` 与 `GetBitmapSourceAsync`。同步读取可显式指定 `out IReadOnlyList<string>` 或 `out BitmapSource`。WPF 文件传输依赖本地路径，流引用按快照读取，跨进程延迟提供仍需单测。
- `RichTextInline.FontFamily` 使用字体名称。选区颜色使用 `SolidColorBrush`。枚举旧别名 `Acrylic` 和 `HostBackdrop` 分别迁移到 `AcrylicThin` 和 `MicaAlt`。99 个记录增加了在本类型声明的相等入口，分派给记录相等实现。14 个继承属性转发到原有状态。

## 改动前的分析快照

本次对照 WPF 代码 `8eedda9` 和微软提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。在 Windows x64 上使用 .NET SDK 11.0.101。先处理 **34 条已复现的源码编译问题**，其中 32 条在原报告中有同名候选。仅筛选 `missing` 会漏掉它们。

| 优先级 | 处理依据 | different | missing | 合计 |
| --- | --- | ---: | ---: | ---: |
| P1 | 共享调用在 WinUI 编译通过，在 WPF 编译失败 | 32 | 2 | 34 |
| P2 | 需按平台验证控件、输入、渲染、资源或宿主语义 | 101 | 18 | 119 |
| P3 | 继承、记录、访问器或枚举差异，保留严格记录 | 104 | 14 | 118 |
| 合计 | | 237 | 34 | 271 |

这是该版本的分析快照。当前逐行结果见运行 `.\verify.cmd full` 后的 `artifacts/compatibility/signature-gaps.csv`。用 `Line` 定位微软 `skills/reactor.api.txt`，用 `Category`、`Finding`、`Action` 查看原因和处理决定。[分类表](../compatibility/signature-triage.json) 只针对锁定提交和索引对象，按上游行号及差异类型查找。新差异显示为 `unclassified`。若 WPF 候选改变但差异类型未变，须复核原判断。分类不改变签名、验收或例外。

## 先处理的 11 个任务

下面的错误来自[共享编译样例](preview19-calls/Calls.cs)。每个任务的契约、上游入口和 WPF 范围已写入[任务表](../compatibility/tasks.json)。用 `.\verify.cmd task COMMAND-NAMES-001` 等命令查看。当前均待补行为场景，编译样例不代替双端运行证据。

| 错误 | 任务 | 条数 | 实现与验收要点 |
| --- | --- | ---: | --- |
| CS1739 | COMMAND-NAMES-001 | 2 | 先对齐 `cmd`，验证同步、异步命令和用户回调优先级。 |
| CS1739 | DESCRIPTOR-NAMES-001 | 1 | `Update` 对齐 `ctrl`，核对更新与重复订阅。 |
| CS1739 | CHART-BACKGROUND-001 | 6 | 两个图表的 3 种重载都对齐 `background`。 |
| CS1739 | CHART-HELPERS-001 | 7 | 对齐 `c`、`v` 和 `seriesIndex`，保留字符串画刷重载的 `color`。 |
| CS0310 | FRAME-CTOR-001 | 1 | `new FrameElement()` 可调用，可选参数构造却不能满足 `where T : new()`。增加显式无参构造并验证默认导航状态。 |
| CS0117 | NUMBERBOX-FORMATTER-001 | 1 | 已有扩展方法，缺少可初始化属性。两种路径须共享状态。 |
| CS0029 | RICHTEXT-FONT-001 | 1 | 行内字体赋值要支持字符串。先处理已使用 WPF 字体对象的调用。 |
| CS1929 | COLLECTION-SET-001 | 5 | 为 ItemsView 和四种模板视图补接收类型，按实际创建的 ListBox、ListView、TabControl、TreeView 验证。 |
| CS1929 | LAZY-SET-001 | 2 | 真实的滚动宿主与 ItemsRepeater 不同，验证模板替换、复用和卸载。 |
| CS1929 | FLYOUT-SET-001 | 1 | 区分锚点和弹出层，覆盖打开、重开及回调释放。 |
| CS0200 | LAYOUT-CHILDREN-001 | 7 | `with { Children = [] }` 失败。统一各布局的子元素存储，验证副本、基类读取、重排及渲染一致。 |

首先对齐 16 个具名调用。重命名参数会影响已使用旧参数名的 WPF 源码，位置调用不受重命名影响。C# 不支持仅按参数名重载，迁移说明需列出旧名和新名。图表还要单独对照透明度。微软 `D3Charts.Brush` 直接转换为字节，WPF 的 `ToAlpha` 先四舍五入，输入 0.5 时分别为 127 和 128。签名匹配后仍要复核这个行为。

## 平台与声明差异

- **P2 的 119 条**包括 32 个原生控件配置、33 个输入事件、4 个快捷键、3 个滑动图标、11 个拖放接口、12 个文字装饰和选区接口、1 个布局属性、2 个导航缓动、4 个窗口或调度接口、3 个合成器接口、14 个 XAML 接口。把事件的修饰器、状态与绑定按事件族一起核对。文件与位图分别检查路径过滤、取消和资源释放。XAML 和合成器先核对实际使用方式，再交独立复核方决定是否存在平台例外。
- **P3 的 118 条**包括 99 个记录相等方法、14 个继承成员、3 个额外的初始化入口和 2 个枚举。宿主 5 个成员、两个分裂按钮 6 个属性、堆叠布局 2 个属性和展开控件 1 个属性均可通过父类访问。避免为消除差异而重复声明。MarkdownParserFlags 两端源码的成员及值相同，索引排序与反射声明顺序不同。BackdropKind 多出两个同值别名，另验序列化和名称回读。

另按索引中的接收类型逐项编译了 99 个 `item.Equals(other)` 调用（`other` 的静态类型为 `Element`）和 32 个 `item.Set(configure: _ => { })` 调用，两端均通过。仍需核对实际分派、相等结果、哈希，以及回调中访问具体平台属性时的差异。P2、P3 没有获得批量验收。

## 复跑共享编译检查

先从仓库根目录完成 `.\verify.cmd full`。下列独立样例使用本次生成的 Debug 程序集，只做编译，不执行回调，也不加入日常解决方案。

```powershell
dotnet build docs/preview19-calls/Calls.csproj -p:HostUI=WinUI
dotnet build docs/preview19-calls/Calls.csproj -p:HostUI=Wpf
```

在原快照中，WinUI 成功，WPF 报告表中的 34 处错误。当前 [Calls.cs](preview19-calls/Calls.cs) 和 [Related.cs](preview19-calls/Related.cs) 在两端均应编译成功，合计覆盖这 34 处调用、99 个相等入口和 32 个原生控件回调。
