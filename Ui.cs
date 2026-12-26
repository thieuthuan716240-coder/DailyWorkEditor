using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace DailyWorkEditor
{
    internal static class Ui
    {
        private static bool? english;
        private static string settingsFolder;

        // The application persists only its language, never the most recent file.
        internal static void UseSettingsFolder(string folder)
        {
            settingsFolder = folder;
            english = null;
        }

        private static string PreferencePath()
        {
            string folder = settingsFolder;
            if (folder == null)
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(local)) throw new IOException();
                folder = Path.Combine(local, "DailyWorkEditor");
            }
            string path = Path.Combine(folder, "language.txt");
            DailyWorkStore.EnsureLocal(path);
            return path;
        }

        internal static bool English
        {
            get
            {
                if (english.HasValue) return english.Value;
                english = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "zh";
                try
                {
                    string path = PreferencePath();
                    if (File.Exists(path) && new FileInfo(path).Length <= 8)
                    {
                        string language = File.ReadAllText(path).Trim();
                        if (language == "en" || language == "zh") english = language == "en";
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (InvalidDataException) { }
                return english.Value;
            }
            set
            {
                english = value;
                try
                {
                    string path = PreferencePath();
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, value ? "en" : "zh", Encoding.ASCII);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (InvalidDataException) { }
            }
        }

        internal static string T(string zh, string en) { return English ? en : zh; }
    }
}
