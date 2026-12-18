using System;
using System.Collections.Generic;
using System.IO;

namespace XAgent.Core
{
    /// <summary>
    /// Backup and delete operations over agent definitions. Config edits are
    /// span edits validated before writing; a failure leaves the config file
    /// untouched.
    /// </summary>
    public static class AgentOperations
    {
        public static OperationResult Backup(IList<AgentRecord> records, BackupService backups, AppLog log)
        {
            OperationResult result = new OperationResult();
            if (records == null || records.Count == 0)
            {
                result.Fail("Nothing selected.");
                return result;
            }

            Dictionary<string, List<AgentRecord>> byPath = GroupByPath(records);
            foreach (KeyValuePair<string, List<AgentRecord>> pair in byPath)
            {
                try
                {
                    string ids = JoinIds(pair.Value);
                    string kind = pair.Value[0].IsConfig ? "config" : "agent-file";
                    BackupEntry entry = backups.CreateBackup(pair.Key, ids, "manual", kind);
                    result.Add("Backed up " + entry.DisplayName + " (" + ids + ")");
                }
                catch (Exception ex)
                {
                    result.Fail("Backup failed for " + pair.Key + ": " + ex.Message);
                }
            }

            return result;
        }

        public static OperationResult Delete(IList<AgentRecord> records, DeleteMode mode, BackupService backups, AppLog log)
        {
            return Delete(records, mode, backups, log, null);
        }

        /// <summary>
        /// Deletes definitions. When <paramref name="createdBackups"/> is given,
        /// every backup made along the way is recorded so a caller can roll
        /// back a later failure.
        /// </summary>
        public static OperationResult Delete(IList<AgentRecord> records, DeleteMode mode, BackupService backups, AppLog log, List<BackupEntry> createdBackups)
        {
            OperationResult result = new OperationResult();
            if (records == null || records.Count == 0)
            {
                result.Fail("Nothing selected.");
                return result;
            }

            // Config entries first: these are the edits worth validating before
            // any file is removed.
            Dictionary<string, List<AgentRecord>> configs = new Dictionary<string, List<AgentRecord>>(AppPaths.PathComparer);
            List<AgentRecord> files = new List<AgentRecord>();
            for (int i = 0; i < records.Count; i++)
            {
                AgentRecord record = records[i];
                if (record.IsConfig)
                {
                    List<AgentRecord> list;
                    if (!configs.TryGetValue(record.SourcePath, out list))
                    {
                        list = new List<AgentRecord>();
                        configs[record.SourcePath] = list;
                    }
                    list.Add(record);
                }
                else
                {
                    files.Add(record);
                }
            }

            foreach (KeyValuePair<string, List<AgentRecord>> pair in configs)
            {
                DeleteConfigEntries(pair.Key, pair.Value, mode, backups, result, createdBackups, log);
            }

            HashSet<string> seenFiles = new HashSet<string>(AppPaths.PathComparer);
            for (int i = 0; i < files.Count; i++)
            {
                AgentRecord record = files[i];
                if (!seenFiles.Add(record.SourcePath))
                    continue;

                try
                {
                    if (mode == DeleteMode.WithBackup && File.Exists(record.SourcePath))
                    {
                        BackupEntry backup = backups.CreateBackup(record.SourcePath, record.Id, "delete", "agent-file");
                        if (createdBackups != null)
                            createdBackups.Add(backup);
                    }

                    if (File.Exists(record.SourcePath))
                    {
                        File.Delete(record.SourcePath);
                        result.Add("Deleted " + record.SourceLabel + " (" + record.Id + ")");
                    }
                    else
                    {
                        result.Add("Already gone: " + record.SourcePath);
                    }
                }
                catch (Exception ex)
                {
                    result.Fail("Delete failed for " + record.SourcePath + ": " + ex.Message);
                }
            }

            return result;
        }

        private static void DeleteConfigEntries(string path, List<AgentRecord> records, DeleteMode mode, BackupService backups, OperationResult result, List<BackupEntry> createdBackups, AppLog log)
        {
            try
            {
                if (!File.Exists(path))
                {
                    result.Fail("Config not found: " + path);
                    return;
                }

                TextFile file = TextFile.Read(path);
                string text = file.Text;

                if (mode == DeleteMode.WithBackup)
                {
                    string ids = JoinIds(records);
                    BackupEntry backup = backups.CreateBackup(path, ids, "delete", "config");
                    if (createdBackups != null)
                        createdBackups.Add(backup);
                }

                int removed = 0;
                for (int i = 0; i < records.Count; i++)
                {
                    AgentRecord record = records[i];
                    JsoncDocument doc = JsoncDocument.Parse(text);
                    JsonNode container = FindContainer(doc.Root, record.ConfigContainer);
                    if (container == null)
                    {
                        result.Fail("Container '" + record.ConfigContainer + "' not found in " + Path.GetFileName(path) + ".");
                        continue;
                    }

                    JsonMember member = FindMember(container, record.Id);
                    if (member == null)
                    {
                        result.Fail("Agent '" + record.Id + "' not found in " + Path.GetFileName(path) + " (already removed?).");
                        continue;
                    }

                    text = doc.RemoveMember(container, member.Key);
                    removed++;
                }

                if (removed > 0)
                {
                    JsoncDocument.Parse(text); // final validation
                    TextFile.WriteAtomic(path, text, file.Encoding, file.HasBom);
                    result.Add("Removed " + removed + " config entr" + (removed == 1 ? "y" : "ies") + " from " + Path.GetFileName(path));
                }
            }
            catch (Exception ex)
            {
                result.Fail("Config edit failed for " + path + ": " + ex.Message);
            }
        }

        private static JsonNode FindContainer(JsonNode root, string preferred)
        {
            if (!string.IsNullOrEmpty(preferred))
            {
                JsonMember member = root.FindMember(preferred);
                if (member != null && member.Value.Kind == JsonKind.Object)
                    return member.Value;
                return null;
            }

            JsonMember agents = root.FindMember("agents");
            if (agents != null && agents.Value.Kind == JsonKind.Object)
                return agents.Value;

            JsonMember agent = root.FindMember("agent");
            if (agent != null && agent.Value.Kind == JsonKind.Object)
                return agent.Value;

            return null;
        }

        private static JsonMember FindMember(JsonNode container, string key)
        {
            JsonMember exact = container.FindMember(key);
            if (exact != null)
                return exact;

            for (int i = 0; i < container.Members.Count; i++)
            {
                if (string.Equals(container.Members[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    return container.Members[i];
            }
            return null;
        }

        private static Dictionary<string, List<AgentRecord>> GroupByPath(IList<AgentRecord> records)
        {
            Dictionary<string, List<AgentRecord>> map = new Dictionary<string, List<AgentRecord>>(AppPaths.PathComparer);
            for (int i = 0; i < records.Count; i++)
            {
                AgentRecord record = records[i];
                List<AgentRecord> list;
                if (!map.TryGetValue(record.SourcePath, out list))
                {
                    list = new List<AgentRecord>();
                    map[record.SourcePath] = list;
                }
                list.Add(record);
            }
            return map;
        }

        private static string JoinIds(IList<AgentRecord> records)
        {
            List<string> ids = new List<string>();
            for (int i = 0; i < records.Count; i++)
            {
                if (!ids.Contains(records[i].Id))
                    ids.Add(records[i].Id);
            }
            return string.Join(", ", ids.ToArray());
        }
    }
}
