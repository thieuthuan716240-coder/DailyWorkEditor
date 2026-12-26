using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DailyWorkEditor
{
    internal sealed class RawLink
    {
        public EntryKind Kind { get; set; }
        public string Label { get; set; }
        public string Destination { get; set; }
        internal int? SourceIndex { get; set; }
    }

    internal sealed class DailyWorkDocument
    {
        private static readonly EntryKind[] Kinds = { EntryKind.Website, EntryKind.File, EntryKind.Program };
        private static readonly Regex LinePattern = new Regex(@"([^\r\n]*)(\r\n|\r|\n|$)");
        private static readonly Regex HeadingPattern = new Regex(@"^ {0,3}(#{1,6})(?:[ \t]+(.*?)[ \t]*)?$");
        private static readonly Regex HeadingSuffix = new Regex(@"[ \t]+#+$");
        private static readonly Regex FencePattern = new Regex(@"^ {0,3}(`{3,}|~{3,})(.*)$");
        private static readonly Regex LinkPattern = new Regex(
            @"^ {0,3}(?<marker>[0-9]{1,9}[.)]|[-+*])[ \t]+\[(?<label>(?:\\.|[^\]\\])*)\]\((?<destination><[^<>]+>|[^ \t<>]+)\)[ \t]*$");
        private static readonly Regex EscapedPunctuation = new Regex(@"\\([!-/:-@\[-`{-~])");
        private static readonly Regex LabelPunctuation = new Regex(@"[\\\[\]*_`<>&~]");

        private readonly string original;
        private readonly List<SourceLine> lines;
        private readonly List<Section> sections = new List<Section>();

        private readonly List<RawLink> originalLinks = new List<RawLink>();

        // Editing a snapshot must not change the baseline used by Render.
        public IReadOnlyList<RawLink> Links
        {
            get
            {
                return originalLinks.Select(link => new RawLink
                {
                    Kind = link.Kind, Label = link.Label, Destination = link.Destination, SourceIndex = link.SourceIndex
                }).ToList().AsReadOnly();
            }
        }

        private DailyWorkDocument(string original, List<SourceLine> lines)
        {
            this.original = original;
            this.lines = lines;
        }

        public static DailyWorkDocument Parse(string text)
        {
            var lines = LinePattern.Matches(text).Cast<Match>().Where(match => match.Length > 0)
                .Select(match => new SourceLine(match.Groups[1].Value, match.Groups[2].Value)).ToList();
            var document = new DailyWorkDocument(text, lines);
            Section section = null;
            string fence = null;
            bool inComment = false;
            bool inFrontMatter = lines.Count > 0 && lines[0].Text == "---";

            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Text;
                if (inFrontMatter)
                {
                    if (i != 0 && (line == "---" || line == "...")) inFrontMatter = false;
                    continue;
                }

                var fenceMatch = FencePattern.Match(line);
                if (fence != null)
                {
                    string marker = fenceMatch.Groups[1].Value;
                    if (marker.Length >= fence.Length && marker[0] == fence[0] &&
                        string.IsNullOrWhiteSpace(fenceMatch.Groups[2].Value)) fence = null;
                    continue;
                }

                string trimmed = line.TrimStart();
                if (inComment || trimmed.StartsWith("<!--", StringComparison.Ordinal))
                {
                    inComment = !trimmed.Contains("-->");
                    continue;
                }
                if (fenceMatch.Success)
                {
                    fence = fenceMatch.Groups[1].Value;
                    continue;
                }

                var heading = HeadingPattern.Match(line);
                if (heading.Success)
                {
                    section = null;
                    EntryKind kind;
                    string name = HeadingSuffix.Replace(heading.Groups[2].Value, string.Empty).Trim();
                    if (heading.Groups[1].Length == 2 && TryGetKind(name, out kind))
                    {
                        if (document.sections.Any(existing => existing.Kind == kind))
                            throw new FormatException(Ui.T("请合并重复的同类分区，再重新读取笔记。", "Merge duplicate sections of the same type before reloading."));
                        section = new Section(kind, i, name[0] < 128);
                        document.sections.Add(section);
                    }
                    continue;
                }

                if (section == null) continue;
                var match = LinkPattern.Match(line);
                if (!match.Success) continue;
                string destination = match.Groups["destination"].Value;
                if (destination[0] == '<') destination = destination.Substring(1, destination.Length - 2);
                else if (!BalancedDestination(destination)) continue;
                var link = new RawLink
                {
                    SourceIndex = i,
                    Kind = section.Kind,
                    Label = Unescape(match.Groups["label"].Value),
                    Destination = Unescape(destination)
                };
                section.Rows.Add(new Row(i, link));
                document.originalLinks.Add(link);
            }

            if (inFrontMatter || inComment || fence != null)
                throw new FormatException(Ui.T("笔记有未关闭的属性区、注释或代码块，请修正后重新读取。", "Close the front matter, comment or code block before reloading."));
            return document;
        }

        public string Render(IEnumerable<RawLink> links)
        {
            if (links == null) throw new ArgumentNullException("links");
            var desired = links.ToLookup(link =>
            {
                if (link == null || !Kinds.Contains(link.Kind))
                    throw new ArgumentException("A link must have a supported category.", "links");
                return link.Kind;
            });
            if (Kinds.All(kind => SameLinks(originalLinks.Where(link => link.Kind == kind), desired[kind])))
                return original;

            string newline = lines.Select(line => line.Ending).FirstOrDefault(ending => ending.Length > 0) ?? Environment.NewLine;
            var replacements = new Dictionary<int, SourceLine>();
            var insertions = new Dictionary<int, List<SourceLine>>();
            int number = 1;

            foreach (var section in sections)
            {
                var entries = desired[section.Kind].ToList();
                // Edits retain their source row, even when the same link occurs
                // twice on opposite sides of a paragraph. New links append.
                var existing = entries.Where(entry => entry.SourceIndex.HasValue)
                    .ToDictionary(entry => entry.SourceIndex.Value);
                foreach (var row in section.Rows)
                {
                    RawLink link;
                    if (!existing.TryGetValue(row.Index, out link))
                    {
                        replacements.Add(row.Index, null);
                        continue;
                    }
                    if (!SameLink(row.Link, link))
                        replacements.Add(row.Index, new SourceLine(FormatLink(link, number), lines[row.Index].Ending));
                    number++;
                }

                if (entries.Count == existing.Count) continue;
                int insertAt = section.Heading + 1;
                var added = new List<SourceLine>();
                if (section.Rows.Count > 0)
                {
                    insertAt = section.Rows[section.Rows.Count - 1].Index + 1;
                }
                else
                {
                    while (insertAt < lines.Count && string.IsNullOrWhiteSpace(lines[insertAt].Text)) insertAt++;
                    if (insertAt == section.Heading + 1) added.Add(NewLine(string.Empty));
                }
                foreach (var link in entries.Where(entry => !entry.SourceIndex.HasValue))
                    added.Add(NewLine(FormatLink(link, number++)));
                if (insertAt < lines.Count && !string.IsNullOrWhiteSpace(lines[insertAt].Text)) added.Add(NewLine(string.Empty));
                insertions.Add(insertAt, added);
            }

            var rendered = new List<SourceLine>();
            for (int i = 0; i <= lines.Count; i++)
            {
                List<SourceLine> added;
                if (insertions.TryGetValue(i, out added)) rendered.AddRange(added);
                if (i == lines.Count) break;
                SourceLine line;
                if (!replacements.TryGetValue(i, out line)) line = lines[i];
                if (line != null) rendered.Add(line);
            }

            foreach (var kind in Kinds.Where(kind => !sections.Any(section => section.Kind == kind) && desired[kind].Any()))
            {
                if (rendered.Count > 0 && !string.IsNullOrWhiteSpace(rendered[rendered.Count - 1].Text))
                    rendered.Add(NewLine(string.Empty));
                rendered.Add(NewLine("## " + HeadingName(kind)));
                rendered.Add(NewLine(string.Empty));
                foreach (var link in desired[kind]) rendered.Add(NewLine(FormatLink(link, number++)));
            }

            var result = new StringBuilder();
            bool finalNewline = lines.Count == 0 || lines[lines.Count - 1].Ending.Length > 0;
            for (int i = 0; i < rendered.Count; i++)
            {
                var line = rendered[i];
                result.Append(line.Text);
                if (line.Ending.Length > 0) result.Append(line.Ending);
                else if (i < rendered.Count - 1 || finalNewline) result.Append(newline);
            }
            return result.ToString();
        }

        private static bool TryGetKind(string name, out EntryKind kind)
        {
            switch (name.ToLowerInvariant())
            {
                case "websites":
                case "网站": kind = EntryKind.Website; return true;
                case "documents":
                case "files":
                case "文件":
                case "文档": kind = EntryKind.File; return true;
                case "programs":
                case "软件": kind = EntryKind.Program; return true;
                default: kind = default(EntryKind); return false;
            }
        }

        private string HeadingName(EntryKind kind)
        {
            // Follow the note's language even if the interface was switched.
            bool english = sections.Count == 0 ? Ui.English : sections[0].English;
            switch (kind)
            {
                case EntryKind.Website: return english ? "Websites" : "网站";
                case EntryKind.File: return english ? "Documents" : "文档";
                case EntryKind.Program: return english ? "Programs" : "软件";
                default: throw new ArgumentOutOfRangeException("kind");
            }
        }

        private static bool BalancedDestination(string value)
        {
            int depth = 0;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '\\')
                {
                    if (++i == value.Length) return false;
                }
                else if (value[i] == '(') depth++;
                else if (value[i] == ')' && --depth < 0) return false;
            }
            return depth == 0;
        }

        private static string Unescape(string text)
        {
            return EscapedPunctuation.Replace(text, "$1");
        }

        private static string FormatLink(RawLink link, int number)
        {
            if (string.IsNullOrWhiteSpace(link.Label) || link.Label.IndexOfAny(new[] { '\r', '\n' }) >= 0 ||
                string.IsNullOrWhiteSpace(link.Destination) || link.Destination.IndexOfAny(new[] { '\r', '\n', '<', '>' }) >= 0)
                throw new FormatException(Ui.T("链接名称或地址无法写入 Markdown。", "The label or destination cannot be written as a Markdown link."));

            string destination = link.Destination.Replace("\\", "\\\\");
            if (destination.IndexOfAny(new[] { '(', ')', ' ', '\t' }) >= 0) destination = "<" + destination + ">";
            string label = LabelPunctuation.Replace(link.Label, match => "\\" + match.Value);
            return string.Format("{0}. [{1}]({2})", number, label, destination);
        }

        private static bool SameLinks(IEnumerable<RawLink> first, IEnumerable<RawLink> second)
        {
            var firstList = first.ToList();
            var secondList = second.ToList();
            return firstList.Count == secondList.Count && firstList.Zip(secondList,
                (a, b) => a.SourceIndex == b.SourceIndex && SameLink(a, b)).All(equal => equal);
        }

        private static bool SameLink(RawLink first, RawLink second)
        {
            return first.Kind == second.Kind && first.Label == second.Label && first.Destination == second.Destination;
        }

        private static SourceLine NewLine(string text)
        {
            return new SourceLine(text, string.Empty);
        }

        private sealed class SourceLine
        {
            public readonly string Text;
            public readonly string Ending;

            public SourceLine(string text, string ending)
            {
                Text = text;
                Ending = ending;
            }
        }

        private sealed class Section
        {
            public readonly EntryKind Kind;
            public readonly int Heading;
            public readonly List<Row> Rows = new List<Row>();

            public readonly bool English;

            public Section(EntryKind kind, int heading, bool english)
            {
                English = english;
                Kind = kind;
                Heading = heading;
            }
        }

        private sealed class Row
        {
            public readonly int Index;
            public readonly RawLink Link;

            public Row(int index, RawLink link)
            {
                Index = index;
                Link = link;
            }
        }
    }
}
