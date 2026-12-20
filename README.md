# Daily Work 编辑器

把常用网站、文档和程序放在一份 Markdown 笔记里。用 Windows 窗口整理链接，在原来的笔记应用里继续写正文。

**Daily Work Editor** is a Windows Forms app for editing website, file and program links in Chinese Markdown notes. It works on local files, preserves surrounding prose and checks for external edits before saving. The interface is in Simplified Chinese.

[下载 Windows 便携包](https://github.com/thieuthuan716240-coder/DailyWorkEditor/releases/latest/download/DailyWorkEditor-windows.zip) · [版本与校验值](https://github.com/thieuthuan716240-coder/DailyWorkEditor/releases/latest) · [试用反馈](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback.yml) · [报告问题](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=bug.yml) · [参与贡献](https://github.com/thieuthuan716240-coder/DailyWorkEditor/blob/main/CONTRIBUTING.md)

![使用示例笔记整理网站链接](examples/editor.png)

## 用示例试一次

1. 在装有 .NET Framework 4.8 的 Windows 上解压便携包，双击 `DailyWorkEditor.exe`，选择 **试用示例笔记**。
2. 按 Ctrl+F，输入 `docs`，双击“文档目录”，改成“常用手册”并确定。按 Ctrl+S 保存。
3. 退出后重新打开示例，按 Esc 清除搜索。核对新名称是否保留、其他链接是否还在。

遇到困难，或想说说实际用途？点击窗口右上角的 **分享试用反馈**，再确认是否打开 GitHub 表单。写下尝试的操作和完成情况即可。提交需要 GitHub 账号，内容公开。程序不会自动提交任何信息。

便携包未签名，Windows 可能提示未知发布者。请从本仓库的 Releases 下载，在下载目录用下列命令计算 SHA-256，与同一版本的 `SHA256SUMS.txt` 比对。有疑问时可自行编译。

```powershell
Get-FileHash -LiteralPath .\DailyWorkEditor-windows.zip -Algorithm SHA256
```

## 从源码构建

在项目根目录用 PowerShell 运行以下命令。构建脚本调用系统的 .NET Framework C# 编译器，无需下载 NuGet 包。

```powershell
.\Build.ps1
.\tests\Run.ps1
.\build\DailyWorkEditor.exe
```

运行 `.\Package.ps1` 可在 `build` 目录生成 Windows 便携包和校验文件。也可以给程序传入已有 UTF-8 笔记的路径，例如 `.\build\DailyWorkEditor.exe ".\我的笔记.md"`。

## 支持的笔记格式

受管理的链接独占一行，放在下列中文二级标题下。文件和软件可在窗口中浏览选择，程序会将本机路径写成文件链接。

```markdown
## 网站

1. [示例项目](https://example.org/)

## 文档

## 软件
```

| 操作 | 方法 |
| --- | --- |
| 从空白开始 | 启动时选择“新建笔记”，在未使用的文件名下创建三个分区 |
| 搜索 | Ctrl+F 输入名称、网址或路径。各页签显示匹配数，Esc 清除筛选 |
| 修改条目 | 双击或按 F2 |
| 移除条目 | 按 Delete，只移除链接，目标文件不变 |
| 保存 | Ctrl+S 或“保存到笔记” |
| 处理外部修改 | 先记录自己的未保存修改，再点“重新读取”核对新内容 |

- “文件”和“文档”属于同一类，保留其中一个标题。网站默认写入普通 HTTP 或 HTTPS 链接。
- 检测到未闭合的围栏代码块、前置区、注释或重复分区时会拒绝读取。保存前会检查文件内容变化。保存会替换原文件，不自动保留历史版本，请先用备份试用。
- 支持有序或无序单行列表。改动后的链接可重新编号。解析器只覆盖这种笔记结构，未实现完整的 Markdown 语法。不要在这些分区混用嵌套列表、多行链接或复杂内嵌 HTML。

## 本地数据

应用不发送遥测数据。反馈按钮只会在你确认后打开固定网页，不附带笔记、搜索词或系统信息。窗口标题只显示文件名，条目列表仍会显示网址和路径。请仅打开可信的本地笔记。网络共享路径、网络驱动器及部分同步目录不适用。

- 首次试用会在本机创建 `%LOCALAPPDATA%\DailyWorkEditor\practice.md`。以后选择示例会继续编辑这个文件。若想恢复初始示例，先关闭程序，再把这份文件改名备份。
- 默认浏览器模式直接保存网址。可选 Edge、Chrome 或联想浏览器模式会在笔记旁的 `.obsidian/daily-work-links` 下创建 Windows 快捷方式，包含网址和浏览器路径。移除链接不会自动删除快捷方式。
- 选择文档或软件会在笔记中留下绝对路径，网址查询参数也可能带有私人信息。分享前检查笔记、快捷方式和截图，避免使用会自动公开笔记的目录。
- 保存时会短暂写入同目录临时文件。外部同步软件可能观察到这些文件。频繁多人写入同一份笔记时，请先另存副本。

## 参与项目

[贡献指南](https://github.com/thieuthuan716240-coder/DailyWorkEditor/blob/main/CONTRIBUTING.md)里有一个可以直接运行的解析器测试示例。也欢迎核对试用说明、补充虚构的 Markdown 边界用例，或根据实际体验提出改进。提交 PR 后可在 [Windows CI](https://github.com/thieuthuan716240-coder/DailyWorkEditor/actions/workflows/windows.yml) 查看构建、测试和打包结果。

报告问题时请附 Windows 版本、最小虚构示例、操作步骤和预期结果。复现网址请用 `example.org`。不要附原始笔记、完整本机路径、快捷方式或带登录信息的截图。

[MIT License](LICENSE)
