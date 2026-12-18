using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using XAgent.Core;
using XAgent.UI;

namespace XAgent
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            ConfigureConsole();
            try
            {
                if (args.Length == 0)
                {
                    if (!HasConsoleInput())
                    {
                        PrintHelp();
                        return 0;
                    }
                    return RunTui();
                }

                string command = args[0].ToLowerInvariant();
                if (command == "--help" || command == "-h" || command == "/?" || command == "help")
                {
                    PrintHelp();
                    return 0;
                }
                if (command == "--version" || command == "-v" || command == "version")
                {
                    Console.WriteLine("XAgent Manager " + App.Version);
                    return 0;
                }
                if (command == "--selftest")
                {
                    bool keep = args.Length > 1 && string.Equals(args[1], "--keep", StringComparison.OrdinalIgnoreCase);
                    return SelfTest.Run(keep);
                }
                if (command == "--doctor")
                    return Doctor();
                if (command == "--list")
                    return ListAgents();
                if (command == "--uitest")
                    return UiTest();
                if (command == "--snapshot")
                {
                    string screen = args.Length > 1 ? args[1] : "Dashboard";
                    return Snapshot(screen);
                }

                Console.Error.WriteLine("Unknown option: " + args[0]);
                Console.Error.WriteLine("Run xagent --help for usage.");
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("xagent: " + ex.Message);
                return 1;
            }
        }

        private static int RunTui()
        {
            AppPaths.Ensure();
            AppSettings settings = AppSettings.Load(AppPaths.SettingsFile);
            AppLog log = new AppLog(AppPaths.LogFile);
            App app = new App(settings, log, AppPaths.SettingsFile);
            int pruned = app.Backups.Prune(settings.BackupRetentionDays);
            if (pruned > 0)
                app.Toast(pruned + " old backup(s) pruned (retention " + settings.BackupRetentionDays + " days).");

            using (Terminal terminal = new Terminal())
            {
                app.Run(terminal);
            }
            return 0;
        }

        private static int Doctor()
        {
            AppPaths.Ensure();
            AppSettings settings = AppSettings.Load(AppPaths.SettingsFile);
            AppLog log = new AppLog(AppPaths.LogFile);
            EnvironmentSnapshot env = OpenCodeEnvironment.Discover(Directory.GetCurrentDirectory(), settings.AgentDirectoryOverride);
            AgentRepository repo = new AgentRepository(env, log);
            List<AgentRecord> agents = repo.Discover();

            Console.WriteLine("XAgent Manager " + App.Version + " \u00b7 doctor");
            Console.WriteLine();
            Console.WriteLine("  config root   " + env.PrimaryConfigDir);
            Console.WriteLine("  agent dir     " + env.PrimaryAgentDir);
            Console.WriteLine("  default agent " + (string.IsNullOrEmpty(env.DefaultAgent) ? "(not set)" : env.DefaultAgent));
            Console.WriteLine("  definitions   " + agents.Count);
            Console.WriteLine();

            Console.WriteLine("  config files");
            if (env.ConfigFiles.Count == 0)
                Console.WriteLine("    (none)");
            for (int i = 0; i < env.ConfigFiles.Count; i++)
                Console.WriteLine("    " + env.ConfigFiles[i].Path);

            Console.WriteLine();
            Console.WriteLine("  agent directories");
            if (env.AgentDirectories.Count == 0)
                Console.WriteLine("    (none)");
            for (int i = 0; i < env.AgentDirectories.Count; i++)
                Console.WriteLine("    " + env.AgentDirectories[i].Path);

            List<string> warnings = new List<string>(env.Warnings);
            warnings.AddRange(repo.Warnings);
            Console.WriteLine();
            Console.WriteLine("  warnings");
            if (warnings.Count == 0)
                Console.WriteLine("    none");
            for (int i = 0; i < warnings.Count; i++)
                Console.WriteLine("    ! " + warnings[i]);

            return 0;
        }

        private static int ListAgents()
        {
            AppPaths.Ensure();
            AppSettings settings = AppSettings.Load(AppPaths.SettingsFile);
            AppLog log = new AppLog(AppPaths.LogFile);
            EnvironmentSnapshot env = OpenCodeEnvironment.Discover(Directory.GetCurrentDirectory(), settings.AgentDirectoryOverride);
            AgentRepository repo = new AgentRepository(env, log);
            List<AgentRecord> agents = repo.Discover();

            int nameW = 20;
            int sourceW = 24;
            for (int i = 0; i < agents.Count; i++)
            {
                nameW = Math.Max(nameW, agents[i].Id.Length);
                sourceW = Math.Max(sourceW, agents[i].SourceShort.Length);
            }
            nameW = Math.Min(nameW, 30);
            sourceW = Math.Min(sourceW, 42);

            Console.WriteLine(TextUtil.PadRight("NAME", nameW) + " "
                + TextUtil.PadRight("SOURCE", sourceW) + " "
                + TextUtil.PadRight("MODE", 9) + " "
                + TextUtil.PadRight("STATUS", 10) + " "
                + "PATH");
            for (int i = 0; i < agents.Count; i++)
            {
                AgentRecord record = agents[i];
                Console.WriteLine(
                    TextUtil.PadRight(record.Id, nameW) + " "
                    + TextUtil.PadRight(record.SourceShort, sourceW) + " "
                    + TextUtil.PadRight(record.ModeLabel, 9) + " "
                    + TextUtil.PadRight(record.StatusLabel, 10) + " "
                    + (record.IsBuiltinDefault ? "(opencode built-in)" : record.SourcePath));
            }

            if (agents.Count == 0)
                Console.WriteLine("(no agent definitions found)");
            else
            {
                Console.WriteLine();
                Console.WriteLine(agents.Count + " agents");
            }
            return 0;
        }

        private static int Snapshot(string screen)
        {
            AppSettings settings = AppSettings.Load(AppPaths.SettingsFile);
            AppLog log = new AppLog(AppPaths.LogFile);
            App app = new App(settings, log, AppPaths.SettingsFile);
            app.NavigateTo(screen);
            Console.WriteLine(app.Snapshot(110, 34));
            return 0;
        }

        /// <summary>
        /// Drives every screen with safe keys (no destructive action can run:
        /// modals auto-close when there is no terminal). Catches crashes in
        /// drawing and key handling that a snapshot alone would miss.
        /// </summary>
        private static int UiTest()
        {
            string temp = Path.Combine(Path.GetTempPath(), "xagent-uitest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string previous = Environment.GetEnvironmentVariable("OPENCODE_CONFIG_DIR");
            Console.WriteLine("XAgent UI smoke test");
            Console.WriteLine("Sandbox: " + temp);

            try
            {
                Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", temp);
                Directory.CreateDirectory(Path.Combine(temp, "agents"));
                File.WriteAllText(Path.Combine(temp, "agents", "demo.md"),
                    "---\ndescription: demo agent\nmode: primary\n---\nDemo prompt.\n");
                File.WriteAllText(Path.Combine(temp, "opencode.jsonc"),
                    "{ \"$schema\": \"https://opencode.ai/config.json\", \"agents\": { \"inline\": { \"description\": \"inline agent\" } } }\n");

                AppSettings settings = AppSettings.Load(Path.Combine(temp, "settings.json"));
                AppLog log = new AppLog(Path.Combine(temp, "logs", "xagent.log"));
                log.Info("smoke test entry one");
                log.Warn("smoke test entry two with a longer message");
                App app = new App(settings, log, Path.Combine(temp, "settings.json"));

                // Keyboard navigation must still move the menu selection.
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                if (app.NavIndex != 1 || !app.NavFocused)
                {
                    Console.WriteLine("FAIL  keyboard nav down");
                    return 1;
                }
                app.SmokeKey(Key(ConsoleKey.UpArrow));
                if (app.NavIndex != 0)
                {
                    Console.WriteLine("FAIL  keyboard nav up");
                    return 1;
                }
                app.SmokeKey(Key(ConsoleKey.Enter));
                if (app.NavFocused)
                {
                    Console.WriteLine("FAIL  Enter should focus content");
                    return 1;
                }
                app.SmokeKey(Key(ConsoleKey.LeftArrow));
                if (!app.NavFocused)
                {
                    Console.WriteLine("FAIL  Left should return to the menu");
                    return 1;
                }

                // Mouse: click the Agents menu item, double-click to focus,
                // select and scroll rows, open actions, then return.
                app.SmokeMouse(new MouseEvent(5, 4, MouseAction.LeftClick));
                app.SmokeMouse(new MouseEvent(5, 4, MouseAction.DoubleClick));
                app.SmokeMouse(new MouseEvent(35, 6, MouseAction.Move));
                app.SmokeMouse(new MouseEvent(35, 6, MouseAction.LeftClick));
                app.SmokeMouse(new MouseEvent(35, 6, MouseAction.WheelDown));
                app.SmokeMouse(new MouseEvent(35, 6, MouseAction.DoubleClick));
                app.SmokeMouse(new MouseEvent(5, 3, MouseAction.LeftClick));
                app.SmokeMouse(new MouseEvent(5, 5, MouseAction.Move));
                app.SmokeMouse(new MouseEvent(40, 5, MouseAction.RightClick));

                // Dashboard
                app.SmokeKey(Key(ConsoleKey.Enter)); // focus content
                app.SmokeKey(Char('r'));
                app.SmokeKey(Key(ConsoleKey.LeftArrow)); // back to menu

                // Agents
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Spacebar));
                app.SmokeKey(Char('a'));
                app.SmokeKey(Char('f'));
                app.SmokeKey(Char('f'));
                app.SmokeKey(Char('f'));
                app.SmokeKey(Key(ConsoleKey.Enter)); // actions menu auto-closes
                app.SmokeKey(Char('c'));
                app.SmokeKey(Char('r'));
                app.SmokeKey(Key(ConsoleKey.LeftArrow));

                // Install Agent
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                for (int i = 0; i < 12; i++)
                    app.SmokeKey(Key(ConsoleKey.DownArrow));
                for (int i = 0; i < 6; i++)
                    app.SmokeKey(Key(ConsoleKey.RightArrow));
                for (int i = 0; i < 3; i++)
                    app.SmokeKey(Key(ConsoleKey.LeftArrow));
                app.SmokeKey(Key(ConsoleKey.Escape));

                // Profiles
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.UpArrow));
                app.SmokeKey(Key(ConsoleKey.PageDown));
                app.SmokeKey(Key(ConsoleKey.Home));
                app.SmokeKey(Key(ConsoleKey.Enter)); // set default (writes temp settings)
                app.SmokeKey(Key(ConsoleKey.LeftArrow));

                // Backups
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.UpArrow));
                app.SmokeKey(Key(ConsoleKey.Enter)); // actions menu auto-closes
                app.SmokeKey(Key(ConsoleKey.LeftArrow));

                // Settings
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                app.SmokeKey(Key(ConsoleKey.RightArrow));
                for (int i = 0; i < 7; i++)
                    app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.RightArrow));
                app.SmokeKey(Key(ConsoleKey.LeftArrow));
                app.SmokeKey(Key(ConsoleKey.Escape));

                // Logs
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.PageDown));
                app.SmokeKey(Key(ConsoleKey.End));
                app.SmokeKey(Key(ConsoleKey.Home));
                app.SmokeKey(Char('r'));
                app.SmokeKey(Char('c')); // confirm modal auto-closes
                app.SmokeKey(Key(ConsoleKey.LeftArrow));

                // Help
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.Enter));
                app.SmokeKey(Key(ConsoleKey.DownArrow));
                app.SmokeKey(Key(ConsoleKey.PageDown));
                app.SmokeKey(Key(ConsoleKey.End));
                app.SmokeKey(Key(ConsoleKey.Home));
                for (int i = 0; i < 6; i++)
                    app.SmokeKey(Key(ConsoleKey.Tab));
                app.SmokeKey(Key(ConsoleKey.LeftArrow));

                // Quit entry, without activating it.
                app.SmokeKey(Key(ConsoleKey.DownArrow));

                if (app.QuitRequested)
                {
                    Console.WriteLine("FAIL  unexpected quit");
                    return 1;
                }

                Console.WriteLine("PASS  all screens drew and handled keys");
                Console.WriteLine("Result: OK");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL  " + ex.GetType().Name + ": " + ex.Message);
                Console.WriteLine(ex.StackTrace);
                return 1;
            }
            finally
            {
                Environment.SetEnvironmentVariable("OPENCODE_CONFIG_DIR", previous);
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        private static ConsoleKeyInfo Key(ConsoleKey key)
        {
            return new ConsoleKeyInfo('\0', key, false, false, false);
        }

        private static ConsoleKeyInfo Char(char c)
        {
            return new ConsoleKeyInfo(c, ConsoleKey.A, false, false, false);
        }

        private static void ConfigureConsole()
        {
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
            try { Console.InputEncoding = new System.Text.UTF8Encoding(false); } catch { }
        }

        private static bool HasConsoleInput()
        {
            if (!AppPaths.IsWindows)
            {
                try { return isatty(0) != 0 && isatty(1) != 0; }
                catch { return true; }
            }

            try
            {
                bool available = Console.KeyAvailable;
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int isatty(int fd);

        private static void PrintHelp()
        {
            Console.WriteLine("XAgent Manager " + App.Version);
            Console.WriteLine("OpenCode agent manager and installer.");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  xagent                 open the interactive manager");
            Console.WriteLine("  xagent --doctor        show discovered paths and warnings");
            Console.WriteLine("  xagent --list          list agent definitions");
            Console.WriteLine("  xagent --selftest      run headless safety checks (--keep keeps the sandbox)");
            Console.WriteLine("  xagent --snapshot [s]  render one TUI frame as plain text");
            Console.WriteLine("  xagent --uitest        drive every screen headlessly");
            Console.WriteLine("  xagent --version       print the version");
            Console.WriteLine("  xagent --help          this help");
            Console.WriteLine();
            Console.WriteLine("The interactive manager uses arrow keys and Enter. Nothing in the");
            Console.WriteLine("OpenCode config is rewritten unless you explicitly install, backup");
            Console.WriteLine("or delete something from the UI.");
        }
    }
}
