# preview.19 签名差异与处理决定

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

## 复现编译差异

先从仓库根目录完成 `.\verify.cmd full`。下列独立样例使用本次生成的 Debug 程序集，只做编译，不执行回调，也不加入日常解决方案。

```powershell
dotnet build docs/preview19-calls/Calls.csproj -p:HostUI=WinUI
dotnet build docs/preview19-calls/Calls.csproj -p:HostUI=Wpf
```

在上述快照中，WinUI 成功，WPF 返回非零并报告表中的 34 处错误。先排除程序集缺失和引用错误。修复后按具体调用检查错误是否消失，不以保留某个错误总数为目标。
