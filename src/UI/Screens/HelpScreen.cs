using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class HelpScreen : Screen
    {
        private sealed class HelpTab
        {
            public string Title = "";
            public string Text = "";
        }

        private sealed class HelpLine
        {
            public string Text = "";
            public bool Header;
            public string Url;
        }

        private sealed class TabHit
        {
            public Rect Rect;
            public int Index;
        }

        private sealed class LinkHit
        {
            public Rect Rect;
            public string Url = "";
        }

        private List<HelpTab> _tabs = new List<HelpTab>();
        private List<TabHit> _tabHits = new List<TabHit>();
        private List<LinkHit> _linkHits = new List<LinkHit>();
        private int _tabIndex;
        private int _scroll;

        public override string Title { get { return "Help"; } }

        public override void OnEnter(App app)
        {
            string current = _tabs.Count > 0 && _tabIndex >= 0 && _tabIndex < _tabs.Count
                ? _tabs[_tabIndex].Title
                : "Keys";

            _tabs = BuildTabs(app);
            _tabIndex = 0;
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].Title == current)
                {
                    _tabIndex = i;
                    break;
                }
            }
            _scroll = 0;
        }

        private static List<HelpTab> BuildTabs(App app)
        {
            List<HelpTab> tabs = new List<HelpTab>();
            tabs.Add(Tab("Keys", KeysText));
            tabs.Add(Tab("Agents", AgentsText));
            tabs.Add(Tab("Safety", SafetyText));
            tabs.Add(Tab("Recovery", RecoveryText));
            tabs.Add(Tab("Paths", PathsText(app)));
            tabs.Add(Tab("CLI", CliText));
            tabs.Add(Tab("About", AboutText(app)));
            return tabs;
        }

        private static HelpTab Tab(string title, string text)
        {
            HelpTab tab = new HelpTab();
            tab.Title = title;
            tab.Text = text;
            return tab;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            if (_tabs.Count == 0)
                return;

            DrawTabs(frame, area);

            int contentTop = area.Y + 2;
            int contentBottom = area.Bottom - 1;
            int height = Math.Max(1, contentBottom - contentTop);

            List<HelpLine> lines = RenderLines(_tabs[_tabIndex].Text, area.W);
            int max = Math.Max(0, lines.Count - height);
            if (_scroll > max) _scroll = max;
            if (_scroll < 0) _scroll = 0;

            _linkHits.Clear();
            for (int i = 0; i < height && _scroll + i < lines.Count; i++)
            {
                HelpLine line = lines[_scroll + i];
                int y = contentTop + i;
                if (line.Header)
                {
                    frame.Put(area.X, y, line.Text, Tone.Accent);
                    int used = line.Text.Length + 2;
                    if (area.W > used)
                        frame.HLine(area.X + used, y, area.W - used, '\u2500', Tone.Border);
                }
                else
                {
                    frame.Put(area.X, y, line.Text, line.Url == null ? Tone.Default : Tone.Link);
                    if (line.Url != null)
                    {
                        LinkHit hit = new LinkHit();
                        hit.Rect = new Rect(area.X, y, Math.Min(area.W, Math.Max(1, line.Text.Length)), 1);
                        hit.Url = line.Url;
                        _linkHits.Add(hit);
                    }
                }
            }

            string position = "line " + (_scroll + 1) + "-" + Math.Min(lines.Count, _scroll + height) + " of " + lines.Count;
            frame.Put(area.X, area.Bottom - 1, "Tab: next topic", Tone.Dim);
            frame.Put(area.Right - position.Length, area.Bottom - 1, position, Tone.Dim);
        }

        private void DrawTabs(Frame frame, Rect area)
        {
            _tabHits.Clear();
            if (_tabs.Count == 0)
                return;

            string[] labels = new string[_tabs.Count];
            int total = 0;
            for (int i = 0; i < _tabs.Count; i++)
            {
                labels[i] = " " + _tabs[i].Title.ToUpperInvariant() + " ";
                total += labels[i].Length + 1;
            }
            total -= 1;

            bool allFit = total <= area.W;
            int start = allFit ? 0 : _tabIndex;
            int x = area.X;

            if (!allFit && start > 0)
            {
                frame.Put(x, area.Y, "\u2039", Tone.Dim);
                x += 2;
            }

            for (int i = start; i < _tabs.Count; i++)
            {
                int reserve = (!allFit && i < _tabs.Count - 1) ? 2 : 0;
                if (x + labels[i].Length > area.Right - reserve)
                    break;

                if (i == _tabIndex)
                {
                    frame.FillRect(new Rect(x, area.Y, labels[i].Length, 1), ' ', Tone.AccentInverse);
                    frame.Put(x, area.Y, labels[i], Tone.AccentInverse);
                }
                else
                {
                    frame.Put(x, area.Y, labels[i], Tone.Dim);
                }

                TabHit hit = new TabHit();
                hit.Rect = new Rect(x, area.Y, labels[i].Length, 1);
                hit.Index = i;
                _tabHits.Add(hit);
                x += labels[i].Length + 1;
            }

            if (!allFit && x < area.Right)
                frame.Put(area.Right - 1, area.Y, "\u203a", Tone.Dim);

            frame.HLine(area.X, area.Y + 1, area.W, '\u2500', Tone.Border);
        }

        private static List<HelpLine> RenderLines(string text, int width)
        {
            List<HelpLine> result = new List<HelpLine>();
            string[] raw = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i];

                if (line.StartsWith("# ", StringComparison.Ordinal))
                {
                    if (result.Count > 0 && result[result.Count - 1].Text.Length > 0)
                        result.Add(new HelpLine());
                    HelpLine header = new HelpLine();
                    header.Header = true;
                    header.Text = line.Substring(2).Trim();
                    result.Add(header);
                    continue;
                }

                int linkAt = line.IndexOf("@LINK ", StringComparison.Ordinal);
                string url = null;
                if (linkAt >= 0)
                {
                    url = line.Substring(linkAt + 6).Trim();
                    line = line.Substring(0, linkAt) + url;
                }

                if (line.Length <= width)
                {
                    HelpLine single = new HelpLine();
                    single.Text = line;
                    single.Url = url;
                    result.Add(single);
                }
                else
                {
                    List<string> wrapped = TextUtil.Wrap(line, width);
                    for (int j = 0; j < wrapped.Count; j++)
                    {
                        HelpLine item = new HelpLine();
                        item.Text = wrapped[j];
                        item.Url = j == 0 ? url : null;
                        result.Add(item);
                    }
                }
            }

            while (result.Count > 0 && !result[result.Count - 1].Header && result[result.Count - 1].Text.Length == 0)
                result.RemoveAt(result.Count - 1);

            return result;
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Tab)
            {
                SwitchTab((key.Modifiers & ConsoleModifiers.Shift) != 0 ? -1 : 1);
                return true;
            }
            if (key.Key == ConsoleKey.UpArrow) { _scroll = Math.Max(0, _scroll - 1); return true; }
            if (key.Key == ConsoleKey.DownArrow) { _scroll++; return true; }
            if (key.Key == ConsoleKey.PageUp) { _scroll = Math.Max(0, _scroll - 10); return true; }
            if (key.Key == ConsoleKey.PageDown) { _scroll += 10; return true; }
            if (key.Key == ConsoleKey.Home) { _scroll = 0; return true; }
            if (key.Key == ConsoleKey.End) { _scroll = int.MaxValue / 2; return true; }

            char c = char.ToLowerInvariant(key.KeyChar);
            if (c == 'h') { SwitchTab(-1); return true; }
            if (c == 'l') { SwitchTab(1); return true; }

            if (key.KeyChar >= '1' && key.KeyChar <= '9')
            {
                int index = key.KeyChar - '1';
                if (index >= 0 && index < _tabs.Count)
                {
                    _tabIndex = index;
                    _scroll = 0;
                    return true;
                }
            }
            return false;
        }

        private void SwitchTab(int delta)
        {
            if (_tabs.Count == 0)
                return;
            _tabIndex = (_tabIndex + delta + _tabs.Count) % _tabs.Count;
            _scroll = 0;
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (mouse.Action == MouseAction.WheelUp)
            {
                _scroll = Math.Max(0, _scroll - 3);
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                _scroll += 3;
                return true;
            }

            if (mouse.Action == MouseAction.LeftClick || mouse.Action == MouseAction.DoubleClick)
            {
                for (int i = 0; i < _tabHits.Count; i++)
                {
                    if (!_tabHits[i].Rect.Contains(mouse.X, mouse.Y))
                        continue;
                    if (_tabIndex != _tabHits[i].Index)
                    {
                        _tabIndex = _tabHits[i].Index;
                        _scroll = 0;
                    }
                    return true;
                }
            }

            if (mouse.Action == MouseAction.LeftClick)
            {
                for (int i = 0; i < _linkHits.Count; i++)
                {
                    if (!_linkHits[i].Rect.Contains(mouse.X, mouse.Y))
                        continue;

                    string url = _linkHits[i].Url;
                    if (UrlLauncher.Open(url))
                        app.Toast("Opened " + url);
                    else
                        app.ShowMessage("Cannot open browser", "Open this URL manually:\n" + url);
                    return true;
                }
            }
            return false;
        }

        public override bool VimNavigation
        {
            get { return true; }
        }

        public override string Hints
        {
            get { return "Tab switch   \u2191\u2193 scroll   PgUp/PgDn   Home/End   click tabs/links"; }
        }

        private const string KeysText =
@"# NAVIGATION
  Up / Down / Left / Right   move through the menu
  Enter                     open the selected item
  Esc / Left                return to the menu
  F1                        open Help
  ?                         open Help
  Tab                       next field or pane
  q (menu)                  quit
  Ctrl+Q / Ctrl+C           quit

# LISTS
  j / k                     next / previous
  g / G                     first / last
  Ctrl+D / Ctrl+U           half page down / up
  Space                     select or deselect a row
  Enter                     open actions
  a / c                     select all shown / clear
  f                         cycle filter
  i                         install a new agent
  r                         refresh

# FORMS
  Up / Down                 move between fields
  Left / Right              change a choice
  Tab / Shift+Tab           next / previous field
  Enter                     edit a value or activate
  PgUp / PgDn               scroll the prompt preview

# MOUSE
  Click                     select a menu item or row
  Move                      highlight follows the pointer
  Double-click              open / activate
  Wheel                     scroll lists
  Right-click               back / cancel
  Click outside             close a popup (same as Esc)

# EDITOR
  Ctrl+S                    save
  Esc                       cancel
  Enter                     new line
  Ctrl+Left / Right         word jump
  Ctrl+Backspace / Delete   word delete
  Ctrl+Home / End           start / end of document
";

        private const string AgentsText =
@"# THE LIST
  One row per definition. The same ID can appear more than once:
  a Markdown file, an inline config entry, or both.

  Built-in OpenCode agents with no file or config entry are listed
  too. They are info-only and cannot be selected.

# STATUS
  active      normal agent file or inline entry
  default     the current default_agent
  disabled    disabled in the file or by a config entry
  override    config entry (or merged file) overrides a built-in
  inline      defined only under agents.* in a config file
  built-in    provided by OpenCode, no file to edit
  unknown     the recorded source file is missing
  hidden      maintenance agent, not in the primary picker

# ACTIONS
  Info        full details for the highlighted row
  Edit        edit the source: Markdown file or JSONC config
  Backup      copy selected sources into the backup store
  Delete      remove selected definitions
                with backup: restorable
                permanently: no backup, type DELETE

# INSTALLING
  Evil is the default name and default profile. Any name works; the file is
  <slug>.md and the slug becomes the agent ID.

  If the ID already exists you choose:
    - Replace existing (every affected file is backed up first)
    - Create with a different name
    - Cancel

  A Markdown agent can share an ID with a config entry. The config
  entry wins for fields it sets; use Info to inspect both rows.

# MANAGED
  Managed = created by XAgent (marker at the end of the file).
  Safe to replace. Other definitions come from OpenCode or your
  own config. Use Info to see which is which.

# PICKER
  The OpenCode agent picker lists primary agents only. Subagents,
  hidden maintenance agents and disabled agents do not appear
  there, but they are still listed here. Press f to filter to
  picker-eligible rows.
";

        private const string SafetyText =
@"# WHAT IS WRITTEN
  Install writes a Markdown agent under the discovered agents/
  directory. It never rewrites opencode.jsonc.

  Config files change only when you explicitly:
    - edit an inline agent
    - delete an inline agent
    - restore a backup

# BACKUPS
  Every overwrite, edit, delete-with-backup and pre-restore copy is
  stored under the XAgent backup directory with a meta.json that
  records the original path, agent IDs, reason and time.

  Backups are independent of the current config. Restore them from
  the Backups screen at any time.

# VALIDATION
  JSONC edits are span edits: comments, formatting and unrelated
  settings survive. The result is re-parsed before writing.

  Writes are atomic (temp file + replace). If anything fails, the
  original file is left in place.

# DELETE MODES
  With backup   can be restored from the Backups screen
  Permanent     no copy is kept; requires typing DELETE
";

        private const string RecoveryText =
@"# COMMON WARNINGS
  Legacy ~/.opencode detected
    OpenCode V2 may ignore agents stored there. Move the .md file
    to ~/.config/opencode/agents/ (or install it again) and keep a
    copy.

  Both opencode.json and opencode.jsonc exist
    OpenCode may read only one. Decide which is current, back up
    the other, then rename or delete it.

  Invalid JSONC in a path
    OpenCode can ignore the whole file. Open the config with
    Agents -> Edit, fix the trailing comma or quote, then save.
    XAgent refuses to write invalid JSONC.

  default_agent has no matching agent
    The default points to a deleted agent. Set another
    default_agent in opencode.jsonc, or install the missing agent
    again.

  No agent directory found
    Normal on a fresh setup. XAgent creates the directory during
    install.

# A SOURCE IS MISSING (unknown)
  Press r to refresh. If the file was deleted by mistake, restore
  it from the Backups screen. A stale default_agent or instructions
  entry may also need cleanup in opencode.jsonc.

# INSTRUCTIONS REFERENCE A DELETED FILE
  OpenCode may report a missing instruction file. Either restore the
  file, or remove that path from the instructions array in
  opencode.jsonc (use Edit on the config).

# AN AGENT DOES NOT SHOW UP IN OPENCODE
  1. Run: xagent --doctor
  2. Confirm the config root matches what OpenCode reads.
  3. Check that the file is <agent dir>/<name>.md.
  4. Check default_agent in opencode.jsonc.
  5. Run /reload in OpenCode.

# EDIT OR RESTORE FAILS
  Close whatever holds the file, check that it is not read-only,
  and retry. Writes are atomic, so a failure leaves the original.
  Restores make a pre-restore backup first.

# BACKUPS
  Backups screen -> Enter -> Restore backup. The current file is
  backed up again before the restore.

# TERMINAL TOO SMALL
  Resize to at least 72 x 20.

# AN AGENT ASKS TOO MUCH OR TOO LITTLE
  Open the agent with Edit and adjust its permissions block, or
  reinstall with Inherit / Trusted / Strict. XAgent does not bypass
  OpenCode permissions; it only writes normal rules.
";

        private static string PathsText(App app)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# OPENCODE\n");
            sb.Append("  config root    ").Append(app.Env.PrimaryConfigDir).Append('\n');
            sb.Append("  agent dir      ").Append(app.Env.PrimaryAgentDir).Append('\n');
            sb.Append("  config files   ").Append(app.Env.ConfigFiles.Count).Append('\n');
            sb.Append("  default agent  ").Append(string.IsNullOrEmpty(app.Env.DefaultAgent) ? "(not set)" : app.Env.DefaultAgent).Append('\n');
            sb.Append('\n');

            sb.Append("# XAGENT DATA\n");
            sb.Append("  backups        ").Append(app.Backups.Root).Append('\n');
            sb.Append("  logs           ").Append(app.Log.FilePath).Append('\n');
            sb.Append("  settings       ").Append(AppPaths.SettingsFile).Append('\n');
            sb.Append('\n');

            sb.Append("# DISCOVERY ORDER\n");
            sb.Append("  Global:\n");
            sb.Append("    OPENCODE_CONFIG_DIR (authoritative when set)\n");
            sb.Append("    XDG_CONFIG_HOME/opencode\n");
            sb.Append("    ~/.config/opencode\n");
            sb.Append("    %APPDATA%/opencode\n");
            sb.Append("    legacy ~/.opencode\n");
            sb.Append("  Project:\n");
            sb.Append("    .opencode and opencode.json(c) from the current directory up\n");
            sb.Append('\n');
            sb.Append("  Both agent/ and agents/ are read, and both opencode.json\n");
            sb.Append("  and opencode.jsonc.\n");
            sb.Append('\n');

            sb.Append("# ENVIRONMENT\n");
            sb.Append("  OPENCODE_CONFIG_DIR   makes one config dir authoritative\n");
            sb.Append("  XAGENT_HOME           moves XAgent's own data\n");
            sb.Append("  XDG_CONFIG_HOME       standard config base\n");
            sb.Append('\n');

            sb.Append("# ON-DISK FORMAT\n");
            sb.Append("  Agents    ").Append("<agent dir>").Append(Path.DirectorySeparatorChar).Append("<name>.md").Append('\n');
            sb.Append("  Inline    agents.<id> in opencode.jsonc\n");
            sb.Append("  Backups   <backup dir>/<timestamp>_<agent>_<id>/\n");
            return sb.ToString();
        }

        private static string AboutText(App app)
        {
            return
"# XAGENT MANAGER\n" +
"  Version " + App.Version + "\n" +
"  OpenCode agent manager and installer.\n" +
"  License: MIT\n\n" +
"# AUTHOR\n" +
"  drxnnz\n" +
"  @LINK https://github.com/drxnnz/\n\n" +
"# PROJECT\n" +
"  xAgent-opencode\n" +
"  @LINK https://github.com/drxnnz/xAgent-opencode/\n\n" +
"# CREDITS\n" +
"  Built for OpenCode\n" +
"  @LINK https://opencode.ai\n" +
"  Runs on .NET Framework (Windows) and Mono (Linux/macOS).\n\n" +
"# THANKS\n" +
"  Everyone testing the manager and reporting layout,\n" +
"  input and edge-case bugs.\n";
        }

        private const string CliText =
@"# COMMANDS
  xagent                  open the interactive manager
  xagent --doctor         show discovered paths and warnings
  xagent --list           list agent definitions
  xagent --selftest       run headless safety checks
          --keep          keep the test sandbox
  xagent --uitest         drive every screen headlessly
  xagent --snapshot [s]   render one TUI frame as plain text
  xagent --version        print the version
  xagent --help           print usage

# EXAMPLES
  xagent
  xagent --doctor
  xagent --snapshot Agents
  xagent --selftest

# EXIT CODES
  0   success
  1   error or failed self-test
  2   unknown command-line option
";
    }
}
