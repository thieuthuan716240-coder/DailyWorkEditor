# Daily Work 编辑器

简体中文 · [English](README.en.md)

把常用网站、文件和软件放进一份 Markdown 笔记。用 Windows 窗口整理链接、检查失效目标、清理重复项，在原来的笔记应用里继续写正文。

[下载 Windows 便携包](https://github.com/thieuthuan716240-coder/DailyWorkEditor/releases/latest/download/DailyWorkEditor-windows.zip) · [版本与校验值](https://github.com/thieuthuan716240-coder/DailyWorkEditor/releases/latest) · [试用反馈](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback.yml) · [报告问题](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=bug.yml)

![用中文界面整理示例笔记中的网站](examples/editor.png)

## 安装与试用

1. 在装有 .NET Framework 4.8 的 Windows 上下载并解压便携包，双击 `DailyWorkEditor.exe`。程序未签名，Windows 可能提示未知发布者。可按下方方法先核对下载文件。
2. 首次启动跟随系统界面语言，中文系统显示中文，其他系统显示英文。欢迎页和编辑器右上角可随时切换 **中文** 或 **English**。应用会记住选择，切换时保留当前修改和搜索词。
3. 选择 **试用示例笔记**，按 Ctrl+F 搜索 `docs`，双击“文档目录”，改成“常用手册”。点 **确定**，按 Ctrl+S 保存，再按 Esc 清除搜索。
4. 退出后重新打开示例，确认新名称和其他链接都在。点 **恢复备份**，按本地时间选中改名前的版本，点 **恢复所选版本…** 并确认，即可还原整份示例。

中英文示例各自保存进度。要从头试一次，可复制[中文示例](examples/demo.md)或[英文示例](examples/demo.en.md)，再用 **打开已有笔记** 选择副本。

## 整理自己的笔记

选择 **新建笔记** 可在新文件里创建三个分区。也可以先备份已有的本机 UTF-8 `.md` 文件，再在笔记里添加以下二级标题。每条链接单独占一行。

```markdown
## 网站

1. [示例项目](https://example.org/)

## 文档

## 软件
```

| 操作 | 方法 |
| --- | --- |
| 添加条目 | 切到对应页签，点 **新增**。网站可选浏览器，文件和软件可浏览选择，软件限 `.exe` |
| 搜索 | Ctrl+F 按名称、网址或路径筛选，页签显示匹配数，Esc 清除筛选 |
| 修改或移除 | 双击或按 F2 修改。Delete 只移除链接，保留目标文件 |
| 保存 | Ctrl+S 或 **保存到笔记** 会保存全部修改，包括被筛选隐藏的条目 |
| 处理外部修改 | 先记下未保存的修改，再点 **重新读取**。保存和恢复时若发现外部改动，程序会停止写入 |

每类分区只能出现一次。网站也可用 `Websites`，文档可用 `文件`、`Documents` 或 `Files`，软件可用 `Programs`。切换界面语言会保留原有标题。

支持单行有序或无序列表。修改后的链接可能重新编号。请避免嵌套列表、多行链接和复杂 HTML。重复分区、未闭合的代码围栏、前置区或注释会阻止读取。

## 检查链接与清理重复项

这两个工具会列出整份笔记中符合条件的链接，包括未保存的修改和搜索时隐藏的条目。

- **检查链接** 默认只检查本机文件和软件是否存在，不会打开文件或运行程序。检查结果仅供核对，不会自动删除条目。
- 检查网站时，只勾选可信的公开网址，点 **检查勾选的网站…**。确认后，程序才会解析符合条件的域名并向网站发送 HTTP `HEAD` 请求。域名、路径和 IP 地址可能被记录。程序会跳过带查询参数或片段的网址，不跟随重定向。路径本身也可能含私人信息。超时、跳转或拒绝请求时请手动确认。
- **清理重复项** 按目标分组。网址的浏览器、路径、查询参数或片段有差异时会分别保留。文件和软件按各自类别的绝对路径比较，忽略大小写。对照原行号勾选要移除的条目，每组至少留一条。点 **移除所选项** 后检查结果，按 Ctrl+S 才会写入笔记。

## 备份与恢复

保存或恢复会改变笔记内容时，应用先把磁盘上的整份笔记备份为未加密的本地文件。每个笔记路径保留最近 10 份通过校验的备份。移动或重命名文件后，新路径会使用单独的历史记录。备份失败会中止写入。

**恢复备份** 会替换整份笔记，包括正文。先另存需要保留的未保存修改，选好版本再确认。若文件仍能读取但 Markdown 格式有误，关闭报错后也可尝试恢复。备份不包含链接指向的文件、软件或快捷方式，请另行备份重要资料。

## 本机数据与隐私

- `%LOCALAPPDATA%\DailyWorkEditor\` 下的 `language.txt` 保存语言选择，`practice.md` 和 `practice-en.md` 保存示例，`Backups\` 保存完整笔记副本。移除便携程序后这些数据仍会保留。
- 默认浏览器模式保存普通 HTTP 或 HTTPS 链接。选择 Edge、Chrome 或联想浏览器会在笔记旁的 `.obsidian/daily-work-links` 创建带有浏览器路径和网址的快捷方式。移除链接不会自动删除快捷方式。
- 本机文件链接含绝对路径。请只打开可信笔记，避免网络驱动器、共享目录和符号链接。同步软件可能复制保存时产生的临时文件。分享前请检查笔记、备份、快捷方式和截图。
- 应用不发送遥测。**分享试用反馈** 经确认后才会打开固定的 GitHub 表单，不会自动提交数据。提交需要 GitHub 账号，标题和回答公开可见。请使用虚构内容和 `example.org`。

## 校验与构建

可在下载目录中用 PowerShell 计算压缩包的 SHA-256，与同一版本的 `SHA256SUMS.txt` 比对。

```powershell
Get-FileHash -LiteralPath .\DailyWorkEditor-windows.zip -Algorithm SHA256
```

从源码构建时，在项目根目录运行以下命令。脚本调用系统的 .NET Framework C# 编译器，无需下载 NuGet 包。

```powershell
.\Build.ps1
.\tests\Run.ps1
.\build\DailyWorkEditor.exe
```

也可用 `.\build\DailyWorkEditor.exe ".\我的笔记.md"` 直接打开已有笔记。`.\Package.ps1` 在 `build` 中生成便携包和校验文件。

[贡献指南](https://github.com/thieuthuan716240-coder/DailyWorkEditor/blob/main/CONTRIBUTING.md) · [Windows CI](https://github.com/thieuthuan716240-coder/DailyWorkEditor/actions/workflows/windows.yml) · [MIT 许可证](LICENSE)
