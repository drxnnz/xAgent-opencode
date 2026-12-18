using System;
using System.Collections.Generic;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class ProfilesScreen : Screen
    {
        private List<ProfileDefinition> _profiles = new List<ProfileDefinition>();
        private int _index;
        private int _scroll;
        private int _visiblePromptLines = 10;
        private int _listTop;

        public override string Title { get { return "Profiles"; } }

        public override void OnEnter(App app)
        {
            string currentId = _index >= 0 && _index < _profiles.Count ? _profiles[_index].Id : app.Settings.LastProfile;
            _profiles = ProfileCatalog.All(app.Settings);
            for (int i = 0; i < _profiles.Count; i++)
            {
                if (string.Equals(_profiles[i].Id, currentId, StringComparison.OrdinalIgnoreCase))
                {
                    _index = i;
                    break;
                }
            }
            if (_index < 0 || _index >= _profiles.Count)
                _index = 0;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            if (_profiles.Count == 0)
                return;

            int leftWidth = Math.Min(30, Math.Max(22, area.W / 3));
            int x = area.X;
            int y = area.Y;

            frame.Put(x, y++, "PROFILE", Tone.Dim);
            frame.Put(x, y++, "\u25cf = default profile", Tone.Dim);
            y++;
            _listTop = y;

            for (int i = 0; i < _profiles.Count; i++)
            {
                ProfileDefinition profile = _profiles[i];
                bool current = i == _index;
                if (current)
                    frame.FillRect(new Rect(x, y, leftWidth, 2), ' ', Tone.SelectedDim);

                string marker = string.Equals(profile.Id, app.Settings.LastProfile, StringComparison.OrdinalIgnoreCase) ? "\u25cf " : "  ";
                frame.Put(x, y, TextUtil.PadRight(marker + profile.Name, leftWidth), current ? Tone.Selected : Tone.Default);
                y++;
                frame.Put(x, y, TextUtil.PadRight("  " + profile.Tagline, leftWidth), current ? Tone.SelectedDim : Tone.Dim);
                y++;
            }

            int divider = x + leftWidth + 1;
            if (divider < area.Right)
                frame.VLine(divider, area.Y, area.H, '\u2502', Tone.Border);

            int px = divider + 2;
            int pw = Math.Max(10, area.Right - px);
            int py = area.Y;

            ProfileDefinition selected = _profiles[_index];
            frame.Put(px, py++, TextUtil.Fit(selected.Name, pw), Tone.Title);
            frame.Put(px, py++, TextUtil.Fit(selected.Tagline, pw), Tone.Dim);
            py++;

            List<string> description = TextUtil.Wrap(selected.Description, pw);
            for (int i = 0; i < description.Count; i++)
                frame.Put(px, py++, description[i], Tone.Default);
            py++;

            frame.Put(px, py, "PROMPT", Tone.Bright);
            if (selected.Editable)
                frame.Put(px + 7, py, "  editable", Tone.Dim);
            py++;

            List<string> promptLines = TextUtil.Wrap(
                string.IsNullOrEmpty(selected.Prompt) ? "(empty)" : selected.Prompt,
                pw);
            _visiblePromptLines = Math.Max(1, area.Bottom - py - 1);
            int maxScroll = Math.Max(0, promptLines.Count - _visiblePromptLines);
            if (_scroll > maxScroll) _scroll = maxScroll;
            if (_scroll < 0) _scroll = 0;

            for (int i = 0; i < _visiblePromptLines && _scroll + i < promptLines.Count; i++)
                frame.Put(px, py++, promptLines[_scroll + i], Tone.Default);

            if (promptLines.Count > _visiblePromptLines)
                frame.Put(px, area.Bottom - 1, TextUtil.Fit("line " + (_scroll + 1) + "-" + (_scroll + _visiblePromptLines) + " of " + promptLines.Count, pw), Tone.Dim);
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            if (_profiles.Count == 0)
                return false;

            if (key.Key == ConsoleKey.UpArrow)
            {
                _index = (_index - 1 + _profiles.Count) % _profiles.Count;
                _scroll = 0;
                return true;
            }
            if (key.Key == ConsoleKey.DownArrow)
            {
                _index = (_index + 1) % _profiles.Count;
                _scroll = 0;
                return true;
            }
            if (key.Key == ConsoleKey.PageUp)
            {
                _scroll = Math.Max(0, _scroll - 5);
                return true;
            }
            if (key.Key == ConsoleKey.PageDown)
            {
                _scroll += 5;
                return true;
            }
            if (key.Key == ConsoleKey.Home)
            {
                _scroll = 0;
                return true;
            }
            if (key.Key == ConsoleKey.End)
            {
                _scroll = int.MaxValue / 2;
                return true;
            }
            if (key.Key == ConsoleKey.Enter)
            {
                SetDefault(app);
                return true;
            }

            char c = char.ToLowerInvariant(key.KeyChar);
            if (c == 'e')
            {
                string edited = app.ShowEditor("Edit profile prompt", _profiles[_index].Prompt);
                if (edited == null)
                    return true;

                app.Settings.CustomPrompt = edited;
                app.Settings.LastProfile = "custom";
                app.SaveSettings();
                OnEnter(app);
                app.Toast("Saved to the Custom profile.");
                return true;
            }
            if (c == 'r' && _profiles[_index].Editable)
            {
                int confirm = app.ShowMenu("Reset custom profile", "Clear the saved custom prompt?", new string[] { "Reset", "Cancel" }, 1, new int[] { 0 });
                if (confirm == 0)
                {
                    app.Settings.CustomPrompt = "";
                    app.SaveSettings();
                    OnEnter(app);
                    app.Toast("Custom prompt cleared.");
                }
                return true;
            }
            return false;
        }

        private void SetDefault(App app)
        {
            app.Settings.LastProfile = _profiles[_index].Id;
            app.SaveSettings();
            app.Toast("Default profile: " + _profiles[_index].Name);
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (_profiles.Count == 0)
                return false;

            if (mouse.Action == MouseAction.WheelUp)
            {
                _index = (_index - 1 + _profiles.Count) % _profiles.Count;
                _scroll = 0;
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                _index = (_index + 1) % _profiles.Count;
                _scroll = 0;
                return true;
            }
            if (mouse.Action == MouseAction.Move)
            {
                int hoverRow = (mouse.Y - _listTop) / 2;
                if (hoverRow < 0 || hoverRow >= _profiles.Count || hoverRow == _index)
                    return false;
                _index = hoverRow;
                _scroll = 0;
                return true;
            }

            int row = (mouse.Y - _listTop) / 2;
            if (row < 0 || row >= _profiles.Count)
                return false;

            if (mouse.Action == MouseAction.LeftClick)
            {
                _index = row;
                _scroll = 0;
                return true;
            }
            if (mouse.Action == MouseAction.DoubleClick)
            {
                _index = row;
                SetDefault(app);
                return true;
            }
            return false;
        }

        public override bool VimNavigation
        {
            get { return true; }
        }

        public override string Hints
        {
            get { return "\u2191\u2193 select   Enter set default   e edit prompt   PgUp/PgDn scroll   r reset custom"; }
        }
    }
}
