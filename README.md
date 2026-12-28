# Avaron.UI.Reactor

在 WPF 上用 Microsoft.UI.Reactor 的方式写 C# 组件。当前对标 [v0.1.0-preview.19](https://github.com/microsoft/microsoft-ui-reactor/tree/2a8138ba741b0c8f300f6346802bd551aa415f98)，仍在移植中。该版本号表示微软参考实现，Avaron 尚未发布兼容版本。

```csharp
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

public sealed class Counter : Component
{
    public override Element Render()
    {
        var (count, setCount) = UseState(0);
        return VStack(
            Heading(content: $"Count {count}"),
            TextBox(),
            Button(label: "Add", onClick: () => setCount(count + 1))
        ).Margin(20);
    }
}
```

在 WPF 窗口中设置 `Content = new ReactorHost(new Counter())`，关闭窗口时释放宿主。要运行 Gallery，在 Windows 上用 .NET 11 SDK 执行 `dotnet run --project samples/Avaron.UI.Reactor.Gallery`。

## 安装开发包

下载 [GitHub Actions](https://github.com/luojunyuan/Avaron.UI.Reactor/actions/workflows/verify.yml) 中通过检查的主分支构建，解压 `nuget-<提交号>`。也可以在本地运行以下命令。包版本 `0.1.0-dev.19.3` 表示开发快照。安装前请核对同目录的 SHA256 以及包内 nuspec 中的源提交。

```powershell
.\verify.cmd package
dotnet new wpf -o .\artifacts\nuget-test\QuickStart
dotnet add .\artifacts\nuget-test\QuickStart package Avaron.UI.Reactor --version 0.1.0-dev.19.3 --no-restore
dotnet restore .\artifacts\nuget-test\QuickStart --source "$PWD\artifacts\packages" --source https://api.nuget.org/v3/index.json
```

已有项目也可以将解压目录设为 Visual Studio 的本地包源，启用 nuget.org 以还原微软 WebView2 SDK，并在项目文件中使用以下配置。

```xml
<PropertyGroup>
  <TargetFramework>net11.0-windows</TargetFramework>
  <UseWPF>true</UseWPF>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="Avaron.UI.Reactor" Version="0.1.0-dev.19.3" />
</ItemGroup>
```

现有的 [独立消费项目](tests/Package.Consumer/Program.cs) 演示了控件生成、资源键、状态重绘、卸载、Markdown、停靠布局、图表和画布。WebView2 和在线地图需 Edge WebView2 Runtime，地图还需要 Azure Maps 凭据。其余 WPF 控件无需启动浏览器。当前平台差异见[移植手册](docs/port-status.md)。

干净提交通过打包检查后，`artifacts/packages/*-verified.zip` 会同时包含 NuGet 包、符号包、SHA256、上游版本锁和验证记录。解压后打开 `index.html` 查看本次测试和待验收项，或在 `signature-gaps.csv` 中筛选缺失及不一致的声明。文件名中的 verified 表示已执行项目配置的检查。正式兼容版本还须通过 `release`。

## 查看进度

当前源码的 27 组同源观察项已在两端运行。7,791 条 API 声明均通过索引签名检查。[本轮 271 条改动](docs/preview19-signatures.md) 待独立核对使用方式和平台行为。独立行为复核已覆盖 44 条声明，包括字符串 key、36 个主题资源键和 [7 个输入掩码与格式化方法](compatibility/decisions/INPUT-FORMATTING-001.md)。完整记录见随包的 `index.html`，正式兼容版本仍待验收。

在 Windows x64 或 ARM64 上安装 .NET 11 SDK 和 .NET 10 运行时。在仓库根目录运行下列命令。首次运行会取回微软子模块和两个固定 tag，并还原 NuGet 包。

```powershell
.\verify.cmd full
Start-Process .\artifacts\compatibility\index.html
```

Windows 默认禁止直接执行脚本时，以下命令均可用 `verify.cmd` 代替 `verify.ps1`。启动器仅为这一次运行设置 PowerShell 执行策略。

[GitHub Actions](https://github.com/luojunyuan/Avaron.UI.Reactor/actions/workflows/verify.yml) 的每次检查也会提供可下载的离线报告。展开任务查看测试范围，选择任一接口查看对应上游声明、WPF 候选签名和验收状态。切到两版差异可以检查新增与移除，行为变化还要查看源码和变更记录。

| 命令 | 用途 |
| --- | --- |
| `.\verify.ps1 inventory` | 只核对版本与声明，生成未运行场景的快照 |
| `.\verify.ps1 task` | 查看已拆分的任务 |
| `.\verify.ps1 task COMPONENT-001` | 只读一项任务、源码位置、修改范围和预期值 |
| `.\verify.ps1 wpf` | 跑五组回归与 WPF 端场景，适合本地迭代 |
| `.\verify.ps1 full` | 在相同条件下运行 WinUI，比较记录并核对独立预期 |
| `.\verify.ps1 package` | 完整比较通过后，生成并独立还原、运行和检查 NuGet 包，输出到 `artifacts/packages` |
| `.\verify.ps1 release` | 额外要求工作树干净，全部条目完成验收或有已批准的例外。当前会阻止发布 |
| `.\verify.ps1 upgrade <tag>` | 比较一个已取回的上游 tag，输出升级提案，不改变当前目标 |

日常检查成功只代表已配置的检查通过。上游索引的每一行都保留在报告中，未分配的条目持续显示。项目范围、已知缺口和验收方法见 [移植手册](docs/port-status.md)。给实现者分配任务前先读 [工作约定](AGENTS.md)。

## 来源

微软仓库以 Git 子模块固定，版本清单在 [upstream.lock.json](compatibility/upstream.lock.json)。Gallery 使用本地 C# 组件和嵌入资源，WPF-Samples 仅作设计与资源参考。许可证见 [第三方声明](THIRD-PARTY-NOTICES.md)。
