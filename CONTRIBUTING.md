# 参与 Daily Work 编辑器

[分享试用体验](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback.yml)时，写下你做了什么、有没有完成。能重现的问题请用[问题报告](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=bug.yml)，写出最短操作步骤、实际结果和预期结果。

Issue、PR 和提交内容都公开可见。请用虚构笔记和 `example.org`，不要附个人信息、账号、本机路径、真实笔记、快捷方式、日志或截图。

## 第一次贡献可以做什么

- **改进试用说明**。按 [README](README.md) 操作，核对按钮名，补充你觉得不清楚的步骤。
- **补一个小测试**。在 [tests/Checks.cs](tests/Checks.cs) 中找到 `reject unclosed fences`。在下一行添加以下检查，验证解析器会拒绝未闭合的注释。

  ```csharp
  Check(Rejects(() => DailyWorkDocument.Parse("<!-- 未结束")), "reject unclosed comment");
  ```

## 在本地运行

准备好 Windows、.NET Framework 4.8、PowerShell 和 Git。在[项目首页](https://github.com/thieuthuan716240-coder/DailyWorkEditor)点 **Fork**，保留默认仓库名。将下方 `YOUR-USERNAME` 换成你的 GitHub 用户名，在本地磁盘的普通目录中打开 PowerShell，避开网络驱动器和符号链接。

```powershell
git clone https://github.com/YOUR-USERNAME/DailyWorkEditor.git
Set-Location -LiteralPath .\DailyWorkEditor
git switch -c test/unclosed-comment
.\Build.ps1
.\tests\Run.ps1
```

测试使用临时笔记。成功时最后一行会显示 `Checks passed` 和通过的检查数。改完代码或测试后，再运行一次 `.\tests\Run.ps1`。只改文档时，按改后的说明走一遍即可。

验证界面改动时，先重新构建，再打开[示例笔记](examples/demo.md)的副本。保存会替换当前文件，请给副本选一个未使用的文件名。

```powershell
.\Build.ps1
Copy-Item -LiteralPath .\examples\demo.md -Destination .\build\try.md
.\build\DailyWorkEditor.exe .\build\try.md
```

选中“文档目录”，按 F2 改名，点“确定”后按 Ctrl+S。用文本编辑器查看 `build/try.md`，确认链接名称已更新，“今日记录”和末尾代码块保持原样。

## 提交改动

下面以补测试为例。按实际改动选择文件和提交说明，先核对暂存的差异，避免带入私人内容或构建产物。

```powershell
git add -- tests/Checks.cs
git diff --cached
git commit -m "补充未闭合注释的解析测试"
git push -u origin test/unclosed-comment
```

从你的 Fork 发起 Pull Request，目标选原仓库的 `main`。写明改动解决了什么、怎样验证以及还有哪些情况没测。如果有关联的 Issue，附上编号即可。
