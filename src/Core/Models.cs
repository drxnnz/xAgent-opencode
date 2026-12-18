using System;
using System.Collections.Generic;

namespace XAgent.Core
{
    public enum AgentSourceKind
    {
        MarkdownFile,
        ConfigEntry,
        BuiltinDefault
    }

    public enum DeleteMode
    {
        WithBackup,
        Permanent
    }

    public enum PermissionPreset
    {
        Inherit,
        Trusted,
        Strict
    }

    public sealed class AgentRecord
    {
        public string Id = "";
        public AgentSourceKind SourceKind;
        public string SourcePath = "";
        public string SourceLabel = "";
        public string ConfigContainer = "";
        public string Description = "";
        public string Mode = "";
        public string Model = "";
        public string Steps = "";
        public bool Disabled;
        public bool DisabledByConfig;
        public bool Hidden;
        public bool Builtin;
        public bool IsDefault;
        public bool Managed;
        public bool MergedWithConfig;
        public bool SourceExists = true;
        public int PermissionCount;
        public long Size;
        public DateTime Modified;

        public bool IsMarkdown { get { return SourceKind == AgentSourceKind.MarkdownFile; } }
        public bool IsConfig { get { return SourceKind == AgentSourceKind.ConfigEntry; } }
        public bool IsBuiltinDefault { get { return SourceKind == AgentSourceKind.BuiltinDefault; } }
        public bool EffectiveDisabled { get { return Disabled || DisabledByConfig; } }

        public string SelectionKey
        {
            get
            {
                return SourcePath + "|" + SourceKind + "|" + (ConfigContainer ?? "") + "|" + Id;
            }
        }

        public string SourceShort
        {
            get
            {
                if (SourceKind == AgentSourceKind.BuiltinDefault)
                    return "opencode default";
                if (SourceKind == AgentSourceKind.ConfigEntry)
                    return System.IO.Path.GetFileName(SourcePath) + " \u00b7 " + (ConfigContainer.Length > 0 ? ConfigContainer : "config");
                return SourceLabel;
            }
        }

        public string StatusLabel
        {
            get
            {
                if (IsBuiltinDefault) return "built-in";
                if (!SourceExists) return "unknown";
                if (EffectiveDisabled) return "disabled";
                if (IsDefault) return "default";
                if (Hidden) return "hidden";
                if (Builtin) return "override";
                if (IsConfig) return "inline";
                if (MergedWithConfig) return "override";
                return "active";
            }
        }

        /// <summary>
        /// Whether OpenCode's primary-agent picker can show this agent.
        /// Null means the definition does not say (for example a built-in).
        /// </summary>
        public bool? InPicker
        {
            get
            {
                if (IsBuiltinDefault || !SourceExists)
                    return null;
                if (EffectiveDisabled || Hidden)
                    return false;
                if (string.Equals(Mode, "subagent", StringComparison.OrdinalIgnoreCase))
                    return false;
                if (string.Equals(Mode, "primary", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Mode, "all", StringComparison.OrdinalIgnoreCase))
                    return true;
                return null;
            }
        }

        public string PickerLabel
        {
            get
            {
                bool? value = InPicker;
                if (!value.HasValue)
                    return "unknown";
                return value.Value ? "yes" : "no";
            }
        }

        public string OriginLabel
        {
            get
            {
                if (IsBuiltinDefault) return "opencode";
                if (!SourceExists) return "unknown";
                if (IsConfig) return Builtin ? "built-in" : "inline";
                return "markdown";
            }
        }

        public string ModeLabel
        {
            get { return string.IsNullOrEmpty(Mode) ? "unknown" : Mode; }
        }

        public string ModelLabel
        {
            get { return string.IsNullOrEmpty(Model) ? "(inherit)" : Model; }
        }
    }

    public sealed class RootInfo
    {
        public string BaseDir = "";
        public string Label = "";
        public string Scope = "global"; // global | project | legacy
        public bool Exists;
    }

    public sealed class AgentDirectoryInfo
    {
        public string Path = "";
        public string BaseDir = "";
        public string Scope = "global";
        public string SourceLabel = "";
    }

    public sealed class ConfigFileInfo
    {
        public string Path = "";
        public string BaseDir = "";
        public string Scope = "global";
    }

    public sealed class EnvironmentSnapshot
    {
        public List<RootInfo> Roots = new List<RootInfo>();
        public List<AgentDirectoryInfo> AgentDirectories = new List<AgentDirectoryInfo>();
        public List<ConfigFileInfo> ConfigFiles = new List<ConfigFileInfo>();
        public string PrimaryConfigDir = "";
        public string PrimaryAgentDir = "";
        public string DefaultAgent = "";
        public List<string> InstructionFiles = new List<string>();
        public List<string> Warnings = new List<string>();

        public List<string> AgentDirectoryPaths
        {
            get
            {
                List<string> paths = new List<string>();
                for (int i = 0; i < AgentDirectories.Count; i++)
                    paths.Add(AgentDirectories[i].Path);
                return paths;
            }
        }
    }

    public sealed class InstallOptions
    {
        public string Name = "Evil";
        public string ProfileId = "evil";
        public string Mode = "primary";
        public string Model = "";
        public string Steps = "";
        public string Description = "";
        public PermissionPreset Permissions = PermissionPreset.Inherit;
        public string Prompt = "";
    }

    public sealed class InstallResult
    {
        public string Path = "";
        public string AgentId = "";
        public List<AgentRecord> Replaced = new List<AgentRecord>();
    }

    public sealed class BackupEntry
    {
        public string Directory = "";
        public string AgentIds = "";
        public string OriginalPath = "";
        public string Reason = "";
        public string Kind = "";
        public DateTime CreatedUtc;
        public string PayloadPath = "";
        public long Size;
        public string ToolVersion = "";

        public string DisplayName
        {
            get
            {
                string name = System.IO.Path.GetFileName(OriginalPath);
                return (string.IsNullOrEmpty(name) ? "(unknown)" : name);
            }
        }
    }

    public sealed class OperationResult
    {
        public List<string> Messages = new List<string>();
        public List<string> Errors = new List<string>();

        public bool Ok { get { return Errors.Count == 0; } }

        public void Add(string message)
        {
            Messages.Add(message);
        }

        public void Fail(string message)
        {
            Errors.Add(message);
        }
    }
}
