using System;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class SettingsScreen : Screen
    {
        private int _row;
        private string _defaultName = "";
        private string _agentDir = "";
        private string _retention = "30";
        private bool _confirm = true;
        private bool _managedOnly;
        private bool _loaded;
        private bool _dirty;
        private int _rowsTop;

        public override string Title { get { return "Settings"; } }

        public override void OnEnter(App app)
        {
            if (!_loaded || !_dirty)
                Load(app);
        }

        private void Load(App app)
        {
            _defaultName = app.Settings.DefaultAgentName;
            _agentDir = app.Settings.AgentDirectoryOverride;
            _retention = app.Settings.BackupRetentionDays.ToString();
            _confirm = app.Settings.ConfirmDestructive;
            _managedOnly = app.Settings.ShowManagedOnly;
            _loaded = true;
            _dirty = false;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            int y = area.Y;
            frame.Put(area.X, y++, "Preferences are stored in " + AppPaths.SettingsFile, Tone.Dim);
            y++;

            int labelWidth = Math.Min(24, Math.Max(16, area.W / 3));
            _rowsTop = y;
            int buttonWidth = UniformButtonWidth("Save", "Cancel");
            Row(frame, area, ref y, 0, "Default agent name", string.IsNullOrEmpty(_defaultName) ? "(empty)" : _defaultName, false, labelWidth);
            Row(frame, area, ref y, 1, "Agent directory", string.IsNullOrEmpty(_agentDir) ? "(auto)" : _agentDir, false, labelWidth);
            Row(frame, area, ref y, 2, "Backup retention", _retention + " days", false, labelWidth);
            Row(frame, area, ref y, 3, "Confirm destructive", _confirm ? "on" : "off", true, labelWidth);
            Row(frame, area, ref y, 4, "Managed filter", _managedOnly ? "on" : "off", true, labelWidth);
            Row(frame, area, ref y, 5, ButtonText("Save", buttonWidth), "", false, labelWidth);
            Row(frame, area, ref y, 6, ButtonText("Cancel", buttonWidth), "", false, labelWidth);

            y++;
            if (area.Bottom - y > 8)
            {
                Section(frame, area, ref y, "RESOLVED PATHS");
                LabelValue(frame, area.X, y++, 14, area.W, "config root", app.Env.PrimaryConfigDir, Tone.Default);
                LabelValue(frame, area.X, y++, 14, area.W, "agent dir", app.Env.PrimaryAgentDir, Tone.Default);
                LabelValue(frame, area.X, y++, 14, area.W, "backups", app.Backups.Root, Tone.Default);
                LabelValue(frame, area.X, y++, 14, area.W, "log", app.Log.FilePath, Tone.Default);
                LabelValue(frame, area.X, y++, 14, area.W, "settings", AppPaths.SettingsFile, Tone.Default);
            }
        }

        private void Row(Frame frame, Rect area, ref int y, int index, string label, string value, bool toggle, int labelWidth)
        {
            bool current = _row == index;
            if (current)
                frame.FillRect(new Rect(area.X, y, area.W, 1), ' ', Tone.SelectedDim);

            Tone labelTone = current ? Tone.Selected : Tone.Dim;
            Tone valueTone = current ? Tone.Selected : (toggle ? Tone.Default : Tone.Bright);
            frame.Put(area.X, y, TextUtil.PadRight(label, labelWidth), labelTone);

            int x = area.X + labelWidth;
            int width = Math.Max(4, area.W - labelWidth);
            if (toggle)
            {
                frame.Put(x, y, "\u2039 " + value.PadRight(3) + " \u203a", valueTone);
            }
            else if (value.Length > 0)
            {
                frame.Put(x, y, TextUtil.Fit(value, width), valueTone);
            }
            y++;
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Tab)
            {
                int direction = (key.Modifiers & ConsoleModifiers.Shift) != 0 ? -1 : 1;
                _row = (_row + direction + 7) % 7;
                return true;
            }
            if (key.Key == ConsoleKey.UpArrow)
            {
                _row = (_row - 1 + 7) % 7;
                return true;
            }
            if (key.Key == ConsoleKey.DownArrow)
            {
                _row = (_row + 1) % 7;
                return true;
            }
            if (key.Key == ConsoleKey.LeftArrow || key.Key == ConsoleKey.RightArrow)
            {
                ToggleOrMove(key.Key == ConsoleKey.RightArrow ? 1 : -1);
                return true;
            }
            if (key.Key == ConsoleKey.Enter || key.Key == ConsoleKey.Spacebar)
            {
                Activate(app);
                return true;
            }
            return false;
        }

        private void ToggleOrMove(int direction)
        {
            if (_row == 3)
            {
                _confirm = !_confirm;
                _dirty = true;
            }
            else if (_row == 4)
            {
                _managedOnly = !_managedOnly;
                _dirty = true;
            }
            else
            {
                _row = (_row + direction + 7) % 7;
            }
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (mouse.Action == MouseAction.WheelUp)
            {
                _row = (_row - 1 + 7) % 7;
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                _row = (_row + 1) % 7;
                return true;
            }
            if (mouse.Action == MouseAction.Move)
            {
                int hover = mouse.Y - _rowsTop;
                if (hover < 0 || hover >= 7 || hover == _row)
                    return false;
                _row = hover;
                return true;
            }

            int index = mouse.Y - _rowsTop;
            if (index < 0 || index >= 7)
                return false;

            _row = index;
            if (mouse.Action == MouseAction.LeftClick)
            {
                if (index == 3) { _confirm = !_confirm; _dirty = true; }
                else if (index == 4) { _managedOnly = !_managedOnly; _dirty = true; }
                else if (index >= 5) Activate(app);
                return true;
            }
            if (mouse.Action == MouseAction.DoubleClick)
            {
                if (index <= 2)
                    Activate(app);
                return true;
            }
            return false;
        }

        private void Activate(App app)
        {
            if (_row == 0)
            {
                string result = app.ShowInput("Default agent name", "Prefilled name when installing an agent.", _defaultName, null);
                if (result != null) { _defaultName = result.Trim(); _dirty = true; }
            }
            else if (_row == 1)
            {
                string result = app.ShowInput("Agent directory", "Override the directory XAgent installs into. Empty means auto-discover.", _agentDir, null);
                if (result != null) { _agentDir = result.Trim(); _dirty = true; }
            }
            else if (_row == 2)
            {
                string result = app.ShowInput("Backup retention", "Days to keep backups. 0 keeps them forever.", _retention,
                    delegate(string value)
                    {
                        int days;
                        if (!int.TryParse(value.Trim(), out days) || days < 0)
                            return "Enter 0 or a positive whole number.";
                        return null;
                    });
                if (result != null) { _retention = result.Trim(); _dirty = true; }
            }
            else if (_row == 3)
            {
                _confirm = !_confirm;
                _dirty = true;
            }
            else if (_row == 4)
            {
                _managedOnly = !_managedOnly;
                _dirty = true;
            }
            else if (_row == 5)
            {
                Save(app);
            }
            else if (_row == 6)
            {
                Load(app);
                app.Toast("Changes discarded.");
            }
        }

        private void Save(App app)
        {
            int days;
            if (!int.TryParse(_retention, out days) || days < 0)
            {
                app.ShowMessage("Invalid retention", "Backup retention must be 0 or a positive whole number.");
                return;
            }

            app.Settings.DefaultAgentName = string.IsNullOrWhiteSpace(_defaultName) ? "Evil" : _defaultName.Trim();
            app.Settings.AgentDirectoryOverride = _agentDir.Trim();
            app.Settings.BackupRetentionDays = days;
            app.Settings.ConfirmDestructive = _confirm;
            app.Settings.ShowManagedOnly = _managedOnly;
            app.SaveSettings();
            app.ReloadEnvironment();
            app.RefreshAgents();
            app.Backups.Prune(days);
            _dirty = false;
            app.Toast("Settings saved.");
        }

        public override string Hints
        {
            get { return "\u2191\u2193 field   \u2190\u2192 change   Enter edit/activate"; }
        }
    }
}
