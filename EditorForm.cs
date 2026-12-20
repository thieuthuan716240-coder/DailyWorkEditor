using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DailyWorkEditor
{
    internal sealed class EditorForm : Form
    {
        private static readonly Color Surface = Color.FromArgb(247, 249, 252);
        private static readonly Color TextColor = Color.FromArgb(30, 46, 65);
        private static readonly Color SecondaryText = Color.FromArgb(77, 94, 112);
        private static readonly Color Accent = Color.FromArgb(31, 90, 158);

        private readonly DailyWorkStore store;
        private readonly TabControl tabs = new TabControl();
        private readonly Dictionary<EntryKind, DataGridView> grids = new Dictionary<EntryKind, DataGridView>();
        private readonly Button add = MakeButton("新增");
        private readonly Button edit = MakeButton("编辑");
        private readonly Button remove = MakeButton("删除");
        private readonly Button reload = MakeButton("重新读取", 96);
        private readonly Button save = MakeButton("保存到笔记", 112, true);
        private readonly TextBox search = new TextBox { Name = "entrySearch", AccessibleName = "按名称或地址搜索", Width = 210 };
        private readonly Label status = MakeLabel("正在读取笔记…", SecondaryText);
        private List<DailyWorkEntry> entries = new List<DailyWorkEntry>();
        private bool loaded;
        private bool dirty;

        public EditorForm(DailyWorkStore store)
        {
            this.store = store;
            Text = Program.TitleFor(store.NotePath);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Microsoft YaHei UI", 10F);
            ClientSize = new Size(950, 485);
            MinimumSize = new Size(790, 440);
            ForeColor = TextColor;
            BackColor = Surface;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22, 15, 22, 14),
                ColumnCount = 1,
                RowCount = 4
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            Controls.Add(layout);

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            var heading = MakeLabel("Daily Work 编辑器", TextColor);
            heading.Font = new Font(Font.FontFamily, 19F, FontStyle.Bold);
            header.Controls.Add(heading, 0, 0);
            var feedback = new LinkLabel { Name = "feedback", Text = "分享试用反馈 ↗", AutoSize = true,
                LinkColor = Accent, Anchor = AnchorStyles.Right, LinkBehavior = LinkBehavior.HoverUnderline };
            const string feedbackUrl = "https://github.com/thieuthuan716240-coder/DailyWorkEditor/issues/new?template=feedback.yml";
            feedback.Links.Add(0, feedback.Text.Length, feedbackUrl);
            feedback.LinkClicked += delegate
            {
                if (MessageBox.Show(this, "将在浏览器中打开 GitHub。提交的内容会公开，请勿附真实笔记、路径或账号信息。\n\n继续打开反馈表？",
                    "试用反馈", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(feedbackUrl) { UseShellExecute = true }); }
                catch (Exception error) { ShowError("未能打开反馈表。", error); }
            };
            header.Controls.Add(feedback, 1, 0);
            var version = MakeLabel(Program.Version, SecondaryText);
            version.TextAlign = ContentAlignment.MiddleRight;
            header.Controls.Add(version, 1, 1);
            var notePath = MakeLabel(System.IO.Path.GetFileName(store.NotePath), SecondaryText);
            notePath.AutoEllipsis = true;
            header.Controls.Add(notePath, 0, 1);
            layout.Controls.Add(header, 0, 0);

            var commands = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var actions = MakeButtonRow(FlowDirection.LeftToRight, 2);
            actions.Controls.AddRange(new Control[] { add, edit, remove });
            commands.Controls.Add(actions, 0, 0);
            var filter = MakeButtonRow(FlowDirection.LeftToRight, 2);
            filter.AutoSize = true;
            var caption = MakeLabel("搜索  Ctrl+F", SecondaryText);
            caption.AutoSize = true;
            caption.Margin = new Padding(0, 0, 8, 0);
            var clear = MakeButton("清除", 56);
            clear.Margin = new Padding(6, 0, 0, 0);
            clear.Click += delegate { search.Clear(); search.Focus(); };
            search.TextChanged += delegate
            {
                if (!loaded) return;
                foreach (EntryKind kind in grids.Keys) RefreshRows(kind, null);
                UpdateState();
            };
            filter.Controls.AddRange(new Control[] { caption, search, clear });
            commands.Controls.Add(filter, 1, 0);
            layout.Controls.Add(commands, 0, 1);

            tabs.Dock = DockStyle.Fill;
            tabs.Margin = Padding.Empty;
            AddTab(EntryKind.Website);
            AddTab(EntryKind.File);
            AddTab(EntryKind.Program);
            tabs.SelectedIndexChanged += delegate { UpdateState(); };
            layout.Controls.Add(tabs, 0, 2);

            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226));
            status.AccessibleName = "笔记状态";
            status.AutoEllipsis = true;
            footer.Controls.Add(status, 0, 0);
            var fileCommands = MakeButtonRow(FlowDirection.RightToLeft, 13);
            fileCommands.Controls.AddRange(new Control[] { save, reload });
            footer.Controls.Add(fileCommands, 1, 0);
            layout.Controls.Add(footer, 0, 3);

            add.Click += delegate { EditEntry(null); };
            edit.Click += delegate { if (SelectedEntry != null) EditEntry(SelectedEntry); };
            remove.Click += delegate { RemoveEntry(); };
            reload.Click += delegate { ReloadEntries(); };
            save.Click += delegate { SaveEntries(); };
            UpdateState();
            Shown += delegate { ReloadEntries(); };
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                search.Focus();
                search.SelectAll();
                return true;
            }
            if (keyData == Keys.Escape && search.TextLength > 0)
            {
                search.Clear();
                return true;
            }
            if (keyData == (Keys.Control | Keys.S))
            {
                SaveEntries();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (dirty)
            {
                DialogResult answer = MessageBox.Show(this, "退出前保存对笔记的修改吗？", Text,
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
                if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !SaveEntries()))
                    e.Cancel = true;
            }
            base.OnFormClosing(e);
        }

        private EntryKind CurrentKind
        {
            get { return (EntryKind)tabs.SelectedTab.Tag; }
        }

        private DailyWorkEntry SelectedEntry
        {
            get
            {
                DataGridView grid = grids[CurrentKind];
                return grid.SelectedRows.Count == 0 ? null : (DailyWorkEntry)grid.SelectedRows[0].Tag;
            }
        }

        private void AddTab(EntryKind kind)
        {
            var page = new TabPage(KindName(kind)) { Tag = kind, Padding = new Padding(5), BackColor = Color.White };
            var grid = new DataGridView
            {
                Name = kind + "Grid",
                AccessibleName = KindName(kind) + "列表",
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                GridColor = Color.FromArgb(224, 231, 240),
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                EnableHeadersVisualStyles = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                MultiSelect = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            grid.RowTemplate.Height = 37;
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                Padding = new Padding(8, 2, 6, 2),
                ForeColor = TextColor,
                BackColor = Color.White,
                SelectionBackColor = Color.FromArgb(220, 235, 253),
                SelectionForeColor = TextColor
            };
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Padding = new Padding(8, 6, 6, 6),
                ForeColor = TextColor,
                BackColor = Color.FromArgb(234, 240, 248),
                SelectionForeColor = TextColor,
                SelectionBackColor = Color.FromArgb(234, 240, 248)
            };
            grid.Columns.Add(MakeColumn("名称", 29, 160));
            grid.Columns.Add(MakeColumn(kind == EntryKind.Website ? "网址" : "绝对路径", 71, 280));
            if (kind == EntryKind.Website)
            {
                var browser = MakeColumn("浏览器", 1, 148);
                browser.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                browser.Width = 148;
                grid.Columns.Add(browser);
            }
            grid.SelectionChanged += delegate { UpdateState(); };
            grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && SelectedEntry != null)
                    EditEntry(SelectedEntry);
            };
            grid.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (SelectedEntry == null)
                    return;
                if (e.KeyCode == Keys.Delete)
                    RemoveEntry();
                else if (e.KeyCode == Keys.F2)
                    EditEntry(SelectedEntry);
                else
                    return;
                e.Handled = true;
            };
            grids.Add(kind, grid);
            page.Controls.Add(grid);
            tabs.TabPages.Add(page);
        }

        private void ReloadEntries()
        {
            if (dirty && MessageBox.Show(this, "放弃未保存的修改并重新读取笔记？", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            try
            {
                entries = store.Load();
                loaded = true;
                dirty = false;
                foreach (EntryKind kind in grids.Keys)
                    RefreshRows(kind, null);
            }
            catch (Exception error)
            {
                ShowError("读取笔记失败。", error);
            }
            UpdateState();
        }

        private bool SaveEntries()
        {
            if (!loaded || !dirty)
                return true;

            try
            {
                store.Save(entries);
                dirty = false;
                UpdateState();
                status.Text = "已保存到笔记 · " + entries.Count + " 项";
                return true;
            }
            catch (Exception error)
            {
                ShowError("保存笔记失败。", error);
                return false;
            }
        }

        private void EditEntry(DailyWorkEntry entry)
        {
            if (!loaded)
                return;

            EntryKind kind = CurrentKind;
            using (var dialog = new EntryDialog(store, kind, entry))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                DailyWorkEntry value = dialog.Value;
                if (entry == null)
                {
                    entry = value;
                    entries.Add(entry);
                }
                else
                {
                    if (entry.Label == value.Label && entry.Target == value.Target && entry.Browser == value.Browser)
                        return;
                    entry.Label = value.Label;
                    entry.Target = value.Target;
                    entry.Browser = value.Browser;
                }
            }
            dirty = true;
            if (!Matches(entry)) search.Clear();
            RefreshRows(kind, entry);
            UpdateState();
        }

        private void RemoveEntry()
        {
            DailyWorkEntry selected = SelectedEntry;
            if (!loaded || selected == null)
                return;

            int position = grids[selected.Kind].SelectedRows[0].Index;
            entries.Remove(selected);
            List<DailyWorkEntry> remaining = entries.Where(item => item.Kind == selected.Kind && Matches(item)).ToList();
            DailyWorkEntry next = remaining.Count == 0 ? null : remaining[Math.Min(position, remaining.Count - 1)];
            dirty = true;
            RefreshRows(selected.Kind, next);
            UpdateState();
        }

        // Keep all entries in memory so filtering cannot remove hidden links when saving.
        private bool Matches(DailyWorkEntry item)
        {
            string term = search.Text.Trim();
            return term.Length == 0 || item.DisplayLabel.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                || item.Target.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RefreshRows(EntryKind kind, DailyWorkEntry selected)
        {
            DataGridView grid = grids[kind];
            grid.Rows.Clear();
            DataGridViewRow selectedRow = null;
            foreach (DailyWorkEntry entry in entries.Where(item => item.Kind == kind && Matches(item)))
            {
                int index = kind == EntryKind.Website
                    ? grid.Rows.Add(entry.DisplayLabel, entry.Target, WindowsLinks.BrowserName(entry.Browser))
                    : grid.Rows.Add(entry.DisplayLabel, entry.Target);
                DataGridViewRow row = grid.Rows[index];
                row.Tag = entry;
                if (entry == selected)
                    selectedRow = row;
            }
            grid.Parent.Text = KindName(kind) + "  " + grid.Rows.Count;
            if (selectedRow == null && grid.Rows.Count > 0)
                selectedRow = grid.Rows[0];
            grid.ClearSelection();
            if (selectedRow != null)
            {
                grid.CurrentCell = selectedRow.Cells[0];
                selectedRow.Selected = true;
            }
        }

        private void UpdateState()
        {
            bool hasSelection = loaded && tabs.SelectedTab != null && SelectedEntry != null;
            add.Enabled = loaded;
            edit.Enabled = hasSelection;
            remove.Enabled = hasSelection;
            save.Enabled = loaded && dirty;
            save.BackColor = save.Enabled ? Accent : Color.FromArgb(232, 237, 244);
            save.FlatAppearance.BorderColor = save.Enabled ? Accent : Color.FromArgb(209, 218, 230);
            string total = entries.Count + " 项";
            if (!String.IsNullOrWhiteSpace(search.Text))
                total = "匹配 " + grids.Values.Sum(view => view.Rows.Count) + " / " + total;
            status.Text = !loaded ? "尚未读取笔记" : total + (dirty ? " · 有未保存的修改" : "");
        }

        private void ShowError(string action, Exception error)
        {
            MessageBox.Show(this, action + Environment.NewLine + error.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string KindName(EntryKind kind)
        {
            switch (kind)
            {
                case EntryKind.Website: return "网站";
                case EntryKind.File: return "文件";
                default: return "软件";
            }
        }

        private static DataGridViewTextBoxColumn MakeColumn(string header, float weight, int minimumWidth)
        {
            return new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = weight,
                MinimumWidth = minimumWidth,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        private static Label MakeLabel(string text, Color color)
        {
            return new Label
            {
                Text = text,
                ForeColor = color,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty
            };
        }

        private static FlowLayoutPanel MakeButtonRow(FlowDirection direction, int top)
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = direction,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, top, 0, 0)
            };
        }

        private static Button MakeButton(string label, int width = 79, bool primary = false)
        {
            var button = new Button
            {
                Text = label,
                Size = new Size(width, 34),
                Margin = new Padding(0, 0, 7, 0),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = primary ? Accent : Color.White,
                ForeColor = primary ? Color.White : TextColor
            };
            button.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(192, 204, 218);
            return button;
        }

        private sealed class EntryDialog : Form
        {
            private readonly DailyWorkStore store;
            private readonly EntryKind kind;
            private readonly TextBox name = new TextBox();
            private readonly TextBox target = new TextBox();
            private readonly ComboBox browser = new ComboBox();

            public DailyWorkEntry Value { get; private set; }

            public EntryDialog(DailyWorkStore store, EntryKind kind, DailyWorkEntry entry)
            {
                this.store = store;
                this.kind = kind;
                Text = (entry == null ? "新增" : "编辑") + KindName(kind);
                AutoScaleMode = AutoScaleMode.Font;
                Font = new Font("Microsoft YaHei UI", 10F);
                BackColor = Surface;
                ForeColor = TextColor;
                ClientSize = new Size(640, kind == EntryKind.Website ? 214 : 174);
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                ShowInTaskbar = false;
                MaximizeBox = false;
                MinimizeBox = false;

                var layout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(20, 16, 20, 14),
                    ColumnCount = 3,
                    RowCount = kind == EntryKind.Website ? 4 : 3
                };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 111));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, kind == EntryKind.Website ? 0 : 88));
                for (int row = 0; row < layout.RowCount - 1; row++)
                    layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                Controls.Add(layout);

                name.Text = entry == null ? "" : entry.Label;
                target.Text = entry == null ? "" : entry.Target;
                AddField(layout, 0, "名称（选填）", name);
                layout.SetColumnSpan(name, 2);
                AddField(layout, 1, kind == EntryKind.Website ? "网址" : "绝对路径", target);

                if (kind == EntryKind.Website)
                {
                    browser.DropDownStyle = ComboBoxStyle.DropDownList;
                    browser.FormattingEnabled = true;
                    browser.Format += delegate(object sender, ListControlConvertEventArgs e)
                    {
                        e.Value = WindowsLinks.BrowserName((BrowserKind)e.ListItem);
                    };
                    browser.Items.AddRange(new object[] { BrowserKind.Default, BrowserKind.Edge, BrowserKind.Chrome, BrowserKind.Lenovo });
                    browser.SelectedItem = entry == null ? BrowserKind.Default : entry.Browser;
                    AddField(layout, 2, "浏览器", browser);
                }
                else
                {
                    var browse = MakeButton("浏览…");
                    browse.Anchor = AnchorStyles.Right;
                    browse.Margin = Padding.Empty;
                    browse.Click += delegate { Browse(); };
                    layout.Controls.Add(browse, 2, 1);
                }

                var buttons = MakeButtonRow(FlowDirection.RightToLeft, 9);
                var confirm = MakeButton(entry == null ? "添加" : "确定", 80, true);
                confirm.Click += delegate { ValidateAndClose(); };
                var cancel = MakeButton("取消", 80);
                cancel.DialogResult = DialogResult.Cancel;
                buttons.Controls.AddRange(new Control[] { confirm, cancel });
                layout.Controls.Add(buttons, 0, layout.RowCount - 1);
                layout.SetColumnSpan(buttons, 3);
                AcceptButton = confirm;
                CancelButton = cancel;
                Shown += delegate
                {
                    target.Focus();
                    if (entry != null)
                        target.SelectionStart = target.TextLength;
                };
            }

            private static void AddField(TableLayoutPanel layout, int row, string caption, Control field)
            {
                layout.Controls.Add(MakeLabel(caption, TextColor), 0, row);
                field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                field.AccessibleName = caption;
                field.Margin = new Padding(0, 0, 7, 0);
                layout.Controls.Add(field, 1, row);
            }

            private void Browse()
            {
                using (var dialog = new OpenFileDialog
                {
                    Title = kind == EntryKind.Program ? "选择软件的 EXE 文件" : "选择文件",
                    Filter = kind == EntryKind.Program ? "应用程序 (*.exe)|*.exe" : "所有文件 (*.*)|*.*",
                    CheckFileExists = true,
                    RestoreDirectory = true
                })
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        target.Text = dialog.FileName;
                }
            }

            private void ValidateAndClose()
            {
                if (kind == EntryKind.Website && browser.SelectedItem == null)
                {
                    MessageBox.Show(this, "请选择用于打开这个网址的浏览器。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    browser.Focus();
                    return;
                }

                var value = new DailyWorkEntry
                {
                    Kind = kind,
                    Label = name.Text.Trim(),
                    Target = kind == EntryKind.Website ? target.Text.Trim() : DailyWorkStore.TrimPath(target.Text),
                    Browser = kind == EntryKind.Website ? (BrowserKind)browser.SelectedItem : BrowserKind.Default
                };
                try
                {
                    store.Validate(value);
                    Value = value;
                    DialogResult = DialogResult.OK;
                }
                catch (Exception error)
                {
                    MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    target.Focus();
                }
            }
        }
    }
}
