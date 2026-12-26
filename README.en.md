# Daily Work Editor

[简体中文](README.md) · English

Organize websites, local files and apps in a Markdown note on Windows. Edit links, check for missing targets and review duplicates while keeping the surrounding prose in your usual notes app.

[Download the Windows ZIP](https://github.com/thieuthuan716240-coder/DailyWorkEditor/releases/latest/download/DailyWorkEditor-windows.zip) · [Releases and checksums](https://github.com/thieuthuan716240-coder/DailyWorkEditor/releases/latest) · [Feedback](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback-en.yml) · [Report a bug](https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=bug-en.yml)

![Editing website links in the English sample note](examples/editor.en.png)

## Get started

1. On Windows with .NET Framework 4.8, extract the ZIP and run `DailyWorkEditor.exe`. The executable is unsigned, so Windows may show an unknown publisher warning. You can verify the download using the checksum instructions below.
2. The app starts in Chinese on Chinese-language systems and English otherwise. Use **English** or **中文** in the upper right of either window to switch. The app remembers your choice and keeps your edits and search in place.
3. Select **Try the sample note**. Press Ctrl+F, search for `docs` and double-click **Documentation**. Change its name to **Handbook**, click **OK** and press Ctrl+S. Press Esc to clear the filter.
4. Reopen the sample to check that the new name and the other links are still there. To undo the edit, click **Restore backup**, pick the version from before the rename by its local timestamp, click **Restore selected…** and confirm.

Each language has its own saved sample. To start fresh, copy the [English sample](examples/demo.en.md) or [Chinese sample](examples/demo.md) and select the copy with **Open a note**.

## Edit your own note

Choose **Create a note** to start with three sections. For an existing local UTF-8 `.md` file, make a separate backup first. Use level-two headings and put one link on each list line.

```markdown
## Websites

1. [Project home](https://example.org/)

## Documents

## Programs
```

| Task | How |
| --- | --- |
| Add a link | Select **Websites**, **Files** or **Apps** and click **Add**. Choose a browser for a website or browse to a file or an `.exe` app. |
| Find a link | Press Ctrl+F to search names, URLs and paths. Tabs show the match count. Press Esc to clear the filter. |
| Edit or remove | Double-click or press F2 to edit. Delete removes the link and leaves the target file in place. |
| Save | Ctrl+S or **Save to note** saves all changes, including edits hidden by the filter. |
| Resolve an external edit | Save and restore stop if the file has changed elsewhere. Record your pending edits before clicking **Reload**. |

Use each section once. **Files** also works as a heading for documents. The app recognizes `网站`, `文件` or `文档`, and `软件` for the same three categories. Switching the interface language keeps the original headings.

The editor handles ordered and unordered lists with single-line links. It may renumber edited links. Avoid nested lists, multiline links and complex HTML. Duplicate sections, unclosed code fences, front matter or comments prevent loading.

## Check links and review duplicates

Both tools cover **all managed links in the note**, including unsaved changes and entries hidden by search.

- **Check links** checks local files and apps by default. It reads file attributes without opening documents or running apps. Results never remove links automatically.
- To check websites, tick **Online** only for trusted public links, click **Check selected sites…** and confirm. The app then looks up eligible domains and sends HTTP `HEAD` requests. Your IP address, domain and requested path may be logged. The checker skips URLs with queries or fragments and does not follow redirects. Paths can contain private details. Review timeouts, redirects and denied requests manually.
- **Clean up duplicates** groups links by target. Websites with different browsers, paths, queries or fragments stay separate. Files and apps are compared within their own category by full path, ignoring case. Use the original line numbers to identify entries, check the ones to remove, keep at least one per group and click **Remove selected**. Review the result before pressing Ctrl+S to write it to disk.

## Backups and recovery

When a save or restore would change the file, the editor first creates an unencrypted local copy of the entire note on disk. It keeps the latest 10 verified backups per note path. Moving or renaming a note starts a separate history. If a backup fails, the editor stops before replacing the note.

**Restore backup** replaces the entire note, including prose. Copy any unsaved edits you need elsewhere before choosing a version and confirming. If the editor can read the file but cannot parse its Markdown, dismiss the error and try restoring a backup. Backups contain the note only. Keep separate copies of important files, apps and shortcuts.

## Local data and privacy

- Under `%LOCALAPPDATA%\DailyWorkEditor\`, `language.txt` stores your language preference, `practice-en.md` and `practice.md` hold sample notes, and `Backups\` contains full copies of notes. These files remain after you remove the portable app.
- The default browser option writes ordinary HTTP or HTTPS links. Choosing Edge, Chrome or Lenovo Browser creates shortcuts in `.obsidian/daily-work-links` beside the note. Shortcuts contain browser paths and URLs and remain after link removal.
- Local file links include absolute paths. Only open trusted notes. Avoid network drives, shared folders and symbolic links. Sync software may copy temporary files during saves. Review notes, backups, shortcuts and screenshots before sharing.
- The app sends no telemetry. **Share feedback** opens a fixed GitHub form after confirmation. Nothing is submitted automatically. Posting requires a GitHub account and makes the title and answers public. Use fictional examples and `example.org`.

## Verify or build

In the download folder, run this PowerShell command and compare the result with `SHA256SUMS.txt` from the same release.

```powershell
Get-FileHash -LiteralPath .\DailyWorkEditor-windows.zip -Algorithm SHA256
```

To build from source, run these commands in the project root. The scripts use the system .NET Framework C# compiler without downloading NuGet packages.

```powershell
.\Build.ps1
.\tests\Run.ps1
.\build\DailyWorkEditor.exe
```

Open an existing note directly with `.\build\DailyWorkEditor.exe ".\My note.md"`. Run `.\Package.ps1` to produce a portable ZIP and checksum in `build`.

[Contributing (Chinese)](https://github.com/thieuthuan716240-coder/DailyWorkEditor/blob/main/CONTRIBUTING.md) · [Windows CI](https://github.com/thieuthuan716240-coder/DailyWorkEditor/actions/workflows/windows.yml) · [MIT License](LICENSE)
