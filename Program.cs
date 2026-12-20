using System;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("0.2.0.0")]
[assembly: System.Reflection.AssemblyProduct("Daily Work Editor")]

namespace DailyWorkEditor
{
    internal static class Program
    {
        private const string WindowTitle = "Daily Work 编辑器";

        [STAThread]
        private static void Main(string[] arguments)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if (arguments.Length > 1) throw new ArgumentException("一次请选择一份 Markdown 笔记。");
                DailyWorkStore store;
                if (arguments.Length == 0)
                {
                    using (var starter = new WelcomeForm())
                    {
                        if (starter.ShowDialog() != DialogResult.OK) return;
                        store = starter.SelectedStore;
                    }
                }
                else store = new DailyWorkStore(Path.GetFullPath(arguments[0]));
                string notePath = store.NotePath;
                string profile;
                using (SHA256 sha = SHA256.Create())
                    profile = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(notePath.ToUpperInvariant())))
                        .Replace('/', '_');

                bool firstInstance;
                using (var mutex = new Mutex(true, @"Local\DailyWorkEditor-" + profile, out firstInstance))
                {
                    if (firstInstance)
                    {
                        try { Application.Run(new EditorForm(store)); }
                        finally { mutex.ReleaseMutex(); }
                    }
                    else
                    {
                        IntPtr window = FindWindow(null, TitleFor(notePath));
                        if (window != IntPtr.Zero)
                        {
                            if (IsIconic(window))
                                ShowWindow(window, 9);
                            SetForegroundWindow(window);
                        }
                    }
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        internal static string TitleFor(string notePath)
        {
            return WindowTitle + " · " + Path.GetFileName(notePath);
        }

        internal static string Version
        {
            get { return "v" + typeof(Program).Assembly.GetName().Version.ToString(3); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);
    }

    internal sealed class WelcomeForm : Form
    {
        internal DailyWorkStore SelectedStore { get; private set; }

        internal WelcomeForm()
        {
            Text = "Daily Work 编辑器 · " + Program.Version;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Microsoft YaHei UI", 10F);
            BackColor = Color.White;
            ForeColor = Color.FromArgb(30, 46, 65);
            ClientSize = new Size(530, 318);
            var heading = new Label { Text = "日常工作导航", AutoSize = true,
                Location = new Point(30, 25), Font = new Font(Font.FontFamily, 19F, FontStyle.Bold) };
            Controls.Add(heading);
            Controls.Add(new Label { Text = "把网站、文档和软件整理进一份 Markdown 笔记。", AutoSize = true,
                Location = new Point(33, 75), ForeColor = Color.FromArgb(77, 94, 112) });
            Button open = Choice("打开已有笔记", 34, 120, 224, true);
            Button create = Choice("新建笔记", 272, 120, 224, false);
            Button practice = Choice("试用示例笔记", 34, 185, 462, false);
            practice.Name = "practice";
            Controls.Add(new Label { Text = "示例保存在本机，下次可继续编辑。不会读取其他笔记。", AutoSize = true,
                Location = new Point(33, 252), ForeColor = Color.FromArgb(77, 94, 112) });
            open.Click += delegate { SelectFile(false); };
            create.Click += delegate { SelectFile(true); };
            practice.Click += delegate
            {
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(local)) { ShowError("无法访问本地应用数据目录。"); return; }
                Choose(() => DailyWorkStore.OpenPractice(Path.Combine(local, "DailyWorkEditor")));
            };
            AcceptButton = open;
        }

        private Button Choice(string label, int x, int y, int width, bool primary)
        {
            var accent = Color.FromArgb(31, 90, 158);
            var b = new Button { Text = label, Location = new Point(x, y), Size = new Size(width, 48),
                ForeColor = primary ? Color.White : accent, BackColor = primary ? accent : Color.White,
                FlatStyle = FlatStyle.Flat };
            b.FlatAppearance.BorderColor = primary ? accent : Color.FromArgb(192, 204, 218);
            Controls.Add(b);
            return b;
        }

        private void SelectFile(bool create)
        {
            using (FileDialog picker = create
                ? (FileDialog)new SaveFileDialog { OverwritePrompt = false, FileName = "工作导航.md" }
                : new OpenFileDialog { CheckFileExists = true })
            {
                picker.Filter = "Markdown (*.md)|*.md";
                picker.RestoreDirectory = true;
                picker.DefaultExt = "md";
                picker.Title = create ? "创建一份新的 Markdown 笔记" : "打开 Markdown 笔记";
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (create && File.Exists(picker.FileName)) { ShowError("文件已存在，请换一个名称或选择打开。"); return; }
                Choose(() => create ? DailyWorkStore.CreateBlank(picker.FileName) : new DailyWorkStore(picker.FileName));
            }
        }

        private void Choose(Func<DailyWorkStore> select)
        {
            try
            {
                SelectedStore = select();
                DialogResult = DialogResult.OK;
            }
            catch (Exception error) { ShowError(error.Message); }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
