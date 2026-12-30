# 轻译 LiteTranslate

一个轻便的 Windows 中英翻译悬浮窗：**只支持手动复制粘贴**——自己复制文字 → 粘贴到输入框 → 点“翻译”或按 `Ctrl+Enter` → 点“复制”拿走译文。

- **无开机自启**：绝不随系统启动，不写注册表启动项，也没有自启选项；只有你手动双击它时才运行。
- **无取词**：不划词、不读取你选中的文字、不监听剪贴板、不做 OCR、不截图。
- **只做手动复制粘贴**：程序不会自动获取任何内容；只有你点“复制”按钮时才会写入剪贴板。
- **轻便**：单文件约 78 KB，免安装，不依赖 Python/Node。

![界面预览](docs/preview.png)

<details>
<summary>放大后的效果（拖动窗口边缘或四角）</summary>

![放大后的界面预览](docs/preview-large.png)

</details>

## 下载使用

仓库里已经带了成品 [LiteTranslate.exe](./LiteTranslate.exe)，下载后直接双击运行即可；也可以下载源码自己编译。

## 怎么用

1. 双击 `LiteTranslate.exe`。免安装，单文件约 78 KB。
2. 窗口默认置顶显示在屏幕右上角。把文字粘贴或输入到上面的框里。点击上面的输入框（空的时候也可以直接点），会出现闪烁的光标和淡蓝色边框；占位提示只在未聚焦时显示。
3. 点蓝色 **翻译** 按钮，或按 `Ctrl+Enter`。
4. 译文出现在下面的框里；点 **复制** 即可拿走。
5. 想换方向可以点 `自动` / `英 → 中` / `中 → 英`；`自动` 默认按中英文字符和接口检测来判断。
6. 点 **清空** 同时清空输入和译文。
7. **调整大小：** 把鼠标移到窗口的任意边缘或四角，按住拖动即可自由放大 / 缩小（最小 440×380，逻辑像素；右下角有三条小斜线作为把手）。窗口变高时，输入框和译文框会一起变高；变宽时两者一起变宽，长一点的原文和译文都能同时显示更多。窗口大小会被记住。

### 快捷键和窗口

| 操作 | 说明 |
|---|---|
| `Alt+Q` | 全局呼出 / 隐藏窗口（若被占用会自动改用 `Ctrl+Alt+Q`、`Ctrl+Shift+Q`、`Ctrl+Alt+T`，窗口底部会显示实际热键） |
| `Ctrl+Enter` | 翻译输入框里的文字 |
| `Esc` | 隐藏到系统托盘（程序仍在运行） |
| 右上角 `−` / `×` | 隐藏到系统托盘，不退出程序 |
| 拖动顶部标题或空白处 | 移动窗口，位置会被记住 |
| 拖动窗口任意边缘或四角 | 任意调整窗口大小（最小 440×380；右下角有三道小斜线提示） |
| `置顶` | 切换窗口是否始终在最上层 |
| 托盘图标左键单击 | **直接显示窗口**；窗口已在前台时再单击可隐藏到托盘（双击同样只切换一次） |
| 托盘右键 | 显示窗口、隐藏窗口、重置窗口位置和大小、翻译引擎、退出 |

**要真正结束程序：** 右键托盘图标 → **退出**。直接点窗口的 `×` 只是把它收进托盘。

每次最多翻译 **10000 个字符**；内容过长会有提示。翻译期间输入框仍可编辑，返回时如果发现输入已经变化，会丢弃旧结果并提示重新翻译。

## 翻译引擎

默认是 **自动（Google → MyMemory）**，不需要账号或 API Key：

1. 优先使用 Google 免费网页接口（`clients5.google.com` 为主，`translate.googleapis.com` 为备用）；
2. Google 都失败时自动回退到 MyMemory。

托盘右键 → **翻译引擎** 也可以手动指定：

- `自动（Google → MyMemory）`：推荐
- `Google`
- `MyMemory`

### 已知限制

- 翻译需要**联网**，且文字会发送给对应的第三方翻译服务。**不要输入密码、密钥或涉密、敏感内容。**
- 两个都是公开免费接口，没有 SLA，可能限流、变慢、改协议或失效。开发时实测过 `translate.googleapis.com` 的旧 gtx 接口返回 HTTP 429，因此程序内置了多通道回退；如果所有通道都失败，界面会显示中文错误提示，稍后重试或切换引擎即可。
- 只面向**英文 ↔ 中文**。自动模式遇到其他语言时会尽量翻译成中文或英文，但不保证。
- Google/MyMemory 的免费接口没有翻译记忆、术语库或人工润色；机翻结果请自行判断。

## 没有做什么

- **没有开机自启**：不写 `HKCU\...\CurrentVersion\Run`，没有自启选项，没有 `--autostart`，不创建计划任务。
- **不取词/不划词**：没有键盘钩子、鼠标取词、选中文本读取。
- **不做 OCR**：没有截图文字识别。
- **不监听剪贴板**：不会在你复制时后台自动读取；只会在你点“复制”按钮时写剪贴板。

## 兼容性

- 面向 **Windows 10（1903 及以上）和 Windows 11**，使用系统自带的 .NET Framework 4.8（这两个系统一般已自带；如系统精简掉了，需要先装 .NET Framework 4.8）。
- 以 AnyCPU 构建，32/64 位均可运行。
- 已包含 Win10/11 兼容清单、系统 DPI 感知（100%–200% 等缩放会相应调整窗口）和 Windows 11 圆角（DWM 圆角属性，失败时自动回退到区域裁剪）。
- **实测环境：** Windows 10 专业版 19041，125% DPI。Windows 11 没有实机跑过；代码按 Win11 兼容方式编写并带回退，但请在 Win11 上自行试一下。

## 文件和配置

- `LiteTranslate.exe`：主程序，单文件，约 78 KB，实测工作集约 32 MB。
- `build.ps1`：重新编译脚本（用系统自带的 csc.exe，不需要安装 Visual Studio / Node / Python）。
- `src/`：源码（C# 5，WinForms，.NET Framework 4.x）。
- `tests/`：翻译和界面自测代码。
- `tests/TranslatorTests.cs`：翻译引擎控制台测试源码，编译后生成 `build/TranslatorTests.exe`。
- `tests/UiTests.cs`：界面集成测试源码，编译后生成 `build/UiTests.exe`；会真实创建窗口、点击按钮、验证复制/清空/热键消息/托盘菜单。
- `docs/preview.png`：界面预览截图。
- `%APPDATA%\LiteTranslate\settings.ini`：保存置顶状态、翻译方向、引擎、窗口位置和窗口大小。
- `%APPDATA%\LiteTranslate\error.log`：只在翻译失败或出现异常时写入错误详情（例如接口返回 429 的原因）。
- 想恢复首次运行状态：退出程序后删除 `%APPDATA%\LiteTranslate` 文件夹即可。

## 重新编译和测试

在项目根目录下执行（需要 Windows 自带的 .NET Framework 4.x 编译器，脚本会生成到 `build/`，该目录不提交到仓库）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
[Console]::OutputEncoding = [Text.Encoding]::UTF8
.\build\TranslatorTests.exe
.\build\UiTests.exe
```

说明：

- `build.ps1` 里的字符串必须是纯 ASCII（PowerShell 5.1 读取无 BOM 脚本的编码限制）；图标里的“译”是用 `[char]0x8BD1` 画出来的。
- 图标是多尺寸 DIB 帧 ICO（不是 PNG 帧），这样 .NET Framework 的 `Icon` 类在托盘、窗口和 exe 资源里都能正确读取。
- 翻译通道现在是 `clients5.google.com` 优先，`translate.googleapis.com` 备用，最后 MyMemory；不要再把 Bing Edge 的 `edge.microsoft.com/translate/auth` 加回来（已返回 404）。
- 界面源码的限制：C# 5 语法（不能用 `?.`、字符串插值、`nameof` 等）；`Program.cs` 的入口和 `UiTests.cs` 的入口在测试编译时通过 `/main:` 区分。

## 许可证

[MIT](LICENSE) © 2026 chao-zaix10086
