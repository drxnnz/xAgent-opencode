using System;
using System.Collections.Generic;
using System.IO;

namespace XAgent.Core
{
    /// <summary>
    /// Finds OpenCode's config and agent locations without assuming one fixed
    /// layout. Global roots, project roots, both agent/ and agents/ and both
    /// opencode.json and opencode.jsonc are considered.
    /// </summary>
    public static class OpenCodeEnvironment
    {
        public static EnvironmentSnapshot Discover(string cwd, string agentDirOverride)
        {
            EnvironmentSnapshot snapshot = new EnvironmentSnapshot();
            List<RootInfo> roots = new List<RootInfo>();
            HashSet<string> seen = new HashSet<string>(AppPaths.PathComparer);

            string explicitDir = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_DIR");
            bool explicitSet = !string.IsNullOrWhiteSpace(explicitDir);
            AddRoot(roots, seen, explicitDir, "OPENCODE_CONFIG_DIR", "global", true);

            // An explicit OPENCODE_CONFIG_DIR is authoritative for global
            // config. Without it, probe the usual locations in order.
            string profile = AppPaths.UserProfile;
            if (!explicitSet)
            {
                string xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                if (!string.IsNullOrWhiteSpace(xdg))
                    AddRoot(roots, seen, Path.Combine(xdg, "opencode"), "XDG_CONFIG_HOME", "global", false);

                AddRoot(roots, seen, Path.Combine(profile, ".config", "opencode"), "user config", "global", false);

                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrWhiteSpace(appData))
                    AddRoot(roots, seen, Path.Combine(appData, "opencode"), "APPDATA", "global", false);

                AddRoot(roots, seen, Path.Combine(profile, ".opencode"), "legacy", "legacy", false);
            }

            // Project roots, farthest first so nearer project config wins when
            // values are merged later.
            List<string> projectBases = new List<string>();
            string current = string.IsNullOrWhiteSpace(cwd) ? Directory.GetCurrentDirectory() : cwd;
            current = Path.GetFullPath(current);
            while (!string.IsNullOrEmpty(current))
            {
                bool hasOpenCodeDir = Directory.Exists(Path.Combine(current, ".opencode"));
                bool hasConfig = File.Exists(Path.Combine(current, "opencode.jsonc"))
                    || File.Exists(Path.Combine(current, "opencode.json"));
                if (hasOpenCodeDir || hasConfig)
                    projectBases.Add(current);

                DirectoryInfo parent = Directory.GetParent(current);
                if (parent == null)
                    break;
                current = parent.FullName;
            }
            projectBases.Reverse();
            for (int i = 0; i < projectBases.Count; i++)
                AddRoot(roots, seen, projectBases[i], "project", "project", true);

            bool hasLegacy = false;
            for (int i = 0; i < roots.Count; i++)
            {
                if (roots[i].Scope == "legacy" && roots[i].Exists)
                    hasLegacy = true;
            }

            for (int i = 0; i < roots.Count; i++)
            {
                RootInfo root = roots[i];
                snapshot.Roots.Add(root);
                if (!root.Exists)
                    continue;

                if (root.Scope == "project")
                {
                    AddConfig(snapshot, Path.Combine(root.BaseDir, "opencode.jsonc"), root.BaseDir, "project");
                    AddConfig(snapshot, Path.Combine(root.BaseDir, "opencode.json"), root.BaseDir, "project");
                    AddConfig(snapshot, Path.Combine(root.BaseDir, ".opencode", "opencode.jsonc"), root.BaseDir, "project");
                    AddConfig(snapshot, Path.Combine(root.BaseDir, ".opencode", "opencode.json"), root.BaseDir, "project");

                    AddAgentDir(snapshot, Path.Combine(root.BaseDir, ".opencode", "agents"), root.BaseDir, "project");
                    AddAgentDir(snapshot, Path.Combine(root.BaseDir, ".opencode", "agent"), root.BaseDir, "project");
                }
                else
                {
                    AddConfig(snapshot, Path.Combine(root.BaseDir, "opencode.jsonc"), root.BaseDir, root.Scope);
                    AddConfig(snapshot, Path.Combine(root.BaseDir, "opencode.json"), root.BaseDir, root.Scope);

                    AddAgentDir(snapshot, Path.Combine(root.BaseDir, "agents"), root.BaseDir, root.Scope);
                    AddAgentDir(snapshot, Path.Combine(root.BaseDir, "agent"), root.BaseDir, root.Scope);
                }
            }

            // Custom agent directory from settings (still discovered read-only
            // until it exists).
            string overrideDir = AppPaths.Expand(agentDirOverride);
            if (!string.IsNullOrWhiteSpace(overrideDir))
            {
                try { overrideDir = Path.GetFullPath(overrideDir); }
                catch
                {
                    snapshot.Warnings.Add("Invalid agent directory override: " + agentDirOverride);
                    overrideDir = "";
                }
            }
            if (!string.IsNullOrWhiteSpace(overrideDir) && Directory.Exists(overrideDir))
            {
                AgentDirectoryInfo info = new AgentDirectoryInfo();
                info.Path = overrideDir;
                info.BaseDir = overrideDir;
                info.Scope = "custom";
                info.SourceLabel = "custom";
                snapshot.AgentDirectories.Add(info);
            }

            string primary = FindPrimaryConfigDir(roots, snapshot);
            snapshot.PrimaryConfigDir = primary;

            if (!string.IsNullOrWhiteSpace(overrideDir))
                snapshot.PrimaryAgentDir = overrideDir;
            else
                snapshot.PrimaryAgentDir = FindPrimaryAgentDir(primary);

            snapshot.PrimaryAgentDir = TrimDir(snapshot.PrimaryAgentDir);

            LoadConfigSummary(snapshot);

            if (hasLegacy)
                snapshot.Warnings.Add("Legacy ~/.opencode detected. OpenCode V2 may not read entries stored there.");

            WarnAboutDuplicateConfigs(snapshot);

            bool anyAgentDir = false;
            for (int i = 0; i < snapshot.AgentDirectories.Count; i++)
                anyAgentDir = true;
            if (!anyAgentDir)
                snapshot.Warnings.Add("No agent directory found. XAgent will create " + snapshot.PrimaryAgentDir + ".");

            return snapshot;
        }

        private static void AddRoot(List<RootInfo> roots, HashSet<string> seen, string path, string label, string scope, bool includeWhenMissing)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            string full;
            try { full = TrimDir(Path.GetFullPath(AppPaths.Expand(path))); }
            catch { return; }

            if (!seen.Add(full))
                return;

            bool exists = Directory.Exists(full);
            if (!exists && !includeWhenMissing)
                return;

            RootInfo info = new RootInfo();
            info.BaseDir = full;
            info.Label = label;
            info.Scope = scope;
            info.Exists = exists;
            roots.Add(info);
        }

        private static void AddConfig(EnvironmentSnapshot snapshot, string path, string baseDir, string scope)
        {
            if (!File.Exists(path))
                return;

            for (int i = 0; i < snapshot.ConfigFiles.Count; i++)
            {
                if (string.Equals(snapshot.ConfigFiles[i].Path, path, AppPaths.PathComparison))
                    return;
            }

            ConfigFileInfo info = new ConfigFileInfo();
            info.Path = path;
            info.BaseDir = baseDir;
            info.Scope = scope;
            snapshot.ConfigFiles.Add(info);
        }

        private static void AddAgentDir(EnvironmentSnapshot snapshot, string path, string baseDir, string scope)
        {
            if (!Directory.Exists(path))
                return;

            for (int i = 0; i < snapshot.AgentDirectories.Count; i++)
            {
                if (string.Equals(snapshot.AgentDirectories[i].Path, path, AppPaths.PathComparison))
                    return;
            }

            AgentDirectoryInfo info = new AgentDirectoryInfo();
            info.Path = path;
            info.BaseDir = baseDir;
            info.Scope = scope;
            info.SourceLabel = MakeRelative(baseDir, path);
            snapshot.AgentDirectories.Add(info);
        }

        private static string FindPrimaryConfigDir(List<RootInfo> roots, EnvironmentSnapshot snapshot)
        {
            string explicitDir = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_DIR");
            if (!string.IsNullOrWhiteSpace(explicitDir))
            {
                try { return TrimDir(Path.GetFullPath(AppPaths.Expand(explicitDir))); }
                catch { }
            }

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < roots.Count; i++)
                {
                    RootInfo root = roots[i];
                    if (root.Scope == "project")
                        continue;
                    if (pass == 0 && root.Scope == "legacy")
                        continue;
                    if (root.Exists && HasConfigOrAgents(root.BaseDir, snapshot))
                        return root.BaseDir;
                }
            }

            return DefaultConfigDir(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"), AppPaths.UserProfile);
        }

        /// <summary>Where OpenCode's global config lives when nothing exists yet.</summary>
        internal static string DefaultConfigDir(string xdgConfig, string profile)
        {
            string xdg = AppPaths.Expand(xdgConfig ?? "");
            if (!string.IsNullOrWhiteSpace(xdg) && Path.IsPathRooted(xdg))
                return Path.Combine(xdg, "opencode");
            return Path.Combine(profile, ".config", "opencode");
        }

        private static bool HasConfigOrAgents(string dir, EnvironmentSnapshot snapshot)
        {
            if (File.Exists(Path.Combine(dir, "opencode.jsonc")) || File.Exists(Path.Combine(dir, "opencode.json")))
                return true;
            if (Directory.Exists(Path.Combine(dir, "agents")) || Directory.Exists(Path.Combine(dir, "agent")))
                return true;

            for (int i = 0; i < snapshot.ConfigFiles.Count; i++)
            {
                if (IsUnder(dir, snapshot.ConfigFiles[i].Path))
                    return true;
            }
            for (int i = 0; i < snapshot.AgentDirectories.Count; i++)
            {
                if (IsUnder(dir, snapshot.AgentDirectories[i].Path))
                    return true;
            }
            return false;
        }

        private static string FindPrimaryAgentDir(string primaryConfigDir)
        {
            string agents = Path.Combine(primaryConfigDir, "agents");
            if (Directory.Exists(agents))
                return agents;

            string agent = Path.Combine(primaryConfigDir, "agent");
            if (Directory.Exists(agent))
                return agent;

            return agents;
        }

        private static void LoadConfigSummary(EnvironmentSnapshot snapshot)
        {
            for (int i = 0; i < snapshot.ConfigFiles.Count; i++)
            {
                ConfigFileInfo info = snapshot.ConfigFiles[i];
                string text;
                try { text = File.ReadAllText(info.Path); }
                catch (Exception ex)
                {
                    snapshot.Warnings.Add("Cannot read " + info.Path + ": " + ex.Message);
                    continue;
                }

                JsoncDocument doc;
                string error;
                if (!JsoncDocument.TryParse(text, out doc, out error))
                {
                    snapshot.Warnings.Add("Invalid JSONC in " + info.Path + ": " + error);
                    continue;
                }

                JsonNode root = doc.Root;
                string defaultAgent = root.GetString("default_agent", "");
                if (!string.IsNullOrWhiteSpace(defaultAgent))
                    snapshot.DefaultAgent = defaultAgent;

                AddInstructions(snapshot, root, info.BaseDir);
            }
        }

        private static void AddInstructions(EnvironmentSnapshot snapshot, JsonNode root, string baseDir)
        {
            JsonMember member = root.FindMember("instructions");
            if (member == null)
                return;

            List<string> raw = new List<string>();
            if (member.Value.Kind == JsonKind.Array)
            {
                for (int i = 0; i < member.Value.Items.Count; i++)
                {
                    if (member.Value.Items[i].Kind == JsonKind.String)
                        raw.Add(member.Value.Items[i].StringValue);
                }
            }
            else if (member.Value.Kind == JsonKind.String)
            {
                raw.Add(member.Value.StringValue);
            }

            for (int i = 0; i < raw.Count; i++)
            {
                string value = AppPaths.Expand(raw[i]);
                if (!Path.IsPathRooted(value))
                    value = Path.Combine(baseDir, value);
                try { value = Path.GetFullPath(value); } catch { }

                bool exists = false;
                for (int j = 0; j < snapshot.InstructionFiles.Count; j++)
                {
                    if (string.Equals(snapshot.InstructionFiles[j], value, AppPaths.PathComparison))
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                    snapshot.InstructionFiles.Add(value);
            }
        }

        private static void WarnAboutDuplicateConfigs(EnvironmentSnapshot snapshot)
        {
            HashSet<string> warned = new HashSet<string>(AppPaths.PathComparer);
            for (int i = 0; i < snapshot.ConfigFiles.Count; i++)
            {
                string dir = Path.GetDirectoryName(snapshot.ConfigFiles[i].Path);
                if (!warned.Add(dir))
                    continue;

                bool json = File.Exists(Path.Combine(dir, "opencode.json"));
                bool jsonc = File.Exists(Path.Combine(dir, "opencode.jsonc"));
                if (json && jsonc)
                    snapshot.Warnings.Add("Both opencode.json and opencode.jsonc exist in " + dir + "; keep only one to avoid ambiguity.");
            }
        }

        public static string MakeRelative(string baseDir, string path)
        {
            try
            {
                string fullBase = Path.GetFullPath(baseDir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                string fullPath = Path.GetFullPath(path);
                if (fullPath.StartsWith(fullBase, AppPaths.PathComparison))
                    return fullPath.Substring(fullBase.Length).Replace('\\', '/');
                return Path.GetFileName(fullPath);
            }
            catch
            {
                return path;
            }
        }

        public static bool IsUnder(string dir, string path)
        {
            try
            {
                string fullDir = Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                string fullPath = Path.GetFullPath(path);
                return fullPath.StartsWith(fullDir, AppPaths.PathComparison);
            }
            catch
            {
                return false;
            }
        }

        private static string TrimDir(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            string full = Path.GetFullPath(path);
            if (AppPaths.IsWindows)
            {
                // Keep a drive root like C:\ intact.
                if (full.Length > 3)
                    full = full.TrimEnd('\\', '/');
            }
            else
            {
                // Keep / intact.
                if (full.Length > 1)
                    full = full.TrimEnd('/');
            }
            return full;
        }
    }
}
