# Avaron.UI.Reactor

用 C# 和 Hooks 构建原生 WPF 界面。需要 Windows、.NET 11 和启用 WPF 的项目。该开发包以 Microsoft.UI.Reactor v0.1.0-preview.19 为迁移目标，部分 API 和行为仍在移植。它不会引入 WinUI 或 Windows App SDK 运行时。

在启用 `UseWPF` 的 `net11.0-windows` 项目中添加以下组件。包已包含源码生成器、Hooks 分析器和 .resw 部署目标。NuGet 会同时还原 Microsoft.Web.WebView2。使用浏览器或地图控件时需要 Edge WebView2 Runtime，地图还需 Azure Maps 凭据。详见包内 docs/port-status.md。

```csharp
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;

public sealed class Counter : Component
{
    public override Element Render()
    {
        var (count, setCount) = UseState(0);
        return VStack(12,
            Heading($"Count {count}"),
            TextBox(placeholderText: "Note"),
            Button(label: "Add", onClick: () => setCount(count + 1))
        ).Margin(20);
    }
}
```

在现有窗口的构造函数中调用下列代码。窗口关闭时释放宿主，以清理订阅和副作用。

```csharp
var host = new ReactorHost(new Counter());
Content = host;
Closed += (_, _) => host.Dispose();
```

[移植范围和已知差异](https://github.com/luojunyuan/Avaron.UI.Reactor/blob/main/docs/port-status.md) · [源码和验证报告](https://github.com/luojunyuan/Avaron.UI.Reactor)

同一个包还包含 Markdown、图表、停靠布局、DataGrid 和基于 WPF 的画布适配器。使用上面的静态导入即可调用 `Markdown("## Notes")`。自定义渲染使用 `Avaron.UI.Reactor.Advanced.Markdown.MarkdownOptions`。图表工厂可通过 `using static Avaron.UI.Reactor.Charting.Charts;` 引入。画布使用 WPF 绘图上下文，不能直接调用微软 Win2D 的原生设备接口。
