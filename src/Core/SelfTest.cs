using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using XAgent.UI;

namespace XAgent.Core
{
    /// <summary>
    /// Headless checks for the parts that can corrupt user data: JSONC span
    /// edits, agent parsing, install, backup, restore and delete. Runs against
    /// a throwaway directory, never the real OpenCode config.
    /// </summary>
    public static class SelfTest
    {
        public static int Run(bool keepTemp)
        {
            int passed = 0;
            int failed = 0;
            string temp = Path.Combine(Path.GetTempPath(), "xagent-selftest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string previousConfig = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_DIR");

            Console.WriteLine("XAgent self-test");
            Console.WriteLine("Sandbox: " + temp);
            Console.WriteLine();

            try
            {
                TestJsonc(ref passed, ref failed);
                TestSlug(ref passed, ref failed);
                TestContent(ref passed, ref failed);
                TestLabels(ref passed, ref failed);
                TestModals(ref passed, ref failed);
                TestLayouts(ref passed, ref failed);
                TestLogParsing(ref passed, ref failed);
                TestConsoleInterop(ref passed, ref failed);
                TestInstallAndManage(temp, ref passed, ref failed);
                TestEncoding(temp, ref passed, ref failed);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("FAIL  unhandled: " + ex.GetType().Name + ": " + ex.Message);
                Console.WriteLine(ex.StackTrace);
            }
            finally
            {
                Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", previousConfig);
                if (keepTemp)
                    Console.WriteLine("\nSandbox kept: " + temp);
                else
                {
                    try { Directory.Delete(temp, true); } catch { }
                }
            }

            Console.WriteLine();
            Console.WriteLine("Result: " + passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        private static void TestJsonc(ref int passed, ref int failed)
        {
            string sample =
                "{\n" +
                "  // schema comment\n" +
                "  \"$schema\": \"https://opencode.ai/config.json\",\n" +
                "  \"instructions\": [\"a.md\", \"b.md\", \"c.md\"],\n" +
                "  \"agents\": {\n" +
                "    \"evil\": { \"description\": \"x\" },\n" +
                "    \"direct\": { \"disabled\": true },\n" +
                "  },\n" +
                "}\n";

            JsoncDocument doc = JsoncDocument.Parse(sample);
            Check("jsonc keeps // inside strings", doc.Root.GetString("$schema", "") == "https://opencode.ai/config.json", ref passed, ref failed);
            Check("jsonc accepts trailing commas", doc.Root.FindMember("agents").Value.Members.Count == 2, ref passed, ref failed);

            JsonNode agents = doc.Root.FindMember("agents").Value;
            string edited = doc.RemoveMember(agents, "evil");
            JsoncDocument doc2 = JsoncDocument.Parse(edited);
            JsonNode agents2 = doc2.Root.FindMember("agents").Value;
            Check("jsonc removes one member only", agents2.FindMember("evil") == null && agents2.FindMember("direct") != null, ref passed, ref failed);
            Check("jsonc preserves surrounding text", edited.IndexOf("// schema comment", StringComparison.Ordinal) >= 0 && edited.IndexOf("https://opencode.ai/config.json", StringComparison.Ordinal) >= 0, ref passed, ref failed);

            string lastMember = doc2.RemoveMember(agents2, "direct");
            JsonNode agents3 = JsoncDocument.Parse(lastMember).Root.FindMember("agents").Value;
            Check("jsonc removes last member", agents3.Members.Count == 0, ref passed, ref failed);

            JsonNode instructions = doc2.Root.FindMember("instructions").Value;
            string arrayEdited = doc2.RemoveArrayItem(instructions, 1);
            JsoncDocument doc3 = JsoncDocument.Parse(arrayEdited);
            List<string> values = doc3.Root.GetStringArray("instructions");
            Check("jsonc removes array item", values.Count == 2 && values[0] == "a.md" && values[1] == "c.md", ref passed, ref failed);

            string withComment = "{ \"a\": 1, // keep this\n  \"b\": 2 }";
            JsoncDocument commentDoc = JsoncDocument.Parse(withComment);
            string commentEdited = commentDoc.RemoveMember(commentDoc.Root, "b");
            JsoncDocument commentCheck = JsoncDocument.Parse(commentEdited);
            Check("jsonc keeps comment before removed member",
                commentEdited.IndexOf("// keep this", StringComparison.Ordinal) >= 0
                && commentCheck.Root.FindMember("b") == null
                && commentCheck.Root.FindMember("a") != null,
                ref passed, ref failed);
        }

        private static void TestSlug(ref int passed, ref int failed)
        {
            Check("slug Evil", Installer.Slugify("Evil") == "evil", ref passed, ref failed);
            Check("slug spaces", Installer.Slugify("My Agent!") == "my-agent", ref passed, ref failed);
            Check("slug empty", Installer.Slugify("  ") == "", ref passed, ref failed);
            Check("slug collapses", Installer.Slugify("A__B  C") == "a-b-c", ref passed, ref failed);
        }

        private static void TestContent(ref int passed, ref int failed)
        {
            InstallOptions options = new InstallOptions();
            options.Name = "Evil";
            options.ProfileId = "full";
            options.Mode = "primary";
            options.Prompt = "You are a test agent.\nSecond line.";
            options.Permissions = PermissionPreset.Trusted;

            string content = Installer.BuildContent(options, "3.0.0");
            Check("content has frontmatter", content.StartsWith("---\n", StringComparison.Ordinal), ref passed, ref failed);
            Check("content has marker", content.IndexOf("xagent:managed", StringComparison.Ordinal) >= 0, ref passed, ref failed);
            Check("content has prompt", content.IndexOf("Second line.", StringComparison.Ordinal) >= 0, ref passed, ref failed);

            Dictionary<string, string> fields;
            string body;
            int permissions;
            AgentRepository.ParseMarkdown(content, out fields, out body, out permissions);
            string mode;
            fields.TryGetValue("mode", out mode);
            Check("content frontmatter parses", mode == "primary", ref passed, ref failed);
            Check("content permission count", permissions == 7, ref passed, ref failed);

            ProfileDefinition evil = ProfileCatalog.Get("evil", null);
            Check("evil profile exists", evil != null && evil.Id == "evil" && ProfileCatalog.NameOf("evil") == "Evil", ref passed, ref failed);

            InstallOptions evilOptions = new InstallOptions();
            evilOptions.Name = "Evil";
            evilOptions.ProfileId = "evil";
            evilOptions.Mode = "primary";
            evilOptions.Prompt = evil == null ? "" : evil.Prompt;
            evilOptions.Permissions = PermissionPreset.Strict;
            string evilContent = Installer.BuildContent(evilOptions, "3.1.0");
            Check("evil content has prompt", evilContent.IndexOf("You are Evil", StringComparison.Ordinal) >= 0, ref passed, ref failed);
            Check("evil content has marker", evilContent.IndexOf("xagent:managed v3.1.0", StringComparison.Ordinal) >= 0, ref passed, ref failed);
        }

        private static void TestLabels(ref int passed, ref int failed)
        {
            AgentRecord unknown = new AgentRecord();
            unknown.SourceExists = false;
            Check("missing source is unknown", unknown.StatusLabel == "unknown" && unknown.OriginLabel == "unknown", ref passed, ref failed);

            AgentRecord builtinConfig = new AgentRecord();
            builtinConfig.SourceKind = AgentSourceKind.ConfigEntry;
            builtinConfig.Builtin = true;
            Check("builtin config is an override", builtinConfig.StatusLabel == "override" && builtinConfig.OriginLabel == "built-in", ref passed, ref failed);

            AgentRecord inline = new AgentRecord();
            inline.SourceKind = AgentSourceKind.ConfigEntry;
            Check("inline config label", inline.StatusLabel == "inline" && inline.OriginLabel == "inline", ref passed, ref failed);

            AgentRecord synthetic = new AgentRecord();
            synthetic.SourceKind = AgentSourceKind.BuiltinDefault;
            Check("builtin default label", synthetic.StatusLabel == "built-in" && synthetic.OriginLabel == "opencode" && synthetic.ModeLabel == "unknown", ref passed, ref failed);

            AgentRecord primary = new AgentRecord();
            primary.Mode = "primary";
            Check("picker includes primary", primary.InPicker == true, ref passed, ref failed);

            AgentRecord sub = new AgentRecord();
            sub.Mode = "subagent";
            Check("picker excludes subagent", sub.InPicker == false, ref passed, ref failed);

            AgentRecord hidden = new AgentRecord();
            hidden.Hidden = true;
            Check("picker excludes hidden", hidden.InPicker == false, ref passed, ref failed);

            AgentRecord unknownMode = new AgentRecord();
            Check("picker is unknown without mode", unknownMode.InPicker == null, ref passed, ref failed);
        }

        private static void TestLayouts(ref int passed, ref int failed)
        {
            string profile = Path.Combine(Path.GetTempPath(), "home", "user");

            PathLayout linux = AppPaths.ResolveLayout(false, null, null, null, null, profile);
            Check("xdg data default", linux.Home == Path.Combine(profile, ".local", "share", "XAgent"), ref passed, ref failed);
            Check("xdg settings default", linux.SettingsFile == Path.Combine(profile, ".config", "xagent", "settings.json"), ref passed, ref failed);

            string data = Path.Combine(profile, "data");
            string config = Path.Combine(profile, "cfg");
            PathLayout custom = AppPaths.ResolveLayout(false, null, data, config, null, profile);
            Check("xdg data override", custom.Home == Path.Combine(data, "XAgent"), ref passed, ref failed);
            Check("xdg config override", custom.SettingsFile == Path.Combine(config, "xagent", "settings.json"), ref passed, ref failed);

            string portable = Path.Combine(profile, "portable");
            PathLayout overrideLayout = AppPaths.ResolveLayout(false, portable, data, config, null, profile);
            Check("XAGENT_HOME wins",
                overrideLayout.Home == portable
                && overrideLayout.SettingsFile == Path.Combine(portable, "settings.json"),
                ref passed, ref failed);

            PathLayout relative = AppPaths.ResolveLayout(false, null, "relative/data", "relative/cfg", null, profile);
            Check("relative XDG values are ignored",
                relative.Home == Path.Combine(profile, ".local", "share", "XAgent")
                && relative.SettingsFile == Path.Combine(profile, ".config", "xagent", "settings.json"),
                ref passed, ref failed);

            PathLayout windows = AppPaths.ResolveLayout(true, null, data, config, Path.Combine(profile, "AppData"), profile);
            Check("windows layout",
                windows.Home == Path.Combine(profile, "AppData", "XAgent")
                && windows.SettingsFile == Path.Combine(windows.Home, "settings.json"),
                ref passed, ref failed);

            string xdgDir = Path.Combine(profile, "xdg");
            Check("config fallback follows XDG",
                OpenCodeEnvironment.DefaultConfigDir(xdgDir, profile) == Path.Combine(xdgDir, "opencode"),
                ref passed, ref failed);
            Check("config fallback ignores relative XDG",
                OpenCodeEnvironment.DefaultConfigDir("relative", profile) == Path.Combine(profile, ".config", "opencode"),
                ref passed, ref failed);
        }

        private static void TestLogParsing(ref int passed, ref int failed)
        {
            List<string> lines = new List<string>();
            lines.Add("2026-12-18 12:54:58.720  INFO   Backup created: 20261218-125458-705_evil_a5fa (evil.md)");
            lines.Add("2026-12-18 12:57:29.036  INFO   Installed agent 'evil' at C:\\Users\\drxn\\.config\\opencode\\agents\\evil.md");
            lines.Add("                          continuation line");
            lines.Add("2026-12-19 08:00:01.000  ERROR  Something failed");
            lines.Add("garbage without timestamp");

            List<LogsScreen.LogEntry> entries = LogsScreen.ParseEntries(lines);
            Check("log parser groups entries", entries.Count == 4, ref passed, ref failed);
            Check("log parser reads level", entries.Count > 0 && entries[0].Level == "INFO", ref passed, ref failed);
            Check("log parser folds continuations", entries.Count > 1 && entries[1].Message.IndexOf("continuation line", StringComparison.Ordinal) >= 0, ref passed, ref failed);
            Check("log parser keeps dates", entries.Count > 2 && entries[2].Time.HasValue && entries[2].Time.Value.Day == 19, ref passed, ref failed);
            Check("log parser keeps untimed lines", entries.Count > 3 && entries[3].Time == null && entries[3].Message == "garbage without timestamp", ref passed, ref failed);
        }

        private static void TestConsoleInterop(ref int passed, ref int failed)
        {
            int size = Marshal.SizeOf(typeof(Terminal.INPUT_RECORD));
            Check("INPUT_RECORD is 20 bytes", size == 20, ref passed, ref failed);

            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                for (int i = 0; i < size; i++)
                    Marshal.WriteByte(buffer, i, 0);
                Marshal.WriteInt16(buffer, 0, 1);      // KEY_EVENT
                Marshal.WriteInt32(buffer, 4, 1);      // bKeyDown
                Marshal.WriteInt16(buffer, 8, 1);      // repeat
                Marshal.WriteInt16(buffer, 10, 0x25);  // VK_LEFT
                Marshal.WriteInt16(buffer, 12, 0x4B);  // scan
                Marshal.WriteInt16(buffer, 14, 'A');   // unicode
                Marshal.WriteInt32(buffer, 16, 0x10);  // shift

                Terminal.INPUT_RECORD record = (Terminal.INPUT_RECORD)Marshal.PtrToStructure(buffer, typeof(Terminal.INPUT_RECORD));
                Check("key record decodes at the right offsets",
                    record.EventType == 1
                    && record.KeyEvent.bKeyDown != 0
                    && record.KeyEvent.wRepeatCount == 1
                    && record.KeyEvent.wVirtualKeyCode == 0x25
                    && record.KeyEvent.wVirtualScanCode == 0x4B
                    && record.KeyEvent.UnicodeChar == 'A'
                    && record.KeyEvent.dwControlKeyState == 0x10,
                    ref passed, ref failed);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            buffer = Marshal.AllocHGlobal(size);
            try
            {
                for (int i = 0; i < size; i++)
                    Marshal.WriteByte(buffer, i, 0);
                Marshal.WriteInt16(buffer, 0, 2);     // MOUSE_EVENT
                Marshal.WriteInt16(buffer, 4, 10);    // x
                Marshal.WriteInt16(buffer, 6, 5);     // y
                Marshal.WriteInt32(buffer, 8, 1);     // left button

                Terminal.INPUT_RECORD record = (Terminal.INPUT_RECORD)Marshal.PtrToStructure(buffer, typeof(Terminal.INPUT_RECORD));
                Check("mouse record decodes at the right offsets",
                    record.EventType == 2
                    && record.MouseEvent.dwMousePosition.X == 10
                    && record.MouseEvent.dwMousePosition.Y == 5
                    && record.MouseEvent.dwButtonState == 1,
                    ref passed, ref failed);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static void TestInstallAndManage(string temp, ref int passed, ref int failed)
        {
            string configDir = Path.Combine(temp, "config");
            string home = Path.Combine(temp, "home");
            Directory.CreateDirectory(Path.Combine(configDir, "agents"));

            string configPath = Path.Combine(configDir, "opencode.jsonc");
            File.WriteAllText(configPath,
                "{\n" +
                "  // keep this comment\n" +
                "  \"$schema\": \"https://opencode.ai/config.json\",\n" +
                "  \"default_agent\": \"evil\",\n" +
                "  \"agents\": {\n" +
                "    \"legacy\": { \"description\": \"inline agent\" }\n" +
                "  }\n" +
                "}\n");

            Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", configDir);
            EnvironmentSnapshot env = OpenCodeEnvironment.Discover(temp, "");
            Check("env finds explicit config dir", string.Equals(env.PrimaryConfigDir, configDir, StringComparison.OrdinalIgnoreCase), ref passed, ref failed);
            Check("env finds agents dir", string.Equals(env.PrimaryAgentDir, Path.Combine(configDir, "agents"), StringComparison.OrdinalIgnoreCase), ref passed, ref failed);
            Check("env reads default agent", env.DefaultAgent == "evil", ref passed, ref failed);

            AppLog log = new AppLog(Path.Combine(home, "logs", "xagent.log"));
            AgentRepository repo = new AgentRepository(env, log);
            BackupService backups = new BackupService(Path.Combine(home, "backups"), log, "3.0.0");
            Installer installer = new Installer(repo, backups, log, "3.0.0");

            InstallOptions options = new InstallOptions();
            options.Name = "Evil";
            options.ProfileId = "full";
            options.Prompt = "Test prompt.";

            // A file at the target path with a different frontmatter name must
            // still count as a collision (OpenCode lets name override the path).
            string trap = Path.Combine(configDir, "agents", "evil.md");
            File.WriteAllText(trap, "---\nname: secret\nmode: primary\n---\nTrap agent.\n");
            repo.Refresh();
            bool refusedPath = false;
            try { installer.Install(options, false); }
            catch (InvalidOperationException) { refusedPath = true; }
            Check("install refuses target-path collision",
                refusedPath && File.Exists(trap) && File.ReadAllText(trap).IndexOf("Trap agent.", StringComparison.Ordinal) >= 0,
                ref passed, ref failed);
            File.Delete(trap);
            repo.Refresh();

            InstallResult first = installer.Install(options, false);
            Check("install writes agent file", File.Exists(first.Path), ref passed, ref failed);
            Check("install uses slug path", first.Path.EndsWith("evil.md", StringComparison.OrdinalIgnoreCase), ref passed, ref failed);

            List<AgentRecord> records = repo.Discover();
            bool sawEvilMd = false;
            bool sawLegacyCfg = false;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].IsMarkdown && records[i].Id == "evil") sawEvilMd = true;
                if (records[i].IsConfig && records[i].Id == "legacy") sawLegacyCfg = true;
            }
            Check("discovery sees md + inline", sawEvilMd && sawLegacyCfg, ref passed, ref failed);

            bool refused = false;
            try { installer.Install(options, false); }
            catch (InvalidOperationException) { refused = true; }
            Check("install refuses collision", refused, ref passed, ref failed);

            installer.Install(options, true);
            Check("replace creates backup", backups.List().Count >= 1, ref passed, ref failed);

            AgentRecord legacy = null;
            records = repo.Discover();
            for (int i = 0; i < records.Count; i++)
                if (records[i].IsConfig && records[i].Id == "legacy")
                    legacy = records[i];
            Check("discovery sees inline legacy", legacy != null, ref passed, ref failed);

            OperationResult backupResult = AgentOperations.Backup(new List<AgentRecord> { legacy }, backups, log);
            Check("manual backup works", backupResult.Ok, ref passed, ref failed);

            int before = backups.List().Count;
            OperationResult deleteResult = AgentOperations.Delete(new List<AgentRecord> { legacy }, DeleteMode.WithBackup, backups, log);
            Check("config delete works", deleteResult.Ok, ref passed, ref failed);
            Check("config delete makes backup", backups.List().Count == before + 1, ref passed, ref failed);
            string configAfter = File.ReadAllText(configPath);
            Check("config keeps comments and schema", configAfter.IndexOf("// keep this comment", StringComparison.Ordinal) >= 0 && configAfter.IndexOf("$schema", StringComparison.Ordinal) >= 0, ref passed, ref failed);
            Check("config keeps default agent", configAfter.IndexOf("default_agent", StringComparison.Ordinal) >= 0, ref passed, ref failed);

            bool legacyGone = true;
            records = repo.Discover();
            for (int i = 0; i < records.Count; i++)
                if (records[i].IsConfig && records[i].Id == "legacy")
                    legacyGone = false;
            Check("config entry is gone", legacyGone, ref passed, ref failed);

            BackupEntry latestConfigBackup = null;
            List<BackupEntry> entries = backups.List();
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Kind == "config")
                    latestConfigBackup = entries[i];
            if (latestConfigBackup != null)
                backups.Restore(latestConfigBackup);

            bool legacyBack = false;
            records = repo.Discover();
            for (int i = 0; i < records.Count; i++)
                if (records[i].IsConfig && records[i].Id == "legacy")
                    legacyBack = true;
            Check("restore brings config entry back", legacyBack, ref passed, ref failed);

            AgentRecord evil = null;
            records = repo.Discover();
            for (int i = 0; i < records.Count; i++)
                if (records[i].IsMarkdown && records[i].Id == "evil")
                    evil = records[i];
            Check("discovery sees installed evil", evil != null, ref passed, ref failed);

            if (evil != null)
            {
                OperationResult permanent = AgentOperations.Delete(new List<AgentRecord> { evil }, DeleteMode.Permanent, backups, log);
                Check("permanent delete works", permanent.Ok && !File.Exists(evil.SourcePath), ref passed, ref failed);
            }

            // Fault injection: a directory at the target path makes the final
            // move fail after the config entry was deleted. The install must
            // roll back the deletion from its backup.
            string blockedPath = Path.Combine(configDir, "agents", "evil.md");
            Directory.CreateDirectory(blockedPath);
            File.WriteAllText(configPath, "{ \"agents\": { \"evil\": { \"description\": \"rollback me\" } } }\n");
            repo.Refresh();
            bool failedInstall = false;
            try { installer.Install(options, true); }
            catch (Exception) { failedInstall = true; }

            repo.Refresh();
            bool rolledBack = false;
            List<AgentRecord> afterFailure = repo.Discover();
            for (int i = 0; i < afterFailure.Count; i++)
            {
                if (afterFailure[i].IsConfig && afterFailure[i].Id == "evil")
                    rolledBack = true;
            }
            Check("failed install rolls back deleted config",
                failedInstall && rolledBack && File.ReadAllText(configPath).IndexOf("rollback me", StringComparison.Ordinal) >= 0,
                ref passed, ref failed);

            string[] staged = Directory.GetFiles(Path.Combine(configDir, "agents"), "*.xagent-stage-*");
            Check("failed install cleans staging file", staged.Length == 0, ref passed, ref failed);
            Directory.Delete(blockedPath, true);
        }

        private static void TestModals(ref int passed, ref int failed)
        {
            Frame frame = new Frame(100, 30);

            MenuModal menu = new MenuModal("Title", "Message", new string[] { "One", "Two" }, 0);
            menu.Draw(frame);
            menu.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false));
            menu.HandleKey(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Check("menu modal selects", menu.Closed && menu.Result == 1, ref passed, ref failed);

            InputModal input = new InputModal("Name", "Label", "ab");
            input.Draw(frame);
            input.HandleKey(new ConsoleKeyInfo('c', ConsoleKey.C, false, false, false));
            input.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.LeftArrow, false, false, false));
            input.HandleKey(new ConsoleKeyInfo('\b', ConsoleKey.Backspace, false, false, false));
            input.HandleKey(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Check("input modal edits", input.Closed && input.Result == "ac", ref passed, ref failed);

            TypedConfirmModal typed = new TypedConfirmModal("Delete", "Message", "DELETE");
            typed.Draw(frame);
            string phrase = "DELETE";
            for (int i = 0; i < phrase.Length; i++)
                typed.HandleKey(new ConsoleKeyInfo(phrase[i], ConsoleKey.A, false, false, false));
            typed.HandleKey(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            Check("typed confirm accepts exact text", typed.Closed && typed.Result, ref passed, ref failed);

            MultilineModal editor = new MultilineModal("Prompt", "line1");
            editor.Draw(frame);
            editor.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.End, false, false, false));
            editor.HandleKey(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            editor.HandleKey(new ConsoleKeyInfo('x', ConsoleKey.X, false, false, false));
            editor.HandleKey(new ConsoleKeyInfo('\u0013', ConsoleKey.S, false, false, true));
            Check("multiline editor saves", editor.Closed && editor.Result == "line1\nx", ref passed, ref failed);

            MenuModal mouseMenu = new MenuModal("Title", "Message", new string[] { "One", "Two" }, 0);
            mouseMenu.Draw(frame);
            if (mouseMenu.OptionRects.Count > 1)
            {
                Rect second = mouseMenu.OptionRects[1];
                mouseMenu.HandleMouse(new MouseEvent(second.X + 1, second.Y, MouseAction.LeftClick));
            }
            Check("menu modal mouse selects", mouseMenu.Closed && mouseMenu.Result == 1, ref passed, ref failed);

            MenuModal hoverMenu = new MenuModal("Title", "Message", new string[] { "One", "Two" }, 0);
            hoverMenu.Draw(frame);
            if (hoverMenu.OptionRects.Count > 1)
            {
                Rect second = hoverMenu.OptionRects[1];
                hoverMenu.HandleMouse(new MouseEvent(second.X + 1, second.Y, MouseAction.Move));
            }
            Check("menu modal hover selects", !hoverMenu.Closed && hoverMenu.Selected == 1, ref passed, ref failed);

            InputModal mouseInput = new InputModal("Name", "Label", "abc");
            mouseInput.Draw(frame);
            mouseInput.HandleMouse(new MouseEvent(0, 0, MouseAction.RightClick));
            Check("input modal right-click cancels", mouseInput.Closed && mouseInput.Result == null, ref passed, ref failed);

            MultilineModal mouseEditor = new MultilineModal("Prompt", "one\ntwo");
            mouseEditor.Draw(frame);
            mouseEditor.HandleMouse(new MouseEvent(0, 0, MouseAction.RightClick));
            Check("editor right-click cancels", mouseEditor.Closed && mouseEditor.Result == null, ref passed, ref failed);

            List<KeyValuePair<string, string>> infoFields = new List<KeyValuePair<string, string>>();
            infoFields.Add(new KeyValuePair<string, string>("Name", "evil"));
            infoFields.Add(new KeyValuePair<string, string>("Source", "C:\\Users\\example\\opencode.jsonc"));
            InfoModal infoModal = new InfoModal("Agent info", infoFields);
            infoModal.Draw(frame);
            infoModal.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.Enter, false, false, false));
            Check("info modal closes", infoModal.Closed, ref passed, ref failed);

            Frame scrimFrame = new Frame(100, 30);
            scrimFrame.Put(0, 0, "background", Tone.Bright);
            scrimFrame.DimAll();
            MenuModal scrimMenu = new MenuModal("Title", "Message", new string[] { "OK" }, 0);
            scrimMenu.Draw(scrimFrame);
            Check("modal dims the background", scrimFrame.GetTone(0, 0) == Tone.Scrim, ref passed, ref failed);
            Check("modal repaints its own surface",
                scrimMenu.OptionRects.Count > 0
                && scrimFrame.GetTone(scrimMenu.OptionRects[0].X + 3, scrimMenu.OptionRects[0].Y) == Tone.Selected,
                ref passed, ref failed);

            MenuModal outsideMenu = new MenuModal("Title", "Message", new string[] { "One", "Two" }, 0);
            outsideMenu.Draw(frame);
            bool outsideConsumed = outsideMenu.HandleOutsideClick(new MouseEvent(0, 0, MouseAction.LeftClick));
            Check("outside click cancels a modal",
                outsideConsumed && outsideMenu.Closed && outsideMenu.Result == -1,
                ref passed, ref failed);

            MenuModal insideMenu = new MenuModal("Title", "Message", new string[] { "One", "Two" }, 0);
            insideMenu.Draw(frame);
            bool insideConsumed = insideMenu.HandleOutsideClick(new MouseEvent(insideMenu.Surface.X + 2, insideMenu.Surface.Y + 1, MouseAction.LeftClick));
            Check("inside click does not cancel a modal", !insideConsumed && !insideMenu.Closed, ref passed, ref failed);
        }

        private static void TestEncoding(string temp, ref int passed, ref int failed)
        {
            string path = Path.Combine(temp, "bom.jsonc");
            Encoding bom = new UTF8Encoding(true);
            File.WriteAllText(path, "{ \"a\": 1 }\n", bom);

            TextFile file = TextFile.Read(path);
            Check("encoding detects BOM", file.HasBom, ref passed, ref failed);
            TextFile.WriteAtomic(path, file.Text + " ", file.Encoding, file.HasBom);

            byte[] bytes = File.ReadAllBytes(path);
            Check("encoding preserves BOM", bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, ref passed, ref failed);

            string path32 = Path.Combine(temp, "utf32.md");
            Encoding utf32 = new UTF32Encoding(false, true);
            string original32 = "---\ndescription: test\n---\nBody.\n";
            File.WriteAllText(path32, original32, utf32);

            TextFile file32 = TextFile.Read(path32);
            Check("encoding detects UTF-32 LE",
                file32.HasBom && file32.Encoding.CodePage == 12000 && file32.Text == original32,
                ref passed, ref failed);

            TextFile.WriteAtomic(path32, file32.Text, file32.Encoding, file32.HasBom);
            TextFile reread32 = TextFile.Read(path32);
            Check("encoding round-trips UTF-32 LE",
                reread32.Encoding.CodePage == 12000 && reread32.Text == original32,
                ref passed, ref failed);
        }

        private static void Check(string name, bool condition, ref int passed, ref int failed)
        {
            if (condition)
            {
                passed++;
                Console.WriteLine("PASS  " + name);
            }
            else
            {
                failed++;
                Console.WriteLine("FAIL  " + name);
            }
        }
    }
}
