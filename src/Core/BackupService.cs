using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace XAgent.Core
{
    /// <summary>
    /// Timestamped, self-describing backups stored outside the OpenCode config
    /// tree. Each backup is a directory with meta.json and a payload copy, so a
    /// restore never depends on the current state of the original file.
    /// </summary>
    public sealed class BackupService
    {
        private readonly string _root;
        private readonly AppLog _log;
        private readonly string _toolVersion;

        public BackupService(string root, AppLog log, string toolVersion)
        {
            _root = root;
            _log = log;
            _toolVersion = toolVersion;
        }

        public string Root { get { return _root; } }

        public BackupEntry CreateBackup(string originalPath, string agentIds, string reason, string kind)
        {
            if (!File.Exists(originalPath))
                throw new FileNotFoundException("Nothing to back up.", originalPath);

            Directory.CreateDirectory(_root);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string slug = SafeSlug(agentIds);
            string dirName = stamp + "_" + slug + "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
            string dir = Path.Combine(_root, dirName);
            string payloadDir = Path.Combine(dir, "payload");
            Directory.CreateDirectory(payloadDir);

            string payloadName = Path.GetFileName(originalPath);
            string payload = Path.Combine(payloadDir, payloadName);
            File.Copy(originalPath, payload, true);

            string meta =
                "{\n" +
                "  \"agentIds\": " + Json.Quote(agentIds ?? "") + ",\n" +
                "  \"originalPath\": " + Json.Quote(originalPath) + ",\n" +
                "  \"reason\": " + Json.Quote(reason ?? "") + ",\n" +
                "  \"kind\": " + Json.Quote(kind ?? "") + ",\n" +
                "  \"createdUtc\": " + Json.Quote(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)) + ",\n" +
                "  \"toolVersion\": " + Json.Quote(_toolVersion ?? "") + ",\n" +
                "  \"payloadFile\": " + Json.Quote(payloadName) + "\n" +
                "}\n";
            TextFile.WriteAtomic(Path.Combine(dir, "meta.json"), meta);

            if (_log != null)
                _log.Info("Backup created: " + dirName + " (" + payloadName + ")");

            BackupEntry entry = new BackupEntry();
            entry.Directory = dir;
            entry.AgentIds = agentIds ?? "";
            entry.OriginalPath = originalPath;
            entry.Reason = reason ?? "";
            entry.Kind = kind ?? "";
            entry.CreatedUtc = DateTime.UtcNow;
            entry.PayloadPath = payload;
            entry.Size = new FileInfo(payload).Length;
            entry.ToolVersion = _toolVersion ?? "";
            return entry;
        }

        public List<BackupEntry> List()
        {
            List<BackupEntry> entries = new List<BackupEntry>();
            if (!Directory.Exists(_root))
                return entries;

            string[] dirs;
            try { dirs = Directory.GetDirectories(_root); }
            catch { return entries; }

            for (int i = 0; i < dirs.Length; i++)
            {
                try
                {
                    BackupEntry entry = ReadEntry(dirs[i]);
                    if (entry != null)
                        entries.Add(entry);
                }
                catch
                {
                    // Incomplete backup directory: ignore rather than fail the list.
                }
            }

            entries.Sort(delegate(BackupEntry a, BackupEntry b)
            {
                return b.CreatedUtc.CompareTo(a.CreatedUtc);
            });
            return entries;
        }

        private BackupEntry ReadEntry(string dir)
        {
            string metaPath = Path.Combine(dir, "meta.json");
            if (!File.Exists(metaPath))
                return null;

            JsoncDocument doc = JsoncDocument.Parse(File.ReadAllText(metaPath));
            JsonNode root = doc.Root;

            BackupEntry entry = new BackupEntry();
            entry.Directory = dir;
            entry.AgentIds = root.GetString("agentIds", "");
            entry.OriginalPath = root.GetString("originalPath", "");
            entry.Reason = root.GetString("reason", "");
            entry.Kind = root.GetString("kind", "");
            entry.ToolVersion = root.GetString("toolVersion", "");

            string created = root.GetString("createdUtc", "");
            DateTime parsed;
            if (DateTime.TryParse(created, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed))
                entry.CreatedUtc = parsed.ToUniversalTime();
            else
                entry.CreatedUtc = Directory.GetLastWriteTimeUtc(dir);

            string payloadFile = root.GetString("payloadFile", "");
            string payload = Path.Combine(dir, "payload", payloadFile);
            if (!File.Exists(payload))
            {
                string payloadDir = Path.Combine(dir, "payload");
                if (Directory.Exists(payloadDir))
                {
                    string[] files = Directory.GetFiles(payloadDir);
                    if (files.Length > 0)
                        payload = files[0];
                }
            }

            if (!File.Exists(payload))
                return null;

            entry.PayloadPath = payload;
            entry.Size = new FileInfo(payload).Length;
            return entry;
        }

        public void Restore(BackupEntry entry)
        {
            if (entry == null || !File.Exists(entry.PayloadPath))
                throw new InvalidOperationException("Backup payload is missing.");
            if (string.IsNullOrWhiteSpace(entry.OriginalPath))
                throw new InvalidOperationException("Backup does not record an original path.");

            if (File.Exists(entry.OriginalPath))
            {
                CreateBackup(entry.OriginalPath, entry.AgentIds, "pre-restore", entry.Kind);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(entry.OriginalPath)));
            CopyAtomic(entry.PayloadPath, entry.OriginalPath);

            if (_log != null)
                _log.Info("Restored backup into " + entry.OriginalPath);
        }

        public void Delete(BackupEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Directory))
                return;
            if (Directory.Exists(entry.Directory))
                Directory.Delete(entry.Directory, true);

            if (_log != null)
                _log.Info("Backup deleted: " + Path.GetFileName(entry.Directory));
        }

        /// <summary>Deletes backups older than N days. Zero or less keeps them forever.</summary>
        public int Prune(int days)
        {
            if (days <= 0)
                return 0;

            int deleted = 0;
            DateTime cutoff = DateTime.UtcNow.AddDays(-days);
            List<BackupEntry> entries = List();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].CreatedUtc < cutoff)
                {
                    try
                    {
                        Delete(entries[i]);
                        deleted++;
                    }
                    catch
                    {
                    }
                }
            }
            return deleted;
        }

        private static void CopyAtomic(string source, string target)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(target));
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir, Path.GetFileName(target) + ".xagent-restore-" + Guid.NewGuid().ToString("N"));

            try
            {
                using (FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (FileStream output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        output.Write(buffer, 0, read);
                    output.Flush(true);
                }

                if (File.Exists(target))
                    File.Replace(temp, target, null);
                else
                    File.Move(temp, target);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); } catch { }
                }
            }
        }

        private static string SafeSlug(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "agent";

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < value.Length && sb.Length < 32; i++)
            {
                char c = char.ToLowerInvariant(value[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-')
                    sb.Append(c);
                else if (c == ',' || c == ' ' || c == '_')
                    sb.Append('-');
            }
            string result = sb.ToString().Trim('-');
            return result.Length == 0 ? "agent" : result;
        }
    }
}
