using System;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("0.3.0.0")]
[assembly: System.Reflection.AssemblyProduct("Daily Work Editor")]

namespace DailyWorkEditor
{
    internal static class Program
    {
        private const string ChineseTitle = "Daily Work 编辑器";
        private const string EnglishTitle = "Daily Work Editor";

        internal static string WindowTitle
        {
            get { return Ui.T(ChineseTitle, EnglishTitle); }
        }

        [STAThread]
        private static void Main(string[] arguments)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if (arguments.Length > 1)
                    throw new ArgumentException(Ui.T("一次请选择一份 Markdown 笔记。", "Open one Markdown note at a time."));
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
                        // The existing window may use a different language.
                        if (window == IntPtr.Zero)
                            window = FindWindow(null, Ui.T(EnglishTitle, ChineseTitle) + " · " + Path.GetFileName(notePath));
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

        internal static Button LanguageButton(Action refresh)
        {
            var button = new Button
            {
                Name = "language", Text = Ui.T("English", "中文"), Size = new Size(90, 34),
                Margin = Padding.Empty, FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                ForeColor = Color.FromArgb(31, 90, 158)
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(192, 204, 218);
            button.Click += delegate
            {
                Ui.English = !Ui.English;
                button.Text = Ui.T("English", "中文");
                refresh();
            };
            return button;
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
            SuspendLayout();
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Microsoft YaHei UI", 10F);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Color.White;
            ForeColor = Color.FromArgb(30, 46, 65);
            ClientSize = new Size(556, 318);
            var heading = new Label { AutoSize = true,
                Location = new Point(30, 25), Font = new Font(Font.FontFamily, 19F, FontStyle.Bold) };
            Controls.Add(heading);
            var intro = new Label { Location = new Point(33, 72), Size = new Size(490, 44),
                ForeColor = Color.FromArgb(77, 94, 112) };
            var tip = new Label { Location = new Point(33, 252), Size = new Size(490, 48),
                ForeColor = Color.FromArgb(77, 94, 112) };
            Controls.AddRange(new Control[] { intro, tip });
            Button open = Choice("open", 34, 120, 237, true);
            Button create = Choice("create", 285, 120, 237, false);
            Button practice = Choice("practice", 34, 185, 488, false);
            Action refresh = delegate
            {
                Text = Program.WindowTitle + " · " + Program.Version;
                heading.Text = Ui.T("日常工作导航", "Daily Work Editor");
                intro.Text = Ui.T("把网站、文档和软件整理进一份 Markdown 笔记。",
                    "Organize websites, files and apps in one Markdown note.");
                open.Text = Ui.T("打开已有笔记", "Open a note");
                create.Text = Ui.T("新建笔记", "Create a note");
                practice.Text = Ui.T("试用示例笔记", "Try the sample note");
                tip.Text = Ui.T("示例保存在本机，下次可继续编辑。不会读取其他笔记。",
                    "The sample is saved on this PC. No other notes are opened.");
            };
            var language = Program.LanguageButton(refresh);
            language.Location = new Point(432, 28);
            Controls.Add(language);
            refresh();
            open.Click += delegate { SelectFile(false); };
            create.Click += delegate { SelectFile(true); };
            practice.Click += delegate
            {
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(local))
                {
                    ShowError(Ui.T("无法访问本地应用数据目录。", "The local app data folder is unavailable."));
                    return;
                }
                Choose(() => DailyWorkStore.OpenPractice(Path.Combine(local, "DailyWorkEditor")));
            };
            AcceptButton = open;
            ResumeLayout(true);
        }

        private Button Choice(string name, int x, int y, int width, bool primary)
        {
            var accent = Color.FromArgb(31, 90, 158);
            var b = new Button { Name = name, Location = new Point(x, y), Size = new Size(width, 48),
                ForeColor = primary ? Color.White : accent, BackColor = primary ? accent : Color.White,
                FlatStyle = FlatStyle.Flat };
            b.FlatAppearance.BorderColor = primary ? accent : Color.FromArgb(192, 204, 218);
            Controls.Add(b);
            return b;
        }

        private void SelectFile(bool create)
        {
            using (FileDialog picker = create
                ? (FileDialog)new SaveFileDialog { OverwritePrompt = false, FileName = Ui.T("工作导航.md", "Daily Work.md") }
                : new OpenFileDialog { CheckFileExists = true })
            {
                picker.Filter = "Markdown (*.md)|*.md";
                picker.RestoreDirectory = true;
                picker.DefaultExt = "md";
                picker.Title = create ? Ui.T("创建一份新的 Markdown 笔记", "Create a Markdown note")
                    : Ui.T("打开 Markdown 笔记", "Open a Markdown note");
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (create && File.Exists(picker.FileName))
                {
                    ShowError(Ui.T("文件已存在，请换一个名称或选择打开。",
                        "This file already exists. Choose a new name or open the existing file."));
                    return;
                }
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
