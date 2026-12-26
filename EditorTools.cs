using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DailyWorkEditor
{
    internal sealed class ReviewDialog : Form
    {
        internal readonly DataGridView Grid = new DataGridView();
        internal readonly Button Apply = new Button();
        internal readonly Label Status = new Label();

        internal ReviewDialog(string title, string help, string action, string checkbox)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = MinimizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Color.White;
            ForeColor = Color.FromArgb(31, 50, 78);
            ClientSize = new Size(880, 436);
            MinimumSize = new Size(710, 340);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { Text = help, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 10) }, 0, 0);

            Grid.Name = "reviewGrid";
            Grid.AccessibleName = title;
            Grid.Dock = DockStyle.Fill;
            Grid.AllowUserToAddRows = Grid.AllowUserToDeleteRows = Grid.AllowUserToResizeRows = false;
            Grid.RowHeadersVisible = Grid.MultiSelect = Grid.EnableHeadersVisualStyles = false;
            Grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            Grid.BackgroundColor = Color.White;
            Grid.BorderStyle = BorderStyle.None;
            Grid.GridColor = Color.FromArgb(224, 231, 240);
            Grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            Grid.RowTemplate.Height = Math.Max(36, 2 * Font.Height);
            Grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            Grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 7, 4, 7);
            Grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(234, 240, 248);
            Grid.DefaultCellStyle.Padding = new Padding(4, 1, 4, 1);
            Grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 235, 253);
            Grid.DefaultCellStyle.SelectionForeColor = ForeColor;
            if (checkbox != null)
            {
                Grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = checkbox, Width = Math.Max(86, Font.Height * 5) });
                Grid.CurrentCellDirtyStateChanged += delegate
                {
                    if (Grid.IsCurrentCellDirty) Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                };
            }
            layout.Controls.Add(Grid, 0, 1);
            var footer = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 10, 0, 0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Status.AutoSize = true;
            Status.Anchor = AnchorStyles.Left;
            footer.Controls.Add(Status, 0, 0);
            Apply.Name = "apply";
            Apply.Text = action;
            Apply.AutoSize = true;
            Apply.BackColor = Color.FromArgb(28, 93, 177);
            Apply.ForeColor = Color.White;
            Apply.FlatStyle = FlatStyle.Flat;
            Apply.EnabledChanged += delegate
            {
                Apply.BackColor = Apply.Enabled ? Color.FromArgb(28, 93, 177) : Color.FromArgb(232, 237, 244);
            };
            Apply.Padding = new Padding(9, 3, 9, 3);
            footer.Controls.Add(Apply, 1, 0);
            var close = new Button { Text = Ui.T("关闭", "Close"), AutoSize = true, DialogResult = DialogResult.Cancel, Padding = Apply.Padding };
            footer.Controls.Add(close, 2, 0);
            CancelButton = close;
            layout.Controls.Add(footer, 0, 2);
            Controls.Add(layout);
        }

        internal void AddColumn(string caption, int weight, int minimum)
        {
            Grid.Columns.Add(new DataGridViewTextBoxColumn {
                HeaderText = caption, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weight, MinimumWidth = minimum
            });
        }

        internal IEnumerable<DataGridViewRow> CheckedRows()
        {
            return Grid.Rows.Cast<DataGridViewRow>().Where(row => Equals(row.Cells[0].Value, true));
        }

        internal bool Confirm(string message)
        {
            return MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }

    internal static class EditorTools
    {
        internal static ReviewDialog NewDuplicateReview(List<List<DailyWorkEntry>> groups)
        {
            var dialog = new ReviewDialog(Ui.T("清理重复项", "Clean up duplicates"),
                Ui.T("勾选要移除的条目，每组至少保留一项。只有保存笔记才会写入更改。不会删除目标文件。",
                    "Select entries to remove. Keep at least one per group. Changes take effect when you save the note. Target files stay untouched."),
                Ui.T("移除所选项", "Remove selected"), Ui.T("移除", "Remove"));
            dialog.AddColumn(Ui.T("组", "Group"), 10, 65);
            dialog.AddColumn(Ui.T("原行号", "Line"), 10, 65);
            dialog.AddColumn(Ui.T("名称", "Name"), 21, 108);
            dialog.AddColumn(Ui.T("目标", "Target"), 39, 200);
            dialog.AddColumn(Ui.T("类别或浏览器", "Type or browser"), 20, 120);
            int number = 0;
            foreach (var group in groups)
            {
                number++;
                foreach (var item in group)
                {
                    string type = item.Kind == EntryKind.Website ? WindowsLinks.BrowserName(item.Browser) :
                        item.Kind == EntryKind.File ? Ui.T("文件", "File") : Ui.T("软件", "App");
                    string line = item.SourceIndex.HasValue ? (item.SourceIndex.Value + 1).ToString() : Ui.T("新增", "New");
                    int index = dialog.Grid.Rows.Add(false, number, line, item.DisplayLabel, item.Target, type);
                    dialog.Grid.Rows[index].Tag = item;
                }
            }
            dialog.Apply.Enabled = false;
            dialog.Grid.CellValueChanged += delegate
            {
                var removed = new HashSet<DailyWorkEntry>(dialog.CheckedRows().Select(row => (DailyWorkEntry)row.Tag));
                bool valid = !groups.Any(group => group.All(removed.Contains));
                dialog.Apply.Enabled = valid && removed.Count > 0;
                dialog.Status.Text = valid ? Ui.T("已选 ", "Selected ") + removed.Count :
                    Ui.T("每组至少保留一项。", "Keep at least one per group.");
            };
            return dialog;
        }

        internal static bool CleanDuplicates(Form owner, List<DailyWorkEntry> entries)
        {
            var groups = DuplicateLinks.Find(entries);
            if (groups.Count == 0)
            {
                MessageBox.Show(owner, Ui.T("未发现重复链接。", "No duplicate links found."), owner.Text);
                return false;
            }
            using (var dialog = NewDuplicateReview(groups))
            {
                dialog.Apply.DialogResult = DialogResult.OK;
                return dialog.ShowDialog(owner) == DialogResult.OK && DuplicateLinks.Remove(entries, groups,
                    dialog.CheckedRows().Select(row => (DailyWorkEntry)row.Tag));
            }
        }

        internal static ReviewDialog NewRestoreReview(List<NoteBackup> copies)
        {
            var dialog = new ReviewDialog(Ui.T("恢复备份", "Restore backup"),
                Ui.T("选择此笔记的一个本地版本。恢复前会备份磁盘上的当前笔记。备份不包含链接指向的文件。",
                    "Choose a local version of this note. Before restoring, the editor backs up the current note on disk. Linked files are not included."),
                Ui.T("恢复所选版本…", "Restore selected…"), null);
            dialog.AddColumn(Ui.T("备份时间（本地）", "Backed up (local time)"), 65, 230);
            dialog.AddColumn(Ui.T("大小（字节）", "Size (bytes)"), 35, 120);
            foreach (var copy in copies)
            {
                int index = dialog.Grid.Rows.Add(copy.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff"), copy.Size.ToString("N0"));
                dialog.Grid.Rows[index].Tag = copy;
            }
            return dialog;
        }

        internal static bool Restore(Form owner, DailyWorkStore store, bool dirty)
        {
            try
            {
                var copies = store.GetBackups();
                if (copies.Count == 0)
                {
                    MessageBox.Show(owner, Ui.T("此笔记暂无可用备份。保存修改时会自动备份旧版本。",
                        "No backups available for this note. Saving changes automatically backs up the previous version."), owner.Text);
                    return false;
                }
                using (var dialog = NewRestoreReview(copies))
                {
                    dialog.Apply.Click += delegate
                    {
                        var row = dialog.Grid.CurrentRow;
                        if (row == null) return;
                        string warning = dirty ? Ui.T("未保存的修改将丢失。\n", "Unsaved edits will be lost.\n") : "";
                        if (!dialog.Confirm(warning + Ui.T("用下列版本替换当前笔记吗？\n", "Replace this note with the following version?\n")
                            + row.Cells[0].Value)) return;
                        dialog.DialogResult = DialogResult.OK;
                    };
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
                    store.Restore((NoteBackup)dialog.Grid.CurrentRow.Tag);
                    return true;
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(owner, Ui.T("无法恢复备份。\n", "Could not restore the backup.\n") + error.Message,
                    owner.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        internal static ReviewDialog NewLinkReview(IEnumerable<DailyWorkEntry> entries)
        {
            var dialog = new ReviewDialog(Ui.T("检查链接", "Check links"),
                Ui.T("本机文件仅检查是否存在。只勾选你信任的公开网址，确认后才会联网。检查不会修改笔记。",
                    "Local files are checked for existence only. Select only trusted public URLs. Web checks require confirmation. Your note stays unchanged."),
                Ui.T("检查勾选的网站…", "Check selected sites…"), Ui.T("联网", "Online"));
            dialog.AddColumn(Ui.T("名称", "Name"), 22, 95);
            dialog.AddColumn(Ui.T("目标", "Target"), 42, 210);
            dialog.AddColumn(Ui.T("检查结果", "Result"), 36, 215);
            foreach (var entry in entries)
            {
                bool web = entry.Kind == EntryKind.Website;
                int index = dialog.Grid.Rows.Add(false, entry.DisplayLabel, entry.Target,
                    web ? Ui.T("未联网", "Not checked online") : Ui.T("等待检查", "Pending"));
                var row = dialog.Grid.Rows[index];
                row.Tag = entry;
                if (!web)
                {
                    // A checkbox column's null display value is a Boolean.
                    // A text cell in that column needs an explicit string.
                    row.Cells[0] = new DataGridViewTextBoxCell { ValueType = typeof(string), Value = "", Style = new DataGridViewCellStyle { NullValue = "" } };
                    row.Cells[0].ReadOnly = true;
                }
            }
            dialog.Apply.Enabled = false;
            dialog.Grid.CellValueChanged += delegate { dialog.Apply.Enabled = dialog.Grid.Enabled && dialog.CheckedRows().Any(); };
            return dialog;
        }

        internal static void CheckLinks(Form owner, List<DailyWorkEntry> entries)
        {
            using (var dialog = NewLinkReview(entries))
            using (var cancel = new CancellationTokenSource())
            {
                var token = cancel.Token;
                dialog.FormClosing += delegate { cancel.Cancel(); };
                dialog.Shown += async delegate
                {
                    var local = dialog.Grid.Rows.Cast<DataGridViewRow>().Where(row => ((DailyWorkEntry)row.Tag).Kind != EntryKind.Website);
                    await CheckRows(dialog, local.ToList(), false, token);
                };
                dialog.Apply.Click += async delegate
                {
                    var selected = dialog.CheckedRows().ToList();
                    if (selected.Count == 0 || !dialog.Confirm(String.Format(Ui.T(
                        "将向所选网站发送 HEAD 请求。域名、路径和你的 IP 地址可能被记录。切勿勾选私密链接。\n继续检查选中的 {0} 个网址吗？",
                        "HEAD requests can disclose your IP, domain and path. Never select private links.\nCheck the selected URLs ({0})?"), selected.Count))) return;
                    await CheckRows(dialog, selected, true, token);
                };
                dialog.ShowDialog(owner);
                cancel.Cancel();
            }
        }

        internal static async Task CheckRows(ReviewDialog dialog, List<DataGridViewRow> rows, bool online, CancellationToken token)
        {
            dialog.Grid.Enabled = dialog.Apply.Enabled = false;
            try
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var row = rows[i];
                    dialog.Status.Text = Ui.T("检查中 ", "Checking ") + (i + 1) + " / " + rows.Count;
                    var result = await LinkChecker.CheckAsync((DailyWorkEntry)row.Tag, online, token);
                    if (token.IsCancellationRequested || dialog.IsDisposed) return;
                    row.Cells[3].Value = result.Detail;
                    row.Cells[3].Style.ForeColor = result.Status == LinkStatus.Missing ? Color.Firebrick :
                        result.Status == LinkStatus.Ok ? Color.DarkGreen : Color.FromArgb(92, 85, 78);
                    row.Cells[3].Tag = result.Status;
                    if (online) row.Cells[0].Value = false;
                }
                int missing = dialog.Grid.Rows.Cast<DataGridViewRow>().Count(row => Equals(row.Cells[3].Tag, LinkStatus.Missing));
                dialog.Status.Text = Ui.T("未找到 ", "Not found ") + missing;
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (!dialog.IsDisposed) dialog.Status.Text = Ui.T("检查中断，请重试。", "Check interrupted. Try again.");
            }
            finally
            {
                if (!token.IsCancellationRequested && !dialog.IsDisposed)
                {
                    dialog.Grid.Enabled = true;
                    dialog.Apply.Enabled = dialog.CheckedRows().Any();
                }
            }
        }
    }
}
