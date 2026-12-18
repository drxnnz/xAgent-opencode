using System;
using System.Collections.Generic;
using System.IO;

namespace XAgent.Core
{
    /// <summary>
    /// Reads every agent definition OpenCode can see: Markdown files under
    /// agent/ or agents/ and inline entries under "agents" (or legacy "agent")
    /// in any opencode.json(c). Nothing is cached on disk.
    /// </summary>
    public sealed class AgentRepository
    {
        private static readonly HashSet<string> Builtins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "build", "plan", "general", "explore", "compaction", "title", "summary"
        };

        private static readonly HashSet<string> HiddenBuiltins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "compaction", "title", "summary"
        };

        private readonly EnvironmentSnapshot _env;
        private readonly AppLog _log;
        private List<AgentRecord> _cache;

        public List<string> Warnings = new List<string>();

        public AgentRepository(EnvironmentSnapshot env, AppLog log)
        {
            _env = env;
            _log = log;
        }

        public EnvironmentSnapshot Environment { get { return _env; } }

        public void Refresh()
        {
            _cache = null;
        }

        public List<AgentRecord> Discover()
        {
            Warnings.Clear();

            List<AgentRecord> records = new List<AgentRecord>();

            for (int i = 0; i < _env.AgentDirectories.Count; i++)
            {
                AgentDirectoryInfo dir = _env.AgentDirectories[i];
                if (!Directory.Exists(dir.Path))
                    continue;

                string[] files;
                try
                {
                    files = Directory.GetFiles(dir.Path, "*.md", SearchOption.AllDirectories);
                }
                catch (Exception ex)
                {
                    Warnings.Add("Cannot scan " + dir.Path + ": " + ex.Message);
                    continue;
                }

                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int j = 0; j < files.Length; j++)
                {
                    try
                    {
                        AgentRecord record = ReadMarkdown(files[j], dir);
                        if (record != null)
                            records.Add(record);
                    }
                    catch (Exception ex)
                    {
                        Warnings.Add("Skipped " + files[j] + ": " + ex.Message);
                    }
                }
            }

            for (int i = 0; i < _env.ConfigFiles.Count; i++)
            {
                ConfigFileInfo cfg = _env.ConfigFiles[i];
                try
                {
                    ReadConfig(cfg, records);
                }
                catch (Exception ex)
                {
                    Warnings.Add("Skipped " + cfg.Path + ": " + ex.Message);
                }
            }

            // OpenCode's visible built-ins belong in the list even when there
            // is no file or config entry. If the user has an override, that
            // record already represents the agent.
            string[] visibleBuiltins = new string[] { "build", "plan", "general", "explore" };
            for (int i = 0; i < visibleBuiltins.Length; i++)
            {
                string id = visibleBuiltins[i];
                bool exists = false;
                for (int j = 0; j < records.Count; j++)
                {
                    if (string.Equals(records[j].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists)
                    continue;

                AgentRecord synthetic = new AgentRecord();
                synthetic.Id = id;
                synthetic.SourceKind = AgentSourceKind.BuiltinDefault;
                synthetic.SourceLabel = "opencode default";
                synthetic.Description = "Provided by OpenCode";
                synthetic.Builtin = true;
                synthetic.SourceExists = true;
                synthetic.Modified = DateTime.MinValue;
                records.Add(synthetic);
            }

            Dictionary<string, bool> configIds = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, bool> configDisabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < records.Count; i++)
            {
                AgentRecord record = records[i];
                if (record.IsConfig)
                {
                    configIds[record.Id] = true;
                    if (record.Disabled)
                        configDisabled[record.Id] = true;
                }
            }

            for (int i = 0; i < records.Count; i++)
            {
                AgentRecord record = records[i];
                if (HiddenBuiltins.Contains(record.Id))
                    record.Hidden = true;

                if (record.IsMarkdown)
                {
                    record.MergedWithConfig = configIds.ContainsKey(record.Id);
                    bool disabled;
                    if (configDisabled.TryGetValue(record.Id, out disabled))
                        record.DisabledByConfig = disabled;
                }
                if (!string.IsNullOrEmpty(_env.DefaultAgent)
                    && string.Equals(record.Id, _env.DefaultAgent, StringComparison.OrdinalIgnoreCase))
                {
                    record.IsDefault = true;
                }
            }

            records.Sort(delegate(AgentRecord a, AgentRecord b)
            {
                int c = string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                c = a.SourceKind.CompareTo(b.SourceKind);
                if (c != 0) return c;
                return string.Compare(a.SourcePath, b.SourcePath, AppPaths.PathComparison);
            });

            _cache = records;
            return new List<AgentRecord>(records);
        }

        public List<AgentRecord> All()
        {
            EnsureCache();
            return new List<AgentRecord>(_cache);
        }

        public List<AgentRecord> FindByName(string id)
        {
            EnsureCache();
            List<AgentRecord> matches = new List<AgentRecord>();
            for (int i = 0; i < _cache.Count; i++)
            {
                if (string.Equals(_cache[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    matches.Add(_cache[i]);
            }
            return matches;
        }

        /// <summary>
        /// Everything an install of this slug would touch: matching IDs and
        /// any Markdown file already sitting at the target path (its ID can
        /// differ when frontmatter overrides the file name).
        /// </summary>
        public List<AgentRecord> FindCollisions(string slug)
        {
            EnsureCache();
            string target = GetTargetPath(slug);
            List<AgentRecord> matches = new List<AgentRecord>();
            for (int i = 0; i < _cache.Count; i++)
            {
                AgentRecord record = _cache[i];
                bool idMatch = string.Equals(record.Id, slug, StringComparison.OrdinalIgnoreCase);
                bool pathMatch = record.IsMarkdown
                    && string.Equals(record.SourcePath, target, AppPaths.PathComparison);
                if (idMatch || pathMatch)
                    matches.Add(record);
            }
            return matches;
        }

        public string GetTargetPath(string slug)
        {
            return Path.Combine(_env.PrimaryAgentDir, slug + ".md");
        }

        private void EnsureCache()
        {
            if (_cache == null)
                Discover();
        }

        private AgentRecord ReadMarkdown(string path, AgentDirectoryInfo dir)
        {
            string text = File.ReadAllText(path);
            Dictionary<string, string> fields;
            string body;
            int permissionCount;
            ParseMarkdown(text, out fields, out body, out permissionCount);

            string relative = OpenCodeEnvironment.MakeRelative(dir.Path, path);
            if (relative.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(0, relative.Length - 3);
            relative = relative.Replace('\\', '/');

            string name;
            fields.TryGetValue("name", out name);
            string id = string.IsNullOrWhiteSpace(name) ? relative : name.Trim();

            AgentRecord record = new AgentRecord();
            record.Id = id;
            record.SourceKind = AgentSourceKind.MarkdownFile;
            record.SourcePath = path;
            record.SourceLabel = OpenCodeEnvironment.MakeRelative(dir.BaseDir, path);
            record.Description = Field(fields, "description");
            record.Mode = Field(fields, "mode");
            record.Model = Field(fields, "model");
            record.Steps = Field(fields, "steps");
            record.Disabled = BoolField(fields, "disabled");
            record.Hidden = BoolField(fields, "hidden");
            record.Builtin = Builtins.Contains(id);
            record.Managed = body.IndexOf("xagent:managed", StringComparison.OrdinalIgnoreCase) >= 0;
            record.PermissionCount = permissionCount;
            record.SourceExists = File.Exists(path);

            FileInfo info = new FileInfo(path);
            record.Size = info.Length;
            record.Modified = info.LastWriteTime;
            return record;
        }

        private void ReadConfig(ConfigFileInfo cfg, List<AgentRecord> records)
        {
            string text = File.ReadAllText(cfg.Path);
            JsoncDocument doc;
            string error;
            if (!JsoncDocument.TryParse(text, out doc, out error))
            {
                Warnings.Add("Invalid JSONC in " + cfg.Path + ": " + error);
                return;
            }

            ReadConfigContainer(cfg, doc.Root, "agents", records);
            ReadConfigContainer(cfg, doc.Root, "agent", records);
        }

        private void ReadConfigContainer(ConfigFileInfo cfg, JsonNode root, string containerName, List<AgentRecord> records)
        {
            JsonMember container = root.FindMember(containerName);
            if (container == null || container.Value.Kind != JsonKind.Object)
                return;

            for (int i = 0; i < container.Value.Members.Count; i++)
            {
                JsonMember entry = container.Value.Members[i];
                if (entry.Value.Kind != JsonKind.Object)
                    continue;

                AgentRecord record = new AgentRecord();
                record.Id = entry.Key;
                record.SourceKind = AgentSourceKind.ConfigEntry;
                record.SourcePath = cfg.Path;
                record.SourceLabel = Path.GetFileName(cfg.Path);
                record.ConfigContainer = containerName;
                record.Description = entry.Value.GetString("description", "");
                record.Mode = entry.Value.GetString("mode", "");
                record.Model = ReadModel(entry.Value);
                record.Steps = ReadScalar(entry.Value, "steps");
                record.Disabled = entry.Value.GetBool("disabled", false);
                record.Hidden = entry.Value.GetBool("hidden", false);
                record.Builtin = Builtins.Contains(record.Id);
                record.Managed = false;

                JsonMember permissions = entry.Value.FindMember("permissions");
                if (permissions != null && permissions.Value.Kind == JsonKind.Array)
                    record.PermissionCount = permissions.Value.Items.Count;

                FileInfo info = new FileInfo(cfg.Path);
                record.Size = info.Length;
                record.Modified = info.LastWriteTime;
                records.Add(record);
            }
        }

        private static string ReadModel(JsonNode node)
        {
            JsonMember member = node.FindMember("model");
            if (member == null)
                return "";

            if (member.Value.Kind == JsonKind.String)
                return member.Value.StringValue;

            if (member.Value.Kind == JsonKind.Object)
            {
                string provider = member.Value.GetString("providerID", "");
                string model = member.Value.GetString("model", "");
                string variant = member.Value.GetString("variant", "");
                if (provider.Length > 0 && model.Length > 0)
                    return provider + "/" + model + (variant.Length > 0 ? "#" + variant : "");
                if (model.Length > 0)
                    return model;
            }
            return "";
        }

        private static string ReadScalar(JsonNode node, string key)
        {
            JsonMember member = node.FindMember(key);
            if (member == null)
                return "";
            if (member.Value.Kind == JsonKind.Number || member.Value.Kind == JsonKind.String)
                return member.Value.StringValue;
            return "";
        }

        private static string Field(Dictionary<string, string> fields, string key)
        {
            string value;
            return fields.TryGetValue(key, out value) ? value : "";
        }

        private static bool BoolField(Dictionary<string, string> fields, string key)
        {
            string value;
            if (!fields.TryGetValue(key, out value))
                return false;
            value = value.Trim().ToLowerInvariant();
            return value == "true" || value == "yes" || value == "1" || value == "on";
        }

        /// <summary>
        /// Minimal YAML frontmatter reader. Handles flat scalars, block scalars
        /// (>, |) and counts permission list entries. The Markdown body is kept
        /// verbatim.
        /// </summary>
        public static void ParseMarkdown(string text, out Dictionary<string, string> fields, out string body, out int permissionCount)
        {
            fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            permissionCount = 0;
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');

            if (lines.Length == 0 || lines[0].Trim() != "---")
            {
                body = text;
                return;
            }

            int end = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "---")
                {
                    end = i;
                    break;
                }
            }

            if (end < 0)
            {
                body = text;
                return;
            }

            for (int i = 1; i < end; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#"))
                    continue;

                if (trimmed.StartsWith("- "))
                {
                    if (trimmed.IndexOf("action:", StringComparison.OrdinalIgnoreCase) >= 0)
                        permissionCount++;
                    continue;
                }

                if (line.Length > 0 && char.IsWhiteSpace(line[0]))
                    continue;

                int colon = line.IndexOf(':');
                if (colon <= 0)
                    continue;

                string key = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();

                if (value == ">" || value == "|" || value == ">-" || value == "|-")
                {
                    bool fold = value.StartsWith(">");
                    List<string> block = new List<string>();
                    int j = i + 1;
                    while (j < end)
                    {
                        string next = lines[j];
                        if (next.Length > 0 && !char.IsWhiteSpace(next[0]))
                            break;
                        block.Add(next.Trim());
                        j++;
                    }
                    while (block.Count > 0 && block[0].Length == 0) block.RemoveAt(0);
                    while (block.Count > 0 && block[block.Count - 1].Length == 0) block.RemoveAt(block.Count - 1);
                    fields[key] = fold ? string.Join(" ", block.ToArray()) : string.Join("\n", block.ToArray());
                    i = j - 1;
                    continue;
                }

                fields[key] = Unquote(value);
            }

            body = string.Join("\n", lines, end + 1, lines.Length - end - 1);
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2)
            {
                if ((value[0] == '"' && value[value.Length - 1] == '"')
                    || (value[0] == '\'' && value[value.Length - 1] == '\''))
                    return value.Substring(1, value.Length - 2);
            }
            return value;
        }
    }
}
