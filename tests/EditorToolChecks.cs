using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DailyWorkEditor
{
    internal static class EditorToolChecks
    {
        internal static void Run(string root, Action<bool, string> check)
        {
            Ui.UseSettingsFolder(root);
            Ui.English = false;
            const string en = "## Websites\n- [Home](https://example.org/)\n## Files\n## Programs\n";
            var doc = DailyWorkDocument.Parse(en);
            check(doc.Links.Count == 1 && doc.Links[0].Kind == EntryKind.Website, "English link sections");
            check(doc.Render(doc.Links) == en, "leave existing English headings unchanged");
            bool rejected = false;
            try { DailyWorkDocument.Parse("## 文件\n## Documents"); }
            catch (FormatException) { rejected = true; }
            check(rejected, "reject mixed aliases for the same section");
            var files = new RawLink { Kind = EntryKind.File, Label = "Doc", Destination = "readme.md" };
            check(DailyWorkDocument.Parse("## Websites").Render(new[] { files }).Contains("## Documents"),
                "new sections follow existing English note headings");
            Ui.English = true;
            Ui.UseSettingsFolder(root);
            check(Ui.English && Ui.T("中文", "English") == "English", "language preference survives restart");
            check(DailyWorkDocument.Parse("## 网站").Render(new[] { files }).Contains("## 文档"),
                "new sections follow existing Chinese note headings");
            Ui.English = false;
            const string intro = "## Websites\n- [A](a)\n";
            var split = DailyWorkDocument.Parse(intro + "- [A](a)\n\nKeep this paragraph\n- [B](b)\n");
            check(split.Render(new[] { split.Links[0], split.Links[2] }) == intro + "\nKeep this paragraph\n- [B](b)\n",
                "removing a duplicate keeps later links beneath their original prose");
            const string repeated = "- [A](https://example.org/)\n";
            string note = Path.Combine(root, "duplicates.md");
            const string top = "## Websites\nFirst\n";
            const string prose = "Second\n";
            File.WriteAllText(note, top + repeated + prose + repeated);
            var store = new DailyWorkStore(note, Path.Combine(root, "copies"));
            var loaded = store.Load();
            using (var review = EditorTools.NewDuplicateReview(DuplicateLinks.Find(loaded)))
                check((string)review.Grid.Rows[0].Cells[2].Value == "3" && (string)review.Grid.Rows[1].Cells[2].Value == "5",
                    "identify identical links by original Markdown line number");
            DuplicateLinks.Remove(loaded, DuplicateLinks.Find(loaded), new[] {loaded.First()});
            store.Save(loaded);
            check(File.ReadAllText(note) == top + prose + repeated,
                "removing the first identical link keeps the second in its own paragraph");
            loaded[0].Label = "Renamed";
            loaded.Add(new DailyWorkEntry { Kind = EntryKind.Website, Target = "https://example.org/", Label = "Copy" });
            store.Save(loaded);
            loaded[1].Label = "Survivor";
            loaded.RemoveAt(0);
            store.Save(loaded);
            check(store.Load().Single().Label == "Survivor" && File.ReadAllText(note).StartsWith(top + prose),
                "refresh source positions after repeated saves");
            File.WriteAllText(note, top + repeated + repeated + prose + "- [C](https://example.org/docs)\n");
            loaded = store.Load();
            loaded.RemoveAt(1);
            loaded[1].Label = "Changed";
            loaded.Add(new DailyWorkEntry { Kind = EntryKind.Website, Target = "https://example.org/other", Label = "Added" });
            store.Save(loaded);
            check(File.ReadAllText(note).StartsWith(top + repeated + prose) && store.Load().Count == 3,
                "combined deletion, edit and addition keep links beneath their original prose");
            var first = new DailyWorkEntry { Kind = EntryKind.Website, Label = "Home", Target = "https://EXAMPLE.org" };
            var second = new DailyWorkEntry { Kind = EntryKind.Website, Label = "Alias", Target = "https://example.org:443/" };
            var links = new List<DailyWorkEntry> { first, second };
            var groups = DuplicateLinks.Find(links);
            check(groups.Count == 1 && groups[0].Count == 2 && groups[0][0] == first, "group equivalent targets in original order");
            check(!DuplicateLinks.Remove(links, groups, new[] { first, second }) && links.Count == 2,
                "do not remove every copy of a target");
            check(DuplicateLinks.Remove(links, groups, new[] { first }) && links.Single() == second,
                "keep the copy chosen in review");
            var distinct = new[] { "https://example.org/", "https://example.org/A", "https://example.org/a",
                "http://example.org/", "https://example.org/?x=1", "https://example.org/#s", "https://example.org/a/" }
                .Select(url => new DailyWorkEntry { Kind = EntryKind.Website, Target = url }).ToList();
            distinct.Add(new DailyWorkEntry { Kind = EntryKind.Website, Target = first.Target, Browser = BrowserKind.Edge });
            check(DuplicateLinks.Find(distinct).Count == 0, "preserve path, query, fragment, scheme and browser differences");
            string local = Path.Combine(root, "notes.txt");
            var localEntries = new[] { new DailyWorkEntry { Kind = EntryKind.File, Target = local },
                new DailyWorkEntry { Kind = EntryKind.File, Target = local.ToUpperInvariant() },
                new DailyWorkEntry { Kind = EntryKind.Program, Target = local } };
            check(DuplicateLinks.Find(localEntries).Single().Count == 2, "compare Windows paths within one category");
        }
    }
}
