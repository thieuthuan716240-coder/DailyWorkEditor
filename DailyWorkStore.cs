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
        private DailyWorkDocument document;
        private byte[] snapshot;

        public DailyWorkStore(string notePath)
        {
            NotePath = AbsolutePath(Path.GetFullPath(notePath));
            if (!String.Equals(Path.GetExtension(NotePath), ".md", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请选择本机的 Markdown (.md) 笔记。");
            EnsureLocal(NotePath);
            shortcutDirectory = Path.Combine(Path.GetDirectoryName(NotePath), ".obsidian", "daily-work-links");
        }

        public string NotePath { get; private set; }

        internal static DailyWorkStore OpenPractice(string directory)
        {
            var store = new DailyWorkStore(Path.Combine(directory, "practice.md"));
            if (File.Exists(store.NotePath)) return store;
            Directory.CreateDirectory(directory);
            using (var sample = typeof(DailyWorkStore).Assembly.GetManifestResourceStream("DailyWorkEditor.demo.md"))
            {
                if (sample == null) throw new InvalidOperationException("安装包缺少示例笔记。");
                using (var destination = new FileStream(store.NotePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    sample.CopyTo(destination);
            }
            return store;
        }

        internal static DailyWorkStore CreateBlank(string path)
        {
            var store = new DailyWorkStore(path);
            using (var stream = new FileStream(store.NotePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, Utf8))
                writer.Write("# 工作导航\r\n\r\n## 网站\r\n\r\n## 文档\r\n\r\n## 软件\r\n");
            return store;
        }

        public List<DailyWorkEntry> Load()
        {
            EnsureLocal(NotePath);
            byte[] bytes = File.ReadAllBytes(NotePath);
            int offset = HasBom(bytes) ? 3 : 0;
            DailyWorkDocument parsed = DailyWorkDocument.Parse(Utf8.GetString(bytes, offset, bytes.Length - offset));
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
                    throw new InvalidDataException("无法读取「" + link.Label + "」。" + error.Message, error);
                }
            }
            document = parsed;
            snapshot = bytes;
            return entries;
        }

        public void Validate(DailyWorkEntry entry)
        {
            if (!String.IsNullOrWhiteSpace(entry.Label) && entry.Label.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                throw new ArgumentException("名称须在一行内。");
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
                throw new ArgumentException("请选择扩展名为 .exe 的软件。");
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到文件，请检查绝对路径。", path);
        }

        public void Save(IEnumerable<DailyWorkEntry> entries)
        {
            if (document == null)
                throw new InvalidOperationException("请先成功读取笔记。");
            CheckForExternalEdit();

            var items = entries.ToList();
            foreach (DailyWorkEntry entry in items.Where(item => item.UnchangedLink == null))
                Validate(entry);

            List<RawLink> links = items.Select(entry => entry.UnchangedLink ?? CreateLink(entry)).ToList();
            string rendered = document.Render(links);
            DailyWorkDocument updated = DailyWorkDocument.Parse(rendered);
            byte[] renderedBytes = Utf8.GetBytes(rendered);
            byte[] bytes = HasBom(snapshot)
                ? new byte[] { 0xef, 0xbb, 0xbf }.Concat(renderedBytes).ToArray()
                : renderedBytes;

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
                    File.Replace(temporary, NotePath, null);
                }
                finally
                {
                    if (File.Exists(temporary))
                        File.Delete(temporary);
                }
            }
            document = updated;
            snapshot = bytes;
            for (int i = 0; i < items.Count; i++)
                items[i].Remember(links[i]);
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
                    throw new InvalidDataException("应为 Windows 绝对文件路径链接。");
                if (uri.IsUnc || !String.IsNullOrEmpty(uri.Host))
                    throw new InvalidDataException("不支持网络共享路径。");
                string path = AbsolutePath(uri.LocalPath);
                if (link.Kind == EntryKind.Website)
                {
                    if (!String.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("应为指向浏览器的 Windows 快捷方式。");
                    if (!String.Equals(Path.GetDirectoryName(path), shortcutDirectory, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("只读取笔记专属目录中的浏览器快捷方式。");
                    ShortcutInfo shortcut = WindowsLinks.ReadShortcut(path);
                    entry.Browser = WindowsLinks.BrowserFromExecutable(shortcut.TargetPath);
                    if (!String.Equals(shortcut.TargetPath, WindowsLinks.FindBrowser(entry.Browser), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("快捷方式与本机浏览器安装路径不符。");
                    entry.Target = TrimPath(shortcut.Arguments);
                    WebsiteUri(entry.Target);
                    string browserSuffix = "（" + WindowsLinks.BrowserName(entry.Browser) + "）";
                    if (entry.Label.EndsWith(browserSuffix, StringComparison.Ordinal))
                        entry.Label = entry.Label.Substring(0, entry.Label.Length - browserSuffix.Length);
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
                    label += "（" + WindowsLinks.BrowserName(entry.Browser) + "）";
                }
            }
            else
            {
                destination = FileUri(AbsolutePath(entry.Target));
            }
            return new RawLink { Kind = entry.Kind, Label = label, Destination = destination };
        }

        private void CheckForExternalEdit()
        {
            EnsureLocal(NotePath);
            if (!snapshot.SequenceEqual(File.ReadAllBytes(NotePath)))
                throw new IOException("笔记已在其他窗口中修改。请先重新读取，再保存修改。");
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
                throw new ArgumentException("请使用不带账号或密码的完整 HTTP 或 HTTPS 网址。");
            return uri;
        }

        private static string AbsolutePath(string input)
        {
            string path = TrimPath(input).Replace('/', '\\');
            bool drive = path.Length >= 3 && path[1] == ':' && path[2] == '\\' &&
                ((path[0] >= 'a' && path[0] <= 'z') || (path[0] >= 'A' && path[0] <= 'Z'));
            if (!drive || path.IndexOfAny(new[] { '\r', '\n', '\t', '"', '|', '<', '>', '*', '?' }) >= 0 ||
                path.IndexOf(':', drive ? 2 : 0) >= 0)
                throw new ArgumentException("请选择本机文件的绝对路径。");
            return Path.GetFullPath(path);
        }

        internal static void EnsureLocal(string path)
        {
            string item = AbsolutePath(path);
            if (new DriveInfo(Path.GetPathRoot(item)).DriveType == DriveType.Network)
                throw new InvalidDataException("不支持网络驱动器。");
            var chain = new Stack<string>();
            for (; item != null; item = Path.GetDirectoryName(item)) chain.Push(item);
            foreach (string part in chain)
            {
                try
                {
                    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("请选择不经过符号链接或重解析点的本地路径。");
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
        public static string BrowserName(BrowserKind browser)
        {
            switch (browser)
            {
                case BrowserKind.Lenovo: return "联想浏览器";
                case BrowserKind.Edge: return "Edge";
                case BrowserKind.Chrome: return "Chrome";
                default: return "系统默认浏览器";
            }
        }

        private static string BrowserExecutable(BrowserKind browser)
        {
            switch (browser)
            {
                case BrowserKind.Lenovo: return "SLBrowser.exe";
                case BrowserKind.Edge: return "msedge.exe";
                case BrowserKind.Chrome: return "chrome.exe";
                default: throw new ArgumentException("请选择要使用的浏览器。");
            }
        }

        public static BrowserKind BrowserFromExecutable(string targetPath)
        {
            string name = Path.GetFileName(targetPath);
            foreach (BrowserKind browser in new[] { BrowserKind.Lenovo, BrowserKind.Edge, BrowserKind.Chrome })
                if (String.Equals(name, BrowserExecutable(browser), StringComparison.OrdinalIgnoreCase))
                    return browser;
            throw new InvalidDataException("快捷方式使用的浏览器无法识别。");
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
            throw new FileNotFoundException("找不到已安装的 " + BrowserName(browser) + "，请选择已安装的浏览器。");
        }

        public static ShortcutInfo ReadShortcut(string path)
        {
            DailyWorkStore.EnsureLocal(path);
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到浏览器快捷方式。", path);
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
                    throw new IOException("已存在的浏览器快捷方式已被修改。");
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
                    throw new IOException("浏览器快捷方式保存失败，请检查网址长度。");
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
