using System;
using System.IO;

namespace XAgent.Core
{
    internal sealed class PathLayout
    {
        public string Home;
        public string SettingsFile;
    }

    /// <summary>
    /// Application-owned paths. Nothing here touches the OpenCode install.
    ///
    /// Windows keeps everything under %LOCALAPPDATA%\XAgent.
    /// Linux/macOS follow XDG: data (backups, logs) in
    /// $XDG_DATA_HOME/XAgent and settings in $XDG_CONFIG_HOME/xagent.
    /// XAGENT_HOME overrides both and keeps everything in one directory.
    /// </summary>
    public static class AppPaths
    {
        public static readonly bool IsWindows = DetectWindows();
        public static readonly StringComparer PathComparer = IsWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        public static readonly StringComparison PathComparison = IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        public static readonly string Home;
        public static readonly string Backups;
        public static readonly string Logs;
        public static readonly string SettingsFile;
        public static readonly string LogFile;

        static AppPaths()
        {
            string overrideHome = Environment.GetEnvironmentVariable("XAGENT_HOME");
            if (!string.IsNullOrWhiteSpace(overrideHome))
                overrideHome = Expand(overrideHome);

            PathLayout layout = ResolveLayout(
                IsWindows,
                overrideHome,
                Expand(Environment.GetEnvironmentVariable("XDG_DATA_HOME") ?? ""),
                Expand(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? ""),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                UserProfile);

            Home = layout.Home;
            SettingsFile = layout.SettingsFile;
            Backups = Path.Combine(Home, "backups");
            Logs = Path.Combine(Home, "logs");
            LogFile = Path.Combine(Logs, "xagent.log");
        }

        /// <summary>
        /// Pure path rules for both platforms, so the Unix layout can be tested
        /// from Windows too.
        /// </summary>
        internal static PathLayout ResolveLayout(
            bool windows,
            string overrideHome,
            string xdgData,
            string xdgConfig,
            string localAppData,
            string profile)
        {
            PathLayout layout = new PathLayout();

            if (!string.IsNullOrWhiteSpace(overrideHome))
            {
                layout.Home = Path.GetFullPath(overrideHome);
                layout.SettingsFile = Path.Combine(layout.Home, "settings.json");
                return layout;
            }

            if (windows)
            {
                string local = string.IsNullOrEmpty(localAppData) ? Path.GetTempPath() : localAppData;
                layout.Home = Path.Combine(local, "XAgent");
                layout.SettingsFile = Path.Combine(layout.Home, "settings.json");
                return layout;
            }

            string data = (!string.IsNullOrWhiteSpace(xdgData) && Path.IsPathRooted(xdgData))
                ? xdgData
                : Path.Combine(profile, ".local", "share");
            layout.Home = Path.Combine(data, "XAgent");

            string config = (!string.IsNullOrWhiteSpace(xdgConfig) && Path.IsPathRooted(xdgConfig))
                ? xdgConfig
                : Path.Combine(profile, ".config");
            layout.SettingsFile = Path.Combine(config, "xagent", "settings.json");
            return layout;
        }

        private static bool DetectWindows()
        {
            PlatformID platform = Environment.OSVersion.Platform;
            return platform == PlatformID.Win32NT
                || platform == PlatformID.Win32Windows
                || platform == PlatformID.Win32S
                || platform == PlatformID.WinCE;
        }

        public static void Ensure()
        {
            Directory.CreateDirectory(Home);
            Directory.CreateDirectory(Backups);
            Directory.CreateDirectory(Logs);
            string settingsDir = Path.GetDirectoryName(SettingsFile);
            if (!string.IsNullOrEmpty(settingsDir))
                Directory.CreateDirectory(settingsDir);
        }

        /// <summary>Expands ~ and environment variables in a user supplied path.</summary>
        public static string Expand(string path)
        {
            if (path == null)
                return "";

            string value = Environment.ExpandEnvironmentVariables(path.Trim());
            if (value == "~")
                return UserProfile;
            if (value.StartsWith("~\\", StringComparison.Ordinal) || value.StartsWith("~/", StringComparison.Ordinal))
            {
                return Path.Combine(UserProfile, value.Substring(2));
            }
            return value;
        }

        public static string UserProfile
        {
            get
            {
                if (!IsWindows)
                {
                    string home = Environment.GetEnvironmentVariable("HOME");
                    if (!string.IsNullOrEmpty(home))
                        return home;
                }
                return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
        }
    }
}
