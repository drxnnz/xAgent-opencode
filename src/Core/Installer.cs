using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace XAgent.Core
{
    /// <summary>
    /// Writes agents in the documented OpenCode V2 Markdown format. No
    /// undocumented fields, no rewriting of opencode.jsonc on install.
    /// </summary>
    public sealed class Installer
    {
        public static readonly string[] Modes = new string[] { "primary", "subagent", "all" };

        private readonly AgentRepository _repo;
        private readonly BackupService _backups;
        private readonly AppLog _log;
        private readonly string _version;

        public Installer(AgentRepository repo, BackupService backups, AppLog log, string version)
        {
            _repo = repo;
            _backups = backups;
            _log = log;
            _version = version;
        }

        public InstallResult Install(InstallOptions options, bool replaceExisting)
        {
            string error;
            if (!Validate(options, out error))
                throw new InvalidOperationException(error);

            string slug = Slugify(options.Name);
            string path = _repo.GetTargetPath(slug);
            List<AgentRecord> existing = _repo.FindCollisions(slug);

            if ((existing.Count > 0 || File.Exists(path)) && !replaceExisting)
            {
                throw new InvalidOperationException(
                    "An agent already exists at '" + slug + "' (" + path + "). Choose replace or a different name.");
            }

            InstallResult result = new InstallResult();
            result.AgentId = slug;

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            // Stage the new file in the same directory first: a full disk or a
            // permission problem then fails before anything is deleted.
            string content = BuildContent(options, _version);
            string staged = path + ".xagent-stage-" + Guid.NewGuid().ToString("N");
            TextFile.WriteAtomic(staged, content);

            List<BackupEntry> created = new List<BackupEntry>();
            try
            {
                if (existing.Count > 0)
                {
                    OperationResult deleted = AgentOperations.Delete(existing, DeleteMode.WithBackup, _backups, _log, created);
                    if (!deleted.Ok)
                    {
                        throw new InvalidOperationException(
                            "Could not replace the existing agent: " + string.Join("; ", deleted.Errors.ToArray()));
                    }
                    result.Replaced.AddRange(existing);
                }

                if (File.Exists(path))
                {
                    BackupEntry backup = _backups.CreateBackup(path, slug, "overwrite", "agent-file");
                    created.Add(backup);
                    File.Delete(path);
                }

                if (File.Exists(path))
                    throw new IOException("The target file is still present: " + path);

                File.Move(staged, path);
            }
            catch
            {
                // Best effort rollback so a failed replacement does not leave a
                // half-deleted set of agents behind.
                for (int i = created.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        _backups.Restore(created[i]);
                    }
                    catch (Exception restoreEx)
                    {
                        if (_log != null)
                            _log.Error("Rollback failed for " + created[i].OriginalPath, restoreEx);
                    }
                }
                throw;
            }
            finally
            {
                try { if (File.Exists(staged)) File.Delete(staged); }
                catch { }
            }

            if (_log != null)
                _log.Info("Installed agent '" + slug + "' at " + path);

            _repo.Refresh();
            result.Path = path;
            return result;
        }

        public static string BuildContent(InstallOptions options, string version)
        {
            string description = string.IsNullOrWhiteSpace(options.Description)
                ? "XAgent-managed agent (" + ProfileCatalog.NameOf(options.ProfileId) + " profile)"
                : options.Description.Trim();

            description = description.Replace("\r", " ").Replace("\n", " ");
            if (description.Length > 200)
                description = description.Substring(0, 197) + "...";

            StringBuilder sb = new StringBuilder();
            sb.Append("---\n");
            sb.Append("description: ").Append(YamlQuote(description)).Append('\n');
            sb.Append("mode: ").Append(string.IsNullOrWhiteSpace(options.Mode) ? "primary" : options.Mode.Trim()).Append('\n');

            if (!string.IsNullOrWhiteSpace(options.Model))
                sb.Append("model: ").Append(options.Model.Trim()).Append('\n');

            if (!string.IsNullOrWhiteSpace(options.Steps))
                sb.Append("steps: ").Append(options.Steps.Trim()).Append('\n');

            AppendPermissions(sb, options.Permissions);
            sb.Append("---\n\n");

            string prompt = options.Prompt == null ? "" : options.Prompt.TrimEnd();
            sb.Append(prompt);
            sb.Append("\n\n<!-- xagent:managed v").Append(version).Append(" -->\n");
            return sb.ToString();
        }

        private static void AppendPermissions(StringBuilder sb, PermissionPreset preset)
        {
            if (preset == PermissionPreset.Inherit)
                return;

            sb.Append("permissions:\n");

            if (preset == PermissionPreset.Trusted)
            {
                Rule(sb, "shell", "*", "allow");
                Rule(sb, "edit", "*", "allow");
                Rule(sb, "webfetch", "*", "allow");
            }
            else
            {
                Rule(sb, "shell", "*", "ask");
                Rule(sb, "edit", "*", "allow");
                Rule(sb, "webfetch", "*", "ask");
            }

            Rule(sb, "read", "*.env", "ask");
            Rule(sb, "read", "*.env.*", "ask");
            Rule(sb, "read", "*.env.example", "allow");
            Rule(sb, "external_directory", "*", "ask");
        }

        private static void Rule(StringBuilder sb, string action, string resource, string effect)
        {
            sb.Append("  - action: ").Append(action).Append('\n');
            sb.Append("    resource: ").Append(YamlQuote(resource)).Append('\n');
            sb.Append("    effect: ").Append(effect).Append('\n');
        }

        private static string YamlQuote(string value)
        {
            if (value == null)
                value = "";
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }

        public static string Slugify(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "";

            string lower = name.Trim().ToLowerInvariant();
            StringBuilder sb = new StringBuilder(lower.Length);
            bool pendingDash = false;

            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
                if (ok)
                {
                    if (pendingDash && sb.Length > 0)
                        sb.Append('-');
                    pendingDash = false;
                    sb.Append(c);
                }
                else
                {
                    pendingDash = true;
                }
            }

            string slug = sb.ToString().Trim('-');
            if (slug.Length > 64)
                slug = slug.Substring(0, 64).Trim('-');
            return slug;
        }

        public static bool Validate(InstallOptions options, out string error)
        {
            error = null;
            if (options == null)
            {
                error = "Missing install options.";
                return false;
            }

            string slug = Slugify(options.Name);
            if (slug.Length == 0)
            {
                error = "Agent name must contain at least one letter or digit.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(options.Prompt))
            {
                error = "The system prompt is empty.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(options.Model) && options.Model.IndexOf('/') < 0)
            {
                error = "Model must use provider/model (for example opencode/muse-ember-1.1-free).";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(options.Steps))
            {
                int steps;
                if (!int.TryParse(options.Steps.Trim(), out steps) || steps <= 0)
                {
                    error = "Steps must be a positive whole number.";
                    return false;
                }
            }

            string mode = options.Mode == null ? "" : options.Mode.Trim();
            if (mode.Length > 0 && Array.IndexOf(Modes, mode) < 0)
            {
                error = "Mode must be primary, subagent or all.";
                return false;
            }

            return true;
        }

        public static string PermissionName(PermissionPreset preset)
        {
            switch (preset)
            {
                case PermissionPreset.Trusted: return "Trusted";
                case PermissionPreset.Strict: return "Strict";
                default: return "Inherit";
            }
        }

        public static PermissionPreset NextPermission(PermissionPreset preset, int direction)
        {
            PermissionPreset[] order = new PermissionPreset[] { PermissionPreset.Inherit, PermissionPreset.Trusted, PermissionPreset.Strict };
            int index = Array.IndexOf(order, preset);
            index = (index + direction + order.Length) % order.Length;
            return order[index];
        }
    }
}
