# INPUT-FORMATTING-001 输入掩码与格式化顺序

对照 Microsoft.UI.Reactor `v0.1.0-preview.19` 的提交 `2a8138ba741b0c8f300f6346802bd551aa415f98`。接受本任务列出的 7 个方法。上游 `skills/reactor.api.txt` 第 3663、3664、3665、3667、3668、2817、2818 行的签名均匹配，包括占位符默认值 `'_'`。

逐项核对上游 `src/Reactor/Controls/` 和 WPF `src/Avaron.UI.Reactor/Controls/` 下的 `MaskedTextBox/MaskEngine.cs` 与 `Formatting/InputFormatter.cs`。两端编译同一份 `tests/Compatibility.Shared/AdvancedCases.cs` 的 `Formatting()`，先运行微软参考实现，再核对 WPF。`input.formatting` 的 17 个值逐项一致。

| 方法 | 两端观察结果 |
| --- | --- |
| `MaskEngine.Apply` | 掩码 `000-00` 用 `*` 补齐 `12` 得到 `12*-**`，输入 `12345` 得到 `123-45`。掩码 `-9A0-` 遇到 `B3` 时，可选数字位不消耗字母，结果为 `-_B3-`。 |
| `MaskEngine.GetRawValue` | 从 `123-45` 取回 `12345`。指定 `*` 后从 `12*-**` 取回 `12`。 |
| `MaskEngine.IsComplete` | 缺少必填数字时为假，补齐后为真。仅缺可选数字的 `-_B3-` 为真。 |
| `MaskEngine.NextInputPosition` | 从 `000-00` 的分隔符位置 3 向后找到 4。从 `-9A0-` 的末尾分隔符向后返回掩码长度 5。 |
| `MaskEngine.PreviousInputPosition` | 从位置 3 向前找到 2。从开头分隔符向前返回 `-1`。 |
| `FormatterPipeline.Format` | 依次去空白、转大写、截断到 4 个字符，结果为 `TEST`，光标从 7 调整到 4。先加方括号再加圆括号得到 `([x])`。 |
| `FormatterPipeline.Parse` | 解析 `TEST` 保持原值。解析 `([x])` 时先去圆括号再去方括号得到 `x`，若按注册顺序解析则会残留 `[x]`。 |

复核范围限于上述算法。两端的 `IsComplete` 都只遍历已提供的字符，调用方直接传入短字符串时不能据此推断所有必填位都已填写。原生编辑、输入法和焦点行为另验。
