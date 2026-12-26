using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DailyWorkEditor
{
    internal sealed class NoteBackup
    {
        internal readonly string Path;
        public readonly DateTime CreatedUtc;
        public readonly long Size;

        internal NoteBackup(string path, DateTime createdUtc, long size)
        {
            Path = path;
            CreatedUtc = createdUtc;
            Size = size;
        }
    }

    internal sealed class BackupHistory
    {
        private const int Limit = 10;
        private static readonly Regex Name = new Regex(@"\Adwe-([0-9]{19})-[0-9a-f]{32}\.bak\z");
        private readonly string directory;

        internal BackupHistory(string notePath, string root)
        {
            if (root == null)
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(local))
                    throw new IOException(Ui.T("无法访问本地应用数据目录。", "Local application data is unavailable."));
                root = Path.Combine(local, "DailyWorkEditor", "Backups");
            }
            string key = Hash(Encoding.UTF8.GetBytes(notePath.ToUpperInvariant()));
            directory = Path.GetFullPath(Path.Combine(root, key));
        }

        internal List<NoteBackup> List()
        {
            DailyWorkStore.EnsureLocal(directory);
            var copies = new List<NoteBackup>();
            if (!Directory.Exists(directory)) return copies;
            foreach (string file in Directory.GetFiles(directory, "dwe-*.bak"))
            {
                Match match = Name.Match(Path.GetFileName(file));
                long ticks;
                if (!match.Success || !Int64.TryParse(match.Groups[1].Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out ticks) || ticks > DateTime.MaxValue.Ticks) continue;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                var created = new DateTime(ticks, DateTimeKind.Utc);
                // Never offer or prune a file based on its name alone.
                using (var stream = File.OpenRead(file))
                {
                    if (Path.GetFileName(file) == FileName(created, Hash(stream)))
                        copies.Add(new NoteBackup(file, created, stream.Length));
                }
            }
            return copies.OrderByDescending(copy => copy.CreatedUtc).ToList();
        }

        internal byte[] Read(NoteBackup selected)
        {
            // Only open a path freshly enumerated in this note's own directory.
            NoteBackup copy = selected == null ? null : List().FirstOrDefault(item => item.Path == selected.Path);
            if (copy == null)
                throw new InvalidDataException(Ui.T("所选备份已更改、不存在或不属于当前笔记。",
                    "The selected backup has changed, is missing or belongs to another note."));
            DailyWorkStore.EnsureLocal(copy.Path);
            byte[] bytes = File.ReadAllBytes(copy.Path);
            if (Path.GetFileName(copy.Path) != FileName(copy.CreatedUtc, Hash(bytes)))
                throw new InvalidDataException(Ui.T("备份内容已更改。请选择其他版本。",
                    "The backup has changed. Choose another version."));
            return bytes;
        }

        internal void Save(byte[] bytes)
        {
            DailyWorkStore.EnsureLocal(directory);
            Directory.CreateDirectory(directory);
            var copies = List();
            DateTime created = DateTime.UtcNow;
            // The Windows clock can return the same timestamp for consecutive edits.
            if (copies.Count > 0 && created <= copies[0].CreatedUtc)
                created = copies[0].CreatedUtc.AddTicks(1);
            string destination = Path.Combine(directory, FileName(created, Hash(bytes)));
            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                File.Move(temporary, destination);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            foreach (var old in copies.Skip(Limit - 1))
            {
                DailyWorkStore.EnsureLocal(old.Path);
                File.Delete(old.Path);
            }
        }

        private string FileName(DateTime created, string digest)
        {
            string stamp = created.Ticks.ToString("D19", CultureInfo.InvariantCulture);
            string identity = Path.GetFileName(directory) + stamp + digest;
            return "dwe-" + stamp + "-" + Hash(Encoding.ASCII.GetBytes(identity)).Substring(0, 32) + ".bak";
        }

        private static string Hash(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes))
                return Hash(stream);
        }

        private static string Hash(Stream stream)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
