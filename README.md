# Lucky · 截图终端路径桥

[![build](https://github.com/luckymiaow/lucky-clipboard/actions/workflows/build.yml/badge.svg)](https://github.com/luckymiaow/lucky-clipboard/actions/workflows/build.yml)
[![license: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

![Lucky icon](assets/lucky-icon.png)

截图/复制图片后，在 **Windows Terminal、VS Code 内置终端、cmd/PowerShell** 里按 `Ctrl+V`，粘贴出来的是临时 PNG 的文件路径；在 **微信、Word、浏览器** 里按 `Ctrl+V`，仍然是图片。

不是截图工具本身，而是配合 Snipaste / PixPin / Win+Shift+S 使用的**剪贴板桥**。

> 下载：[Releases](https://github.com/luckymiaow/lucky-clipboard/releases) · 源码：[GitHub](https://github.com/luckymiaow/lucky-clipboard)

---

## 快速开始

1. 双击 `dist\Lucky.exe`（框架依赖版，需要 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)）。
2. 托盘出现图标后，直接用你习惯的截图工具截图（图片进入剪贴板）。
3. 到终端按 `Ctrl+V`，应得到类似：
   ```
   C:\Users\你\AppData\Local\Temp\lucky\shot_20261202_111540_606_3c39.png
   ```
4. 到微信/Word 按 `Ctrl+V`，应仍是图片。

默认是 **始终转换** 模式：所有剪贴板图片都会追加“文件 + 文本路径”，零配置。

## 工作模式

| 模式 | 行为 | 适用 |
|---|---|---|
| **始终转换（推荐）** | 任何图片都写：图片 + FileDrop + 路径文本 | 最省事，终端/聊天/文档都正常 |
| **仅匹配目标窗口** | 只有前台窗口匹配规则时才转；不匹配则暂存，`N` 秒内切到目标窗口再转 | 不想影响 Word/Outlook 等对文本敏感的场景 |
| **暂停** | 不改剪贴板 | 临时不想用 |

切换：右键托盘图标 → **工作模式**。

## 添加识别目标（鼠标拾取）

右键托盘 → **添加识别目标…**，或 设置 → **添加目标（鼠标拾取）**：

1. 屏幕变暗，出现十字准星；
2. 鼠标移到目标窗口（如 VS Code、Windows Terminal），窗口会被绿色框高亮；
3. 单击即自动填入：进程名、窗口类、名称；
4. `Esc` 或右键取消。

识别目标默认只按 **进程名** 匹配（例如 `Code.exe`），窗口类和标题包含是可选的补充条件。

> VS Code 是 Electron 单窗口，进程名无法区分“编辑区”和“终端面板”。这里直接匹配整个 `Code.exe`：
> 往编辑器里粘贴图片本来也不会成功，粘贴路径反而更有用。所以不需要做面板级识别。

## 为什么是“图片 + 文件 + 文本”三种格式

- **终端只接受文本**。图片必须落盘成文件，再把路径作为文本粘贴。
- **VS Code 内置终端只读文本**：源码里终端粘贴先 `readText()`，为空才读 VS Code 私有的 `code/file-list`，**不认资源管理器的 `CF_HDROP`**。所以只写 FileDrop 在 VS Code 里无效。
- **Word 会优先 FileDrop**：本机 Word 16 实测：
  - 图片 + 文本 → 粘贴成路径文字（污染）
  - 图片 + FileDrop + 文本 → 仍粘贴为图片（`wdInlineShapePicture`）

所以三者同时写入是最稳的组合。若你确认不需要兼容某些终端，可在设置里取消“文本路径”，但 VS Code 终端会失效。

## 配置

配置文件：

```
%APPDATA%\Lucky\settings.json
```

日志：

```
%LOCALAPPDATA%\Lucky\app.log
```

临时图片：

```
%TEMP%\lucky\shot_*.png
```

默认保留最近 100 张（可在设置里改），启动/转换时清理；超过 7 天的也会清掉。

## 构建

```powershell
# 框架依赖（小，需要 .NET 8 Desktop Runtime）
pwsh -File .\build.ps1

# 自包含（无需安装运行时，体积大）
pwsh -File .\build.ps1 -SelfContained
```

输出在 `dist\Lucky.exe`。

图标源文件在 `assets\`。修改图标后重新生成：

```powershell
python .\assets\make-icon.py   # 生成 1024x1024 源图
python .\assets\make-ico.py    # 生成 16~256 多尺寸 ico
```

需要安装 Pillow（`pip install pillow`）。`make-ico.py` 会为 16/20/24/32 使用简化构图，保证托盘小图标可读。

开发运行：

```powershell
dotnet run --project .\src\Lucky.Clipboard
```

调试参数：

```powershell
Lucky.exe --settings   # 启动并直接打开设置
Lucky.exe --picker     # 只打开鼠标拾取器（调 UI 用）
```

## 已验证 / 未验证

已验证（本机 Windows 11 26200）：

- 剪贴板写入后同时存在：图片、FileDrop、文本路径、私有标记；
- Word 16 在“图片+FileDrop+文本”下仍粘贴为图片；
- 事件驱动监听（`WM_CLIPBOARDUPDATE`）可用；
- 设置窗口、全屏拾取层、鼠标拾取窗口信息可用；
- 发布后的单文件 exe 可正常转换。

待人工抽查：

- Excel / Outlook / 企业微信 / 钉钉 等对复合格式的优先级；
- 管理员权限终端（剪贴板方案应可用；键盘钩子方案不可用，本项目没用钩子）；
- 其他终端（WezTerm、Alacritty、mintty）的文本粘贴行为。

## 已知限制

- 只处理“剪贴板里是位图”的情况；如果复制的是图片文件（资源管理器里 Ctrl+C 一个 png），不会重复转换。
- 不写键盘钩子，因此不依赖管理员权限，也不会被 AV 误报；代价是“仅匹配目标窗口”模式用“暂存 + 窗口焦点轮询”实现，不是粘贴瞬间拦截。
- 临时文件被其他程序引用期间不要手动删除；程序按数量/时间清理，不会在处理后立即删。
- 框架依赖版需要 .NET 8 Desktop Runtime；给同事分发建议用 `-SelfContained` 构建。

## 目录

```
src/Lucky.Clipboard/      C# WinForms 托盘程序
  Program.cs                  入口/单实例
  TrayContext.cs              托盘、剪贴板事件、转换、暂存逻辑
  ClipboardService.cs         复合剪贴板读写
  ClipboardListener.cs        WM_CLIPBOARDUPDATE 监听
  ImageStore.cs               临时文件保存/清理
  SettingsForm.cs             设置界面
  PickerForm.cs               全屏鼠标拾取
  NativeMethods.cs            Win32 / 窗口枚举
  AppSettings.cs              配置模型
  StartupManager.cs           开机自启
  Log.cs                      日志
poc/                          早期验证脚本（PowerShell）
docs/                         调研报告
assets/                       图标源文件与生成脚本
  lucky-icon.png          1024x1024 源图
  lucky.ico               多尺寸图标（16/20/24/32/40/48/64/128/256）
  make-icon.py                绘制源图
  make-ico.py                 生成小尺寸优化的多尺寸 ico
```

## License

MIT © 2026 luckymiaow

欢迎提 Issue / PR：<https://github.com/luckymiaow/lucky-clipboard/issues>

