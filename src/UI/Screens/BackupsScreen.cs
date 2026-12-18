using System;
using System.Collections.Generic;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class BackupsScreen : Screen
    {
        private List<BackupEntry> _entries = new List<BackupEntry>();
        private int _index;
        private int _offset;
        private int _visible = 10;
        private int _rowsTop;
        private int _rowsHeight;

        public override string Title { get { return "Backups"; } }

        public override void OnEnter(App app)
        {
            string current = _index >= 0 && _index < _entries.Count ? _entries[_index].Directory : null;
            _entries = app.Backups.List();
            if (current != null)
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (string.Equals(_entries[i].Directory, current, StringComparison.OrdinalIgnoreCase))
                    {
                        _index = i;
                        break;
                    }
                }
            }
            Clamp();
        }

        private void Clamp()
        {
            if (_entries.Count == 0)
            {
                _index = 0;
                _offset = 0;
                return;
            }
            if (_index < 0) _index = 0;
            if (_index >= _entries.Count) _index = _entries.Count - 1;
            if (_index < _offset) _offset = _index;
            if (_index >= _offset + _visible) _offset = _index - _visible + 1;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            frame.Put(area.X, area.Y, TextUtil.Fit(_entries.Count + " backups \u00b7 " + app.Backups.Root, area.W), Tone.Dim);

            if (_entries.Count == 0)
            {
                EmptyState(frame, area, "No backups yet", "A backup is stored before every overwrite or delete-with-backup.");
                return;
            }

            int detailTop = area.Bottom - 4;
            int rowsTop = area.Y + 2;
            int rowsHeight = Math.Max(1, detailTop - rowsTop);
            _visible = rowsHeight;
            _rowsTop = rowsTop;
            _rowsHeight = rowsHeight;
            Clamp();

            int whenW = 16;
            int agentW = Math.Min(18, Math.Max(10, area.W / 5));
            int kindW = 8;
            int sizeW = 8;
            int sourceW = Math.Max(10, area.W - whenW - agentW - kindW - sizeW - 4);

            string header = TextUtil.PadRight("WHEN", whenW) + " "
                + TextUtil.PadRight("AGENT", agentW) + " "
                + TextUtil.PadRight("KIND", kindW) + " "
                + TextUtil.PadRight("SOURCE", sourceW) + " "
                + TextUtil.PadRight("SIZE", sizeW);
            frame.Put(area.X, area.Y + 1, TextUtil.Fit(header, area.W), Tone.Dim);

            for (int row = 0; row < rowsHeight; row++)
            {
                int i = _offset + row;
                if (i >= _entries.Count)
                    break;

                BackupEntry entry = _entries[i];
                int y = rowsTop + row;
                bool current = i == _index;
                if (current)
                    frame.FillRect(new Rect(area.X, y, area.W, 1), ' ', focused ? Tone.Selected : Tone.SelectedDim);

                Tone tone = current ? (focused ? Tone.Selected : Tone.SelectedDim) : Tone.Default;
                int x = area.X;
                frame.Put(x, y, TextUtil.PadRight(TextUtil.Clock(entry.CreatedUtc), whenW), tone); x += whenW + 1;
                frame.Put(x, y, TextUtil.PadRight(entry.AgentIds, agentW), current ? tone : Tone.Bright); x += agentW + 1;
                frame.Put(x, y, TextUtil.PadRight(entry.Kind, kindW), current ? tone : (entry.Kind == "config" ? Tone.Info : Tone.Dim)); x += kindW + 1;
                frame.Put(x, y, TextUtil.PadRight(entry.OriginalPath, sourceW), current ? tone : Tone.Dim); x += sourceW + 1;
                frame.Put(x, y, TextUtil.PadRight(TextUtil.HumanSize(entry.Size), sizeW), current ? tone : Tone.Default);
            }

            frame.HLine(area.X, detailTop, area.W, '\u2500', Tone.Border);
            BackupEntry selected = _entries[_index];
            frame.Put(area.X, detailTop + 1, TextUtil.Fit(selected.OriginalPath, area.W), Tone.Default);
            frame.Put(area.X, detailTop + 2, TextUtil.Fit("Payload  " + selected.PayloadPath, area.W), Tone.Dim);
            frame.Put(area.X, detailTop + 3,
                TextUtil.Fit("Reason " + selected.Reason + "   \u00b7   Tool " + selected.ToolVersion + "   \u00b7   " + TextUtil.HumanSize(selected.Size), area.W),
                Tone.Dim);
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: if (_index > 0) _index--; return true;
                case ConsoleKey.DownArrow: if (_index < _entries.Count - 1) _index++; return true;
                case ConsoleKey.PageUp: _index = Math.Max(0, _index - Math.Max(1, _visible - 1)); return true;
                case ConsoleKey.PageDown: _index = Math.Min(Math.Max(0, _entries.Count - 1), _index + Math.Max(1, _visible - 1)); return true;
                case ConsoleKey.Home: _index = 0; return true;
                case ConsoleKey.End: _index = Math.Max(0, _entries.Count - 1); return true;
                case ConsoleKey.Enter: OpenActions(app); return true;
            }

            if (char.ToLowerInvariant(key.KeyChar) == 'r')
            {
                OnEnter(app);
                app.Toast("Backup list refreshed.");
                return true;
            }
            return false;
        }

        private void OpenActions(App app)
        {
            if (_entries.Count == 0)
                return;

            BackupEntry entry = _entries[_index];
            int choice = app.ShowMenu(
                "Backup actions",
                entry.DisplayName + "\n" + entry.OriginalPath + "\n" + TextUtil.Clock(entry.CreatedUtc) + "  \u00b7  " + TextUtil.HumanSize(entry.Size),
                new string[] { "Restore backup", "Delete backup", "Cancel" },
                0,
                new int[] { 1 });

            if (choice == 0)
            {
                bool knownTarget = IsUnderKnownRoot(app, entry.OriginalPath);
                string warning = knownTarget
                    ? ""
                    : "\n\nWarning: this target is outside the discovered OpenCode config roots. Restore only if you recognize the path.";

                int confirm = app.ShowMenu(
                    "Restore backup",
                    "Restore this backup over:\n" + entry.OriginalPath + warning + "\n\nThe current file is backed up first.",
                    new string[] { "Restore", "Cancel" },
                    1,
                    new int[] { 0 });
                if (confirm != 0)
                    return;

                try
                {
                    app.Backups.Restore(entry);
                    app.ReloadEnvironment();
                    app.RefreshAgents();
                    app.ShowMessage("Restored", "Backup restored to:\n" + entry.OriginalPath);
                    OnEnter(app);
                }
                catch (Exception ex)
                {
                    app.ShowMessage("Restore failed", ex.Message);
                }
            }
            else if (choice == 1)
            {
                int confirm = app.ShowMenu(
                    "Delete backup",
                    "Permanently delete this backup?\n\n" + entry.Directory + "\n\nIt cannot be restored afterwards.",
                    new string[] { "Delete backup", "Cancel" },
                    1,
                    new int[] { 0 });
                if (confirm != 0)
                    return;

                try
                {
                    app.Backups.Delete(entry);
                    OnEnter(app);
                    app.Toast("Backup deleted.");
                }
                catch (Exception ex)
                {
                    app.ShowMessage("Delete failed", ex.Message);
                }
            }
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (_entries.Count == 0)
                return false;

            if (mouse.Action == MouseAction.WheelUp)
            {
                _index = Math.Max(0, _index - 3);
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                _index = Math.Min(_entries.Count - 1, _index + 3);
                return true;
            }
            if (mouse.Action == MouseAction.Move)
            {
                if (mouse.Y < _rowsTop || mouse.Y >= _rowsTop + _rowsHeight)
                    return false;
                int hover = _offset + (mouse.Y - _rowsTop);
                if (hover < 0 || hover >= _entries.Count || hover == _index)
                    return false;
                _index = hover;
                return true;
            }
            if (mouse.Y < _rowsTop || mouse.Y >= _rowsTop + _rowsHeight)
                return false;

            int index = _offset + (mouse.Y - _rowsTop);
            if (index < 0 || index >= _entries.Count)
                return false;

            if (mouse.Action == MouseAction.LeftClick)
            {
                _index = index;
                return true;
            }
            if (mouse.Action == MouseAction.DoubleClick)
            {
                _index = index;
                OpenActions(app);
                return true;
            }
            return false;
        }

        public override bool VimNavigation
        {
            get { return true; }
        }

        private static bool IsUnderKnownRoot(App app, string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            if (OpenCodeEnvironment.IsUnder(app.Env.PrimaryConfigDir, path))
                return true;
            for (int i = 0; i < app.Env.AgentDirectories.Count; i++)
            {
                if (OpenCodeEnvironment.IsUnder(app.Env.AgentDirectories[i].Path, path))
                    return true;
            }
            for (int i = 0; i < app.Env.ConfigFiles.Count; i++)
            {
                if (OpenCodeEnvironment.IsUnder(System.IO.Path.GetDirectoryName(app.Env.ConfigFiles[i].Path), path))
                    return true;
            }
            return false;
        }

        public override string Hints
        {
            get { return "\u2191\u2193 move   Enter actions   r refresh"; }
        }
    }
}
