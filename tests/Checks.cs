using System;
using System.IO;
using System.Linq;
using System.Text;
using DailyWorkEditor;

internal static class EditorChecks
{
    private static int count;
    private static void Check(bool result, string test)
    {
        if (!result) throw new Exception(test);
        count++;
        Console.WriteLine("PASS " + test);
    }
    private static bool Rejects(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return true; }
        catch (InvalidDataException) { return true; }
        catch (FormatException) { return true; }
        return false;
    }

    [STAThread]
    public static int Main()
    {
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "temp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Ui.UseSettingsFolder(root);
            Ui.English = false;
            string backups = Path.Combine(root, "backups");
            string note = Path.Combine(root, "example.md");
            const string intro = "---\r\ntitle: example\r\n---\r\n## 网站\r\n";
            const string tail = "\r\n~~~\r\n- [Code](test)\r\n~~~\r\n<!-- note -->\r\n## Notes\r\nKeep me";
            const string original = intro + "1. [A](https://example.org/)" + tail;
            File.WriteAllText(note, original, new UTF8Encoding(true));
            var store = new DailyWorkStore(note, backups);
            var items = store.Load();
            Check(items.Count == 1 && items[0].Label == "A", "skip metadata, fences and prose");
            var before = File.ReadAllBytes(note);
            store.Save(items);
            Check(File.ReadAllBytes(note).SequenceEqual(before), "byte-exact no-op");
            items[0].Label = "Edited";
            store.Save(items);
            Check(File.ReadAllText(note) == original.Replace("[A]", "[Edited]"), "edit without modifying adjacent text");
            Check(File.ReadAllBytes(note).Take(3).SequenceEqual(new byte[] { 239, 187, 191 }), "preserve UTF-8 BOM");
            File.WriteAllText(note, "external change");
            bool stopped = false;
            try { store.Save(items); } catch (IOException) { stopped = true; }
            Check(stopped && File.ReadAllText(note) == "external change", "refuse stale overwrite");
            Check(!Directory.Exists(Path.Combine(root, ".obsidian")), "default links need no side directory");
            Check(Rejects(() => store.Validate(new DailyWorkEntry
            {
                Kind = EntryKind.Website, Target = "https://user@example.org/"
            })), "reject user info in a URL");
            Check(Rejects(() => store.Validate(new DailyWorkEntry
            {
                Kind = EntryKind.Website, Target = "javascript:demo"
            })), "reject unsupported web schemes");
            File.WriteAllText(note, "## 网站\n- [A](https://example.org/a)[B](https://example.org/b)");
            Check(store.Load().Count == 0, "do not merge adjacent links");
            Check(Rejects(() => DailyWorkDocument.Parse("## 文件\n## 文档")), "reject duplicate sections");
            Check(Rejects(() => DailyWorkDocument.Parse("~~~\nunclosed")), "reject unclosed fences");
            Check(Rejects(() => new DailyWorkStore(Path.Combine(root, "demo.txt"), backups)), "restrict note file type");
            string foreignShortcut = Path.Combine(root, "other.lnk");
            File.WriteAllText(note, "## 网站\n- [X](" + new Uri(foreignShortcut).AbsoluteUri + ")");
            Check(Rejects(() => store.Load()), "reject a shortcut outside the managed folder before opening it");
            File.WriteAllText(note, "## 网站\n- [X](file://example.invalid/share/other.lnk)");
            Check(Rejects(() => store.Load()), "reject UNC before opening a shortcut");
            string sampleFile = Path.Combine(root, "sample 中文 #1.txt");
            File.WriteAllText(sampleFile, "sample");
            File.WriteAllText(note, "Notes\n", new UTF8Encoding(false));
            items = store.Load();
            items.Add(new DailyWorkEntry { Kind = EntryKind.File, Label = "Demo [a]", Target = sampleFile });
            items.Add(new DailyWorkEntry { Kind = EntryKind.Program, Label = "Sample", Target = typeof(EditorChecks).Assembly.Location });
            items.Add(new DailyWorkEntry { Kind = EntryKind.Website, Target = "https://example.org/guide" });
            store.Save(items);
            var restored = store.Load();
            Check(restored.Single(x => x.Kind == EntryKind.File).Target == sampleFile, "round trip Unicode, spaces and hash in file paths");
            Check(restored.Single(x => x.Kind == EntryKind.Program).Target == typeof(EditorChecks).Assembly.Location, "round trip program without launching");
            Check(restored.Single(x => x.Kind == EntryKind.Website).Browser == BrowserKind.Default, "ordinary website is portable");
            Check(File.ReadAllBytes(note)[0] == 78, "preserve UTF-8 without BOM");
            restored.Clear();
            store.Save(restored);
            Check(store.Load().Count == 0 && File.ReadAllText(note).StartsWith("Notes\n"), "remove managed entries only");
            Check(Directory.GetFiles(root, "*.tmp").Length == 0, "no temporary note left");
            using (var form = new EditorForm(store))
            {
                File.WriteAllText(note, "## 网站\n1. [工作台](https://example.org/tools)\n2. [记录](https://example.org/report)\n");
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var tabs = (System.Windows.Forms.TabControl)typeof(EditorForm).GetField("tabs", flags).GetValue(form);
                // An offscreen form does not select a tab until a handle exists.
                tabs.SelectedIndex = 0;
                typeof(EditorForm).GetMethod("ReloadEntries", flags).Invoke(form, null);
                var search = form.Controls.Find("entrySearch", true).FirstOrDefault() as System.Windows.Forms.TextBox;
                Check(search != null, "search available on the editor");
                var grid = (System.Windows.Forms.DataGridView)form.Controls.Find("WebsiteGrid", true).Single();
                search.Text = " 工作 ";
                Check(grid.Rows.Count == 1 && (string)grid.Rows[0].Cells[0].Value == "工作台", "search trimmed Chinese label");
                search.Text = "REPORT";
                Check(grid.Rows.Count == 1 && (string)grid.Rows[0].Cells[0].Value == "记录", "match URL case-insensitively");
                typeof(EditorForm).GetMethod("RemoveEntry", flags).Invoke(form, null);
                Check(grid.Rows.Count == 0, "deleting a search result updates the filtered list");
                var language = form.Controls.Find("language", true).Single();
                var click = typeof(System.Windows.Forms.Button).GetMethod("OnClick", flags);
                click.Invoke(language, new object[] { EventArgs.Empty });
                Check(Ui.English && search.Text == "REPORT" && grid.Rows.Count == 0 &&
                    grid.Columns[0].HeaderText == "Name", "switch language without losing a pending edit or filter");
                Check(form.Controls.Find("checkLinks", true).Single().Text == "Check links" &&
                    form.Controls.Find("cleanDuplicates", true).Single().Enabled &&
                    form.Controls.Find("restoreBackup", true).Single().Enabled, "tools enabled on a loaded note");
                click.Invoke(language, new object[] { EventArgs.Empty });
                typeof(EditorForm).GetMethod("SaveEntries", flags).Invoke(form, null);
                search.Clear();
                Check(grid.Rows.Count == 1 && store.Load().Single().Label == "工作台", "saving a filtered edit preserves hidden links");
                var entryDialog = typeof(EditorForm).GetNestedType("EntryDialog", System.Reflection.BindingFlags.NonPublic);
                using (var dialog = (System.Windows.Forms.Form)Activator.CreateInstance(entryDialog, store, EntryKind.Website, null))
                {
                    var combo = (System.Windows.Forms.ComboBox)entryDialog.GetField("browser",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(dialog);
                    Check(combo.SelectedItem != null && (BrowserKind)combo.SelectedItem == BrowserKind.Default,
                        "new website form defaults to system browser");
                }
            }
            Check(typeof(EditorForm).Assembly.GetManifestResourceNames().Contains("DailyWorkEditor.demo.md"),
                "demo is embedded even when only the executable is present");
            var practice = DailyWorkStore.OpenPractice(root, backups);
            var examples = practice.Load();
            Check(examples.Count > 0 && examples.All(x => x.Target.StartsWith("https://example.org/")),
                "first run creates a working example without real addresses");
            examples[0].Label = "My edited example";
            practice.Save(examples);
            Check(DailyWorkStore.OpenPractice(root, backups).Load()[0].Label == "My edited example",
                "returning to practice keeps earlier edits");
            var blank = DailyWorkStore.CreateBlank(Path.Combine(root, "blank.md"), backups);
            Check(blank.Load().Count == 0 && File.ReadAllText(blank.NotePath).Contains("## 软件"), "create an empty structured note");
            bool protectedNote = false;
            try { DailyWorkStore.CreateBlank(practice.NotePath, backups); } catch (IOException) { protectedNote = true; }
            Check(protectedNote && practice.Load()[0].Label == "My edited example", "new note refuses to replace a file");
            using (var editor = new EditorForm(practice))
            {
                var feedback = editor.Controls.Find("feedback", true).SingleOrDefault() as System.Windows.Forms.LinkLabel;
                Check(feedback != null, "editor exposes a feedback link");
                Check((string)feedback.Links[0].LinkData ==
                    "https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback.yml",
                    "feedback target is fixed, with no note or machine data");
            }
            Ui.English = true;
            var english = DailyWorkStore.OpenPractice(root, backups);
            var links = english.Load();
            Check(english.NotePath != practice.NotePath && links.Count > 0 && links.All(x => x.Target.StartsWith("https://example.org/")),
                "independent English practice note with sample links");
            using (var editor = new EditorForm(english))
            {
                var feedback = (System.Windows.Forms.LinkLabel)editor.Controls.Find("feedback", true).Single();
                Check((string)feedback.Links[0].LinkData ==
                    "https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback-en.yml",
                    "English feedback sends no note details");
            }
            var example = DailyWorkStore.CreateBlank(Path.Combine(root, "english.md"), backups);
            Check(example.Load().Count == 0 && File.ReadAllText(example.NotePath).Contains("## Programs"), "English blank note");
            var pair = new[] {links[0], new DailyWorkEntry { Kind = EntryKind.Website, Target = links[0].Target, Label = "Copy" }};
            using (var review = EditorTools.NewDuplicateReview(DuplicateLinks.Find(pair)))
            {
                Check(review.Grid.Rows.Count == 2 && !Convert.ToBoolean(review.Grid.Rows[0].Cells[0].Value),
                    "preview keeps originals unchecked");
                review.Grid.Rows[0].Cells[0].Value = true;
                Check(review.Apply.Enabled, "one selected duplicate can be removed");
                review.Grid.Rows[1].Cells[0].Value = true;
                Check(!review.Apply.Enabled, "disable removal when all copies are selected");
            }
            using (var review = EditorTools.NewLinkReview(new[] { links[0], new DailyWorkEntry { Kind = EntryKind.File, Target = sampleFile } }))
            {
                Check(!Convert.ToBoolean(review.Grid.Rows[0].Cells[0].Value) && review.Grid.Rows[1].Cells[0].ReadOnly,
                    "no website preselected and files are never selectable for online checks");
                bool error = false;
                review.Grid.DataError += delegate { error = true; };
                Check(review.Grid.Rows[1].Cells[0].FormattedValue is string && !error,
                    "local-only cell renders as text in the online checkbox column");
                review.Grid.Rows[0].Cells[0].Value = true;
                Check(review.Apply.Enabled && review.CheckedRows().Single().Tag == links[0], "only the selected website is checked");
            }
            using (var review = EditorTools.NewRestoreReview(practice.GetBackups()))
                Check(review.Grid.Rows.Count == 1 && review.Grid.Rows[0].Tag is NoteBackup, "restore lists saved versions");
            Ui.English = false;
            EditorToolChecks.Run(root, Check);
            BackupChecks.Run(root, Check);
            System.Threading.Tasks.Task.Run(() => LinkChecks.Run(root, Check)).GetAwaiter().GetResult();
            Console.WriteLine("Checks passed: " + count);
            return 0;
        }
        catch (Exception ex)
        {
            Exception reason = ex.GetBaseException();
            Console.Error.WriteLine("FAILED at check " + (count + 1) + " (" + reason.GetType().Name + ")");
            Console.Error.WriteLine(reason.StackTrace);
            return 1;
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
