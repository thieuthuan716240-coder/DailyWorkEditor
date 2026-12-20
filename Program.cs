using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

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
                string notePath = arguments.Length == 0 ? SelectNote() : Path.GetFullPath(arguments[0]);
                if (notePath == null) return;
                var store = new DailyWorkStore(notePath);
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

        private static string SelectNote()
        {
            using (var dialog = new OpenFileDialog
            {
                Title = "打开要编辑的 Markdown 笔记",
                Filter = "Markdown (*.md)|*.md",
                CheckFileExists = true,
                RestoreDirectory = true,
                Multiselect = false
            })
                return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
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
}
