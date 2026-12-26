using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace DailyWorkEditor
{
    internal enum EntryKind { Website, File, Program }
    internal enum BrowserKind { Default, Lenovo, Edge, Chrome }

    internal sealed class DailyWorkEntry
    {
        public EntryKind Kind;
        public string Label;
        public string Target;
        public BrowserKind Browser;

        private RawLink original;
        private string originalLabel;
        private string originalTarget;
        private BrowserKind originalBrowser;

        internal int? SourceIndex { get { return original == null ? null : original.SourceIndex; } }

        public string DisplayLabel
        {
            get
            {
                if (!String.IsNullOrWhiteSpace(Label))
                    return Label.Trim();
                if (String.IsNullOrWhiteSpace(Target))
                    return "";
                if (Kind == EntryKind.Website)
                {
                    Uri uri;
                    return Uri.TryCreate(Target.Trim(), UriKind.Absolute, out uri) ? uri.Host : Target;
                }
                return Path.GetFileName(DailyWorkStore.TrimPath(Target));
            }
        }

        internal RawLink UnchangedLink
        {
            get
            {
                return original != null && original.Kind == Kind && originalLabel == Label
                    && originalTarget == Target && originalBrowser == Browser ? original : null;
            }
        }

        internal void Remember(RawLink link)
        {
            original = link;
            originalLabel = Label;
            originalTarget = Target;
            originalBrowser = Browser;
        }
    }

    internal sealed class DailyWorkStore
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly string shortcutDirectory;
        private readonly BackupHistory history;
        private DailyWorkDocument document;
        private byte[] snapshot;

        public DailyWorkStore(string notePath, string backupRoot = null)
        {
            NotePath = AbsolutePath(Path.GetFullPath(notePath));
            if (!String.Equals(Path.GetExtension(NotePath), ".md", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(Ui.T("请选择本机的 Markdown (.md) 笔记。", "Choose a local Markdown (.md) note."));
            EnsureLocal(NotePath);
            history = new BackupHistory(NotePath, backupRoot);
            shortcutDirectory = Path.Combine(Path.GetDirectoryName(NotePath), ".obsidian", "daily-work-links");
        }

        public string NotePath { get; private set; }

        public List<NoteBackup> GetBackups()
        {
            return history.List();
        }

        public void Restore(NoteBackup backup)
        {
            if (snapshot == null)
                throw new InvalidOperationException(Ui.T("无法读取当前笔记，不能恢复。", "Read the current note before restoring."));
            CheckForExternalEdit();
            byte[] bytes = history.Read(backup);
            DailyWorkDocument parsed;
            ReadDocument(bytes, out parsed);
            ReplaceNote(bytes);
            snapshot = bytes;
            document = parsed;
        }

        internal static DailyWorkStore OpenPractice(string directory, string backupRoot = null)
        {
            var store = new DailyWorkStore(Path.Combine(directory, Ui.T("practice.md", "practice-en.md")), backupRoot);
            if (File.Exists(store.NotePath)) return store;
            Directory.CreateDirectory(directory);
            string resource = Ui.T("DailyWorkEditor.demo.md", "DailyWorkEditor.demo.en.md");
            using (var sample = typeof(DailyWorkStore).Assembly.GetManifestResourceStream(resource))
            {
                if (sample == null) throw new InvalidOperationException(Ui.T("安装包缺少示例笔记。", "The sample note is missing from the app."));
                using (var destination = new FileStream(store.NotePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    sample.CopyTo(destination);
            }
            return store;
        }

        internal static DailyWorkStore CreateBlank(string path, string backupRoot = null)
        {
            var store = new DailyWorkStore(path, backupRoot);
            using (var stream = new FileStream(store.NotePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, Utf8))
                writer.Write(Ui.T("# 工作导航\r\n\r\n## 网站\r\n\r\n## 文档\r\n\r\n## 软件\r\n",
                    "# Daily Work\r\n\r\n## Websites\r\n\r\n## Documents\r\n\r\n## Programs\r\n"));
            return store;
        }

        public List<DailyWorkEntry> Load()
        {
            // A malformed note can still be backed up and restored, but must never be edited.
            document = null;
            snapshot = null;
            EnsureLocal(NotePath);
            snapshot = File.ReadAllBytes(NotePath);
            DailyWorkDocument parsed;
            var entries = ReadDocument(snapshot, out parsed);
            document = parsed;
            return entries;
        }

        private List<DailyWorkEntry> ReadDocument(byte[] bytes, out DailyWorkDocument parsed)
        {
            int offset = HasBom(bytes) ? 3 : 0;
            parsed = DailyWorkDocument.Parse(Utf8.GetString(bytes, offset, bytes.Length - offset));
            var entries = new List<DailyWorkEntry>();
            foreach (RawLink link in parsed.Links)
            {
                try
                {
                    entries.Add(ReadEntry(link));
                }
                catch (Exception error)
                {
                    if (!IsLinkError(error))
                        throw;
                    throw new InvalidDataException(String.Format(Ui.T("无法读取「{0}」。{1}", "Cannot read “{0}”. {1}"),
                        link.Label, error.Message), error);
                }
            }
            return entries;
        }

        public void Validate(DailyWorkEntry entry)
        {
            if (!String.IsNullOrWhiteSpace(entry.Label) && entry.Label.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                throw new ArgumentException(Ui.T("名称须在一行内。", "Keep the name on one line."));
            if (entry.Kind == EntryKind.Website)
            {
                WebsiteUri(entry.Target);
                if (entry.Browser != BrowserKind.Default)
                    WindowsLinks.FindBrowser(entry.Browser);
                return;
            }

            string path = AbsolutePath(entry.Target);
            EnsureLocal(path);
            if (entry.Kind == EntryKind.Program && !String.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(Ui.T("请选择扩展名为 .exe 的软件。", "Choose a program with an .exe extension."));
            if (!File.Exists(path))
                throw new FileNotFoundException(Ui.T("找不到文件，请检查绝对路径。", "File not found. Check the full path."), path);
        }

        public void Save(IEnumerable<DailyWorkEntry> entries)
        {
            if (document == null)
                throw new InvalidOperationException(Ui.T("请先成功读取笔记。", "Load the note before saving changes."));
            CheckForExternalEdit();

            var items = entries.ToList();
            foreach (DailyWorkEntry entry in items.Where(item => item.UnchangedLink == null))
                Validate(entry);

            List<RawLink> links = items.Select(entry => entry.UnchangedLink ?? CreateLink(entry)).ToList();
            string rendered = document.Render(links);
            DailyWorkDocument updated = DailyWorkDocument.Parse(rendered);
            // A deletion changes line numbers. Check the round trip before
            // writing, then reattach the fresh positions by category.
            var byKind = updated.Links.GroupBy(link => link.Kind)
                .ToDictionary(group => group.Key, group => new Queue<RawLink>(group));
            var saved = new List<RawLink>();
            foreach (var expected in links)
            {
                Queue<RawLink> queue;
                RawLink actual;
                if (!byKind.TryGetValue(expected.Kind, out queue) || queue.Count == 0 ||
                    (actual = queue.Dequeue()).Destination != expected.Destination || actual.Label != expected.Label)
                    throw RenderError();
                saved.Add(actual);
            }
            if (byKind.Values.Any(queue => queue.Count != 0)) throw RenderError();
            byte[] renderedBytes = Utf8.GetBytes(rendered);
            byte[] bytes = HasBom(snapshot)
                ? new byte[] { 0xef, 0xbb, 0xbf }.Concat(renderedBytes).ToArray()
                : renderedBytes;

            ReplaceNote(bytes);
            document = updated;
            snapshot = bytes;
            for (int i = 0; i < items.Count; i++)
                items[i].Remember(saved[i]);
        }

        private static InvalidDataException RenderError()
        {
            return new InvalidDataException(Ui.T("无法无损写入链接。请检查笔记格式。", "Cannot preserve all links. Check the note format."));
        }

        private void ReplaceNote(byte[] bytes)
        {
            if (!snapshot.SequenceEqual(bytes))
            {
                string temporary = Path.Combine(Path.GetDirectoryName(NotePath), Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    CheckForExternalEdit();
                    try { history.Save(snapshot); }
                    catch (Exception error)
                    {
                        if (!(error is IOException || error is UnauthorizedAccessException || error is InvalidDataException))
                            throw;
                        throw new IOException(Ui.T("无法创建备份，原笔记未更改。", "Could not create a backup. The note was left unchanged. ")
                            + error.Message, error);
                    }
                    CheckForExternalEdit();
                    File.Replace(temporary, NotePath, null);
                }
                finally
                {
                    if (File.Exists(temporary))
                        File.Delete(temporary);
                }
            }
        }

        public static string TrimPath(string path)
        {
            string value = (path ?? "").Trim();
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                return value.Substring(1, value.Length - 2);
            return value;
        }

        private DailyWorkEntry ReadEntry(RawLink link)
        {
            var entry = new DailyWorkEntry { Kind = link.Kind, Label = link.Label };
            if (link.Kind == EntryKind.Website && !link.Destination.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                WebsiteUri(link.Destination);
                entry.Target = link.Destination;
            }
            else
            {
                Uri uri;
                if (!Uri.TryCreate(link.Destination, UriKind.Absolute, out uri) || !uri.IsFile)
                    throw new InvalidDataException(Ui.T("应为 Windows 绝对文件路径链接。", "Use a link with an absolute Windows file path."));
                if (uri.IsUnc || !String.IsNullOrEmpty(uri.Host))
                    throw new InvalidDataException(Ui.T("不支持网络共享路径。", "Network shares are unsupported."));
                string path = AbsolutePath(uri.LocalPath);
                if (link.Kind == EntryKind.Website)
                {
                    if (!String.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(Ui.T("应为指向浏览器的 Windows 快捷方式。", "Choose a Windows shortcut to a browser."));
                    if (!String.Equals(Path.GetDirectoryName(path), shortcutDirectory, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(Ui.T("只读取笔记专属目录中的浏览器快捷方式。",
                            "Browser shortcuts must be in this note's shortcut folder."));
                    ShortcutInfo shortcut = WindowsLinks.ReadShortcut(path);
                    entry.Browser = WindowsLinks.BrowserFromExecutable(shortcut.TargetPath);
                    if (!String.Equals(shortcut.TargetPath, WindowsLinks.FindBrowser(entry.Browser), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(Ui.T("快捷方式与本机浏览器安装路径不符。",
                            "The shortcut does not point to the installed browser."));
                    entry.Target = TrimPath(shortcut.Arguments);
                    WebsiteUri(entry.Target);
                    entry.Label = WindowsLinks.RemoveBrowserSuffix(entry.Label, entry.Browser);
                }
                else
                {
                    entry.Target = path;
                }
            }
            entry.Remember(link);
            return entry;
        }

        private RawLink CreateLink(DailyWorkEntry entry)
        {
            string label = entry.DisplayLabel;
            string destination;
            if (entry.Kind == EntryKind.Website)
            {
                string url = WebsiteUri(entry.Target).AbsoluteUri;
                if (entry.Browser == BrowserKind.Default)
                {
                    destination = url.Replace("(", "%28").Replace(")", "%29");
                }
                else
                {
                    string browser = WindowsLinks.FindBrowser(entry.Browser);
                    string shortcutPath = WindowsLinks.SaveBrowserShortcut(shortcutDirectory, entry.Browser, browser, url);
                    destination = FileUri(shortcutPath);
                    label += WindowsLinks.BrowserSuffix(entry.Browser, Ui.English);
                }
            }
            else
            {
                destination = FileUri(AbsolutePath(entry.Target));
            }
            return new RawLink { Kind = entry.Kind, Label = label, Destination = destination, SourceIndex = entry.SourceIndex };
        }

        private void CheckForExternalEdit()
        {
            EnsureLocal(NotePath);
            if (!snapshot.SequenceEqual(File.ReadAllBytes(NotePath)))
                throw new IOException(Ui.T("笔记已在其他窗口中修改。请先重新读取，再继续操作。",
                    "The note has changed in another window. Reload it before continuing."));
        }

        private static bool HasBom(byte[] bytes)
        {
            return bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf;
        }

        private static bool IsLinkError(Exception error)
        {
            return error is IOException || error is ArgumentException || error is COMException || error is NotSupportedException;
        }

        private static Uri WebsiteUri(string target)
        {
            string url = (target ?? "").Trim();
            Uri uri;
            if (url.IndexOfAny(new[] { '\r', '\n', '\t', '"' }) >= 0 ||
                !Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                !String.IsNullOrEmpty(uri.UserInfo) || String.IsNullOrEmpty(uri.Host))
                throw new ArgumentException(Ui.T("请使用不带账号或密码的完整 HTTP 或 HTTPS 网址。",
                    "Enter a complete HTTP or HTTPS address without a username or password."));
            return uri;
        }

        private static string AbsolutePath(string input)
        {
            string path = TrimPath(input).Replace('/', '\\');
            bool drive = path.Length >= 3 && path[1] == ':' && path[2] == '\\' &&
                ((path[0] >= 'a' && path[0] <= 'z') || (path[0] >= 'A' && path[0] <= 'Z'));
            if (!drive || path.IndexOfAny(new[] { '\r', '\n', '\t', '"', '|', '<', '>', '*', '?' }) >= 0 ||
                path.IndexOf(':', drive ? 2 : 0) >= 0)
                throw new ArgumentException(Ui.T("请选择本机文件的绝对路径。", "Choose an absolute path to a local file."));
            return Path.GetFullPath(path);
        }

        internal static void EnsureLocal(string path)
        {
            string item = AbsolutePath(path);
            if (new DriveInfo(Path.GetPathRoot(item)).DriveType == DriveType.Network)
                throw new InvalidDataException(Ui.T("不支持网络驱动器。", "Network drives are unsupported."));
            var chain = new Stack<string>();
            for (; item != null; item = Path.GetDirectoryName(item)) chain.Push(item);
            foreach (string part in chain)
            {
                try
                {
                    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException(Ui.T("请选择不经过符号链接或重解析点的本地路径。",
                            "Choose a local path without symbolic links or reparse points."));
                }
                catch (FileNotFoundException) { break; }
                catch (DirectoryNotFoundException) { break; }
            }
        }

        private static string FileUri(string path)
        {
            return "file:///" + path.Substring(0, 3).Replace('\\', '/') +
                String.Join("/", path.Substring(3).Split('\\').Select(Uri.EscapeDataString));
        }
    }

    internal sealed class ShortcutInfo
    {
        public string TargetPath;
        public string Arguments;
    }

    internal static class WindowsLinks
    {
        private const string LenovoChinese = "联想浏览器";
        private const string LenovoEnglish = "Lenovo Browser";

        public static string BrowserName(BrowserKind browser)
        {
            switch (browser)
            {
                case BrowserKind.Lenovo: return Ui.T(LenovoChinese, LenovoEnglish);
                case BrowserKind.Edge: return "Edge";
                case BrowserKind.Chrome: return "Chrome";
                default: return Ui.T("系统默认浏览器", "Default browser");
            }
        }

        internal static string BrowserSuffix(BrowserKind browser, bool english)
        {
            string name = browser == BrowserKind.Lenovo ? (english ? LenovoEnglish : LenovoChinese) : BrowserName(browser);
            return english ? " (" + name + ")" : "（" + name + "）";
        }

        internal static string RemoveBrowserSuffix(string label, BrowserKind browser)
        {
            foreach (bool english in new[] { false, true })
            {
                string suffix = BrowserSuffix(browser, english);
                if (label.EndsWith(suffix, StringComparison.Ordinal))
                    return label.Substring(0, label.Length - suffix.Length);
            }
            return label;
        }

        private static string BrowserExecutable(BrowserKind browser)
        {
            switch (browser)
            {
                case BrowserKind.Lenovo: return "SLBrowser.exe";
                case BrowserKind.Edge: return "msedge.exe";
                case BrowserKind.Chrome: return "chrome.exe";
                default: throw new ArgumentException(Ui.T("请选择要使用的浏览器。", "Choose a browser."));
            }
        }

        public static BrowserKind BrowserFromExecutable(string targetPath)
        {
            string name = Path.GetFileName(targetPath);
            foreach (BrowserKind browser in new[] { BrowserKind.Lenovo, BrowserKind.Edge, BrowserKind.Chrome })
                if (String.Equals(name, BrowserExecutable(browser), StringComparison.OrdinalIgnoreCase))
                    return browser;
            throw new InvalidDataException(Ui.T("快捷方式使用的浏览器无法识别。", "The shortcut uses an unrecognized browser."));
        }

        public static string FindBrowser(BrowserKind browser)
        {
            string executable = BrowserExecutable(browser);
            string relativeDirectory;
            switch (browser)
            {
                case BrowserKind.Lenovo: relativeDirectory = @"Lenovo\SLBrowser"; break;
                case BrowserKind.Edge: relativeDirectory = @"Microsoft\Edge\Application"; break;
                default: relativeDirectory = @"Google\Chrome\Application"; break;
            }

            foreach (Environment.SpecialFolder folder in new[] { Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
            {
                string root = Environment.GetFolderPath(folder);
                if (String.IsNullOrEmpty(root))
                    continue;
                string candidate = Path.Combine(root, relativeDirectory, executable);
                if (File.Exists(candidate))
                    return candidate;
            }
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                foreach (string basePath in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\",
                    @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\" })
                {
                    string candidate = RegisteredPath(hive, basePath + executable);
                    if (String.Equals(Path.GetFileName(candidate), executable, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                        return candidate;
                }
            }
            throw new FileNotFoundException(String.Format(Ui.T("找不到已安装的 {0}，请选择已安装的浏览器。",
                "{0} was not found. Choose an installed browser."), BrowserName(browser)));
        }

        public static ShortcutInfo ReadShortcut(string path)
        {
            DailyWorkStore.EnsureLocal(path);
            if (!File.Exists(path))
                throw new FileNotFoundException(Ui.T("找不到浏览器快捷方式。", "Browser shortcut not found."), path);
            dynamic shell = NewShell();
            try
            {
                dynamic shortcut = shell.CreateShortcut(path);
                try
                {
                    return new ShortcutInfo { TargetPath = shortcut.TargetPath, Arguments = shortcut.Arguments };
                }
                finally { Marshal.FinalReleaseComObject((object)shortcut); }
            }
            finally { Marshal.FinalReleaseComObject((object)shell); }
        }

        public static string SaveBrowserShortcut(string directory, BrowserKind kind, string executable, string url)
        {
            DailyWorkStore.EnsureLocal(directory);
            Directory.CreateDirectory(directory);
            string arguments = '"' + url.Replace("\"", "%22") + '"';
            string fingerprint;
            using (SHA256 sha = SHA256.Create())
                fingerprint = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(executable + "\n" + arguments)))
                    .Replace("-", "").ToLowerInvariant();
            string path = Path.Combine(directory, kind.ToString().ToLowerInvariant() + "-" + fingerprint + ".lnk");
            DailyWorkStore.EnsureLocal(path);
            if (File.Exists(path))
            {
                ShortcutInfo existing = ReadShortcut(path);
                if (!String.Equals(existing.TargetPath, executable, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(existing.Arguments, arguments, StringComparison.Ordinal))
                    throw new IOException(Ui.T("已存在的浏览器快捷方式已被修改。", "The existing browser shortcut has changed."));
                return path;
            }

            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                dynamic shell = NewShell();
                try
                {
                    dynamic shortcut = shell.CreateShortcut(temporary);
                    try
                    {
                        shortcut.TargetPath = executable;
                        shortcut.Arguments = arguments;
                        shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
                        shortcut.Save();
                    }
                    finally { Marshal.FinalReleaseComObject((object)shortcut); }
                }
                finally { Marshal.FinalReleaseComObject((object)shell); }

                ShortcutInfo saved = ReadShortcut(temporary);
                if (!String.Equals(saved.TargetPath, executable, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(saved.Arguments, arguments, StringComparison.Ordinal))
                    throw new IOException(Ui.T("浏览器快捷方式保存失败，请检查网址长度。",
                        "Cannot save the browser shortcut. Check the length of the web address."));
                File.Move(temporary, path);
                return path;
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        private static object NewShell()
        {
            return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        }

        private static string RegisteredPath(RegistryKey hive, string path)
        {
            try
            {
                using (RegistryKey key = hive.OpenSubKey(path))
                    return key == null ? "" : DailyWorkStore.TrimPath(key.GetValue("") as string);
            }
            catch (UnauthorizedAccessException) { return ""; }
            catch (System.Security.SecurityException) { return ""; }
        }
    }
}
