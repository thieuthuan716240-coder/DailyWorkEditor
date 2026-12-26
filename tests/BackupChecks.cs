using System;
using System.IO;
using System.Linq;
using System.Text;

namespace DailyWorkEditor
{
    internal static class BackupChecks
    {
        private static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return true; }
            return false;
        }

        internal static void Run(string root, Action<bool, string> check)
        {
            string note = Path.Combine(root, "history.md");
            string history = Path.Combine(root, "history");
            const string text = "## 网站\r\n1. [A](https://example.org/)\r\n\n<!-- keep -->";
            File.WriteAllText(note, text, new UTF8Encoding(true));
            byte[] original = File.ReadAllBytes(note);
            var store = new DailyWorkStore(note, history);
            var items = store.Load();
            store.Save(items);
            check(!Directory.Exists(history), "no backup on unchanged save");

            items[0].Label = "B";
            store.Save(items);
            check(Directory.Exists(history) && Directory.GetFiles(history, "*", SearchOption.AllDirectories)
                .Any(path => File.ReadAllBytes(path).SequenceEqual(original)), "back up the exact original bytes before editing");
            var version = store.GetBackups().Single();
            check(version.CreatedUtc.Kind == DateTimeKind.Utc && version.Size == original.Length, "history has UTC timestamps and byte sizes");
            byte[] edited = File.ReadAllBytes(note);
            var escaped = new NoteBackup(Path.Combine(Path.GetDirectoryName(version.Path), "..", "..", "history.md"),
                version.CreatedUtc, version.Size);
            check(Throws<InvalidDataException>(() => store.Restore(escaped)) && File.ReadAllBytes(note).SequenceEqual(edited),
                "restore only accepts files listed for the current note");
            store.Restore(version);
            check(File.ReadAllBytes(note).SequenceEqual(original) && store.Load().Single().Label == "A",
                "restore the original BOM, line endings and other text");
            store.Restore(store.GetBackups().First());
            check(File.ReadAllBytes(note).SequenceEqual(edited), "restore creates a backup of the replaced note");

            string second = Path.Combine(root, "other", "history.md");
            Directory.CreateDirectory(Path.GetDirectoryName(second));
            File.WriteAllText(second, text);
            var other = new DailyWorkStore(second, history);
            other.Load();
            check(other.GetBackups().Count == 0 && Throws<InvalidDataException>(() => other.Restore(version))
                && File.ReadAllText(second) == text, "isolate same-named notes in different folders");

            string blocked = Path.Combine(root, "blocked");
            File.WriteAllText(blocked, "not a folder");
            var unavailable = new DailyWorkStore(second, blocked);
            var blockedItems = unavailable.Load();
            blockedItems.Clear();
            check(Throws<IOException>(() => unavailable.Save(blockedItems)) && File.ReadAllText(second) == text,
                "stop the save if the original cannot be backed up");

            File.WriteAllText(note, "external edit");
            check(Throws<IOException>(() => store.Restore(version)) && File.ReadAllText(note) == "external edit",
                "restore refuses to overwrite another editor's changes");

            byte[] damaged = { 0xff, 0xfe, 0x00 };
            File.WriteAllBytes(note, damaged);
            check(Throws<DecoderFallbackException>(() => store.Load()) && Throws<InvalidOperationException>(() => store.Save(items)),
                "a failed reload invalidates the old editable document");
            File.WriteAllBytes(note, edited);
            check(Throws<IOException>(() => store.Restore(version)) && File.ReadAllBytes(note).SequenceEqual(edited),
                "even after a failed reload, protect a newer external edit");
            File.WriteAllBytes(note, damaged);
            store.Restore(version);
            check(File.ReadAllBytes(note).SequenceEqual(original) && store.Load().Single().Label == "A",
                "recover a damaged note after parsing fails");
            var invalid = store.GetBackups().First();
            check(File.ReadAllBytes(invalid.Path).SequenceEqual(damaged) &&
                Throws<DecoderFallbackException>(() => store.Restore(invalid)) && File.ReadAllBytes(note).SequenceEqual(original),
                "preserve damaged bytes but do not restore unreadable content");

            File.WriteAllText(version.Path, text.Replace("[A]", "[Z]"), new UTF8Encoding(true));
            check(Throws<InvalidDataException>(() => store.Restore(version)) && File.ReadAllBytes(note).SequenceEqual(original),
                "reject a modified backup even when the replacement is valid Markdown");
            string unrelated = Path.Combine(Path.GetDirectoryName(version.Path), "dwe-unrelated.bak");
            File.WriteAllText(unrelated, "keep");
            string lookalike = Path.Combine(Path.GetDirectoryName(version.Path), "dwe-0000000000000000000-" + new string('0', 32) + ".bak");
            File.WriteAllText(lookalike, "keep");
            items = store.Load();
            for (int i = 0; i < 12; i++)
            {
                items[0].Label = "edit" + i;
                store.Save(items);
            }
            var reopened = new DailyWorkStore(note, history);
            var versions = reopened.GetBackups();
            check(versions.Count == 10 && File.ReadAllText(versions.First().Path).Contains("[edit10]") &&
                File.ReadAllText(versions.Last().Path).Contains("[edit1]"), "keep ten recent versions across restarts, newest first");
            check(File.Exists(lookalike) && File.ReadAllText(lookalike) == "keep" && File.ReadAllText(unrelated) == "keep",
                "retention leaves unrelated and lookalike files alone");
            check(WindowsLinks.RemoveBrowserSuffix("Docs（联想浏览器）", BrowserKind.Lenovo) == "Docs" &&
                WindowsLinks.RemoveBrowserSuffix("Docs (Lenovo Browser)", BrowserKind.Lenovo) == "Docs" &&
                WindowsLinks.RemoveBrowserSuffix("Docs (Edge)", BrowserKind.Chrome) == "Docs (Edge)",
                "read shortcut labels created in either language without stripping unrelated text");
            check(!Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories).Any(), "no leftover backup or note temporary files");
        }
    }
}
