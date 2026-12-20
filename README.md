# Daily Work 编辑器

把常用网站、文档和程序放在一份 Markdown 笔记里。用 Windows 窗口整理链接，在原来的笔记应用里继续写正文。

**Daily Work Editor** is a Windows Forms app for editing website, file and program links in Chinese Markdown notes. It works on local files, preserves surrounding prose and checks for external edits before saving. The interface is in Simplified Chinese.

![用示例笔记编辑网站链接](examples/editor.png)

## 试用

在 Windows 上下载并解压源代码。用带有 .NET Framework 4.8 的 Windows 和 PowerShell，在项目根目录运行以下命令。构建脚本调用系统自带的 C# 编译器，无需下载 NuGet 包。

```powershell
.\Build.ps1
Copy-Item -LiteralPath .\examples\demo.md -Destination .\build\try.md
.\build\DailyWorkEditor.exe .\build\try.md
```

试着把“文档目录”改名后按 **Ctrl+S**。用文本编辑器打开 `build/try.md`，可以看到链接文字已更新，底部的今日记录和代码块还在。双击程序可另选一份已有的 UTF-8 Markdown 笔记。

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
| 修改条目 | 双击或按 F2 |
| 移除条目 | 按 Delete，只移除链接，目标文件不变 |
| 保存 | Ctrl+S 或“保存到笔记” |
| 处理外部修改 | 先记录自己的未保存修改，再点“重新读取”核对新内容 |

- “文件”和“文档”属于同一类，保留其中一个标题。网站默认写入普通 HTTP 或 HTTPS 链接。
- 检测到未闭合的围栏代码块、前置区、注释或重复分区时会拒绝读取。保存前会检查文件内容变化。保存会替换原文件，不自动保留历史版本，请先用备份试用。
- 支持有序或无序单行列表。改动后的链接可重新编号。解析器只覆盖这种笔记结构，未实现完整的 Markdown 语法。不要在这些分区混用嵌套列表、多行链接或复杂内嵌 HTML。

## 本地数据

应用不会主动上传笔记。窗口只显示笔记文件名，条目列表仍会显示网址和路径。请仅打开可信的本地笔记。网络共享路径、网络驱动器及部分同步目录不适用。

- 默认浏览器模式直接保存网址。可选 Edge、Chrome 或联想浏览器模式会在笔记旁的 `.obsidian/daily-work-links` 下创建 Windows 快捷方式，包含网址和浏览器路径。移除链接不会自动删除快捷方式。
- 选择文档或软件会在笔记中留下绝对路径，网址查询参数也可能带有私人信息。分享前检查笔记、快捷方式和截图，避免使用会自动公开笔记的目录。
- 保存时会短暂写入同目录临时文件。外部同步软件可能观察到这些文件。频繁多人写入同一份笔记时，请先另存副本。

## 测试和反馈

运行 `.\tests\Run.ps1`。测试在构建目录内创建临时示例，不需要个人笔记或真实网站账号。测试覆盖编码、增删改、外部编辑冲突、链接解析、路径检查和新增网址的默认选择。

报告问题时请附 Windows 版本、最小虚构示例、操作步骤和预期结果。复现网址请用 `example.org`。不要附原始笔记、完整本机路径、快捷方式或带登录信息的截图。

[MIT License](LICENSE)
