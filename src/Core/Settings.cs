using System;
using System.IO;

namespace XAgent.Core
{
    /// <summary>
    /// User preferences. Saved under XAGENT_HOME, never inside the OpenCode
    /// config directory, so managing agents does not pollute their config.
    /// </summary>
    public sealed class AppSettings
    {
        public string DefaultAgentName = "Evil";
        public string AgentDirectoryOverride = "";
        public int BackupRetentionDays = 30;
        public bool ConfirmDestructive = true;
        public string LastProfile = "full";
        public string CustomPrompt = "";
        public string DefaultMode = "primary";
        public bool ShowManagedOnly;

        public static AppSettings Load(string path)
        {
            AppSettings settings = new AppSettings();
            if (!File.Exists(path))
                return settings;

            try
            {
                JsoncDocument doc = JsoncDocument.Parse(File.ReadAllText(path));
                JsonNode root = doc.Root;
                settings.DefaultAgentName = root.GetString("defaultAgentName", settings.DefaultAgentName);
                settings.AgentDirectoryOverride = root.GetString("agentDirectoryOverride", settings.AgentDirectoryOverride);
                settings.BackupRetentionDays = root.GetInt("backupRetentionDays", settings.BackupRetentionDays);
                settings.ConfirmDestructive = root.GetBool("confirmDestructive", settings.ConfirmDestructive);
                settings.LastProfile = root.GetString("lastProfile", settings.LastProfile);
                settings.CustomPrompt = root.GetString("customPrompt", settings.CustomPrompt);
                settings.DefaultMode = root.GetString("defaultMode", settings.DefaultMode);
                settings.ShowManagedOnly = root.GetBool("showManagedOnly", settings.ShowManagedOnly);
            }
            catch
            {
                // A broken settings file falls back to defaults; it is not worth
                // blocking the app over.
            }
            return settings;
        }

        public void Save(string path)
        {
            string json =
                "{\n" +
                "  \"defaultAgentName\": " + Json.Quote(DefaultAgentName) + ",\n" +
                "  \"agentDirectoryOverride\": " + Json.Quote(AgentDirectoryOverride) + ",\n" +
                "  \"backupRetentionDays\": " + BackupRetentionDays + ",\n" +
                "  \"confirmDestructive\": " + (ConfirmDestructive ? "true" : "false") + ",\n" +
                "  \"lastProfile\": " + Json.Quote(LastProfile) + ",\n" +
                "  \"customPrompt\": " + Json.Quote(CustomPrompt) + ",\n" +
                "  \"defaultMode\": " + Json.Quote(DefaultMode) + ",\n" +
                "  \"showManagedOnly\": " + (ShowManagedOnly ? "true" : "false") + "\n" +
                "}\n";
            TextFile.WriteAtomic(path, json);
        }
    }
}
