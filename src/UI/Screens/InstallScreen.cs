using System;
using System.Collections.Generic;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class InstallScreen : Screen
    {
        private enum FieldKind { Text, Select, Button, Prompt }

        private sealed class Field
        {
            public string Key;
            public string Label;
            public FieldKind Kind;
            public string Value;
        }

        private readonly List<Field> _fields = new List<Field>();
        private int _fieldIndex;
        private string _prompt = "";
        private bool _initialized;
        private int _fieldsTop;
        private Rect _previewRect;
        private List<string> _previewLines = new List<string>();
        private int _previewOffset;
        private int _previewHeight;

        public override string Title { get { return "Install Agent"; } }

        public override void OnEnter(App app)
        {
            if (_initialized)
                return;

            Add(new Field { Key = "name", Label = "Agent name", Kind = FieldKind.Text, Value = app.Settings.DefaultAgentName });
            Add(new Field { Key = "profile", Label = "Profile", Kind = FieldKind.Select, Value = app.Settings.LastProfile });
            Add(new Field { Key = "mode", Label = "Mode", Kind = FieldKind.Select, Value = app.Settings.DefaultMode });
            Add(new Field { Key = "model", Label = "Model", Kind = FieldKind.Text, Value = "" });
            Add(new Field { Key = "steps", Label = "Steps", Kind = FieldKind.Text, Value = "" });
            Add(new Field { Key = "permissions", Label = "Permissions", Kind = FieldKind.Select, Value = "Inherit" });
            Add(new Field { Key = "description", Label = "Description", Kind = FieldKind.Text, Value = "" });
            Add(new Field { Key = "prompt", Label = "System prompt", Kind = FieldKind.Prompt, Value = "" });
            Add(new Field { Key = "install", Label = "Install", Kind = FieldKind.Button, Value = "" });
            Add(new Field { Key = "cancel", Label = "Cancel", Kind = FieldKind.Button, Value = "" });

            string profileId = Find("profile").Value.ToLowerInvariant();
            if (Array.IndexOf(ProfileCatalog.Ids, profileId) < 0)
                profileId = "full";
            Find("profile").Value = profileId;

            string mode = Find("mode").Value.ToLowerInvariant();
            if (Array.IndexOf(Installer.Modes, mode) < 0)
                mode = "primary";
            Find("mode").Value = mode;

            Find("permissions").Value = Installer.PermissionName(ParsePermission(Find("permissions").Value));

            _prompt = ProfileCatalog.Get(CurrentProfileId(), app.Settings).Prompt;
            _initialized = true;
        }

        private void Add(Field field)
        {
            _fields.Add(field);
        }

        private Field Find(string key)
        {
            for (int i = 0; i < _fields.Count; i++)
                if (_fields[i].Key == key)
                    return _fields[i];
            return null;
        }

        private string CurrentProfileId()
        {
            Field profile = Find("profile");
            return profile == null ? "full" : profile.Value;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            int formWidth = area.W;
            int formX = area.X;
            int y = area.Y;
            frame.Put(formX, y++, "Create or update an OpenCode agent.", Tone.Default);

            string name = Find("name").Value;
            string target = app.Repo.GetTargetPath(Installer.Slugify(name));
            frame.Put(formX, y++, TextUtil.Fit("Target  " + target, formWidth), Tone.Dim);
            y++;

            int labelWidth = Math.Min(18, Math.Max(13, formWidth / 4));
            int valueWidth = Math.Max(4, formWidth - labelWidth);
            int buttonWidth = 0;
            for (int i = 0; i < _fields.Count; i++)
            {
                if (_fields[i].Kind == FieldKind.Button)
                    buttonWidth = Math.Max(buttonWidth, _fields[i].Label.Length + 4);
            }

            int selectWidth = SelectWidth();
            _fieldsTop = y;

            for (int i = 0; i < _fields.Count; i++)
            {
                Field field = _fields[i];
                bool current = i == _fieldIndex;

                if (field.Kind == FieldKind.Button)
                {
                    string text = ButtonText(field.Label, buttonWidth);
                    int bx = formX + labelWidth;
                    if (current)
                        frame.FillRect(new Rect(bx, y, text.Length, 1), ' ', Tone.SelectedDim);
                    frame.Put(bx, y, text, current ? Tone.Selected : (field.Key == "install" ? Tone.Accent : Tone.Default));
                    y++;
                    continue;
                }

                if (current)
                    frame.FillRect(new Rect(formX, y, formWidth, 1), ' ', Tone.SelectedDim);

                Tone labelTone = current ? Tone.Selected : Tone.Dim;
                frame.Put(formX, y, TextUtil.PadRight(field.Label, labelWidth), labelTone);

                int x = formX + labelWidth;

                if (field.Kind == FieldKind.Select)
                {
                    string display = Display(field);
                    frame.Put(x, y, "\u2039 ", current ? Tone.Selected : Tone.Dim);
                    frame.Put(x + 2, y, TextUtil.PadRight(TextUtil.Fit(display, selectWidth), selectWidth), current ? Tone.Selected : Tone.Default);
                    frame.Put(x + 2 + selectWidth, y, " \u203a", current ? Tone.Selected : Tone.Dim);
                }
                else if (field.Kind == FieldKind.Prompt)
                {
                    string first = _prompt.Length == 0 ? "(empty)" : _prompt.Replace("\r", " ").Replace("\n", " ");
                    first = TextUtil.Fit(first, Math.Max(4, valueWidth - 7));
                    frame.Put(x, y, first, current ? Tone.Selected : (_prompt.Length == 0 ? Tone.Dim : Tone.Default));
                    if (valueWidth >= 12)
                        frame.Put(x + valueWidth - 6, y, "[edit]", current ? Tone.SelectedDim : Tone.Dim);
                }
                else
                {
                    string placeholder = Placeholder(field);
                    string value = string.IsNullOrEmpty(field.Value) ? placeholder : field.Value;
                    Tone tone = current ? Tone.Selected : (string.IsNullOrEmpty(field.Value) ? Tone.Dim : Tone.Default);
                    frame.Put(x, y, TextUtil.Fit(value, valueWidth), tone);
                }
                y++;
            }

            y++;
            DrawPreview(frame, area, y);
        }

        private void DrawPreview(Frame frame, Rect area, int top)
        {
            _previewRect = new Rect(0, 0, 0, 0);
            _previewHeight = 0;
            if (area.Bottom - top < 6)
                return;

            frame.HLine(area.X, top, area.W, '\u2500', Tone.Border);
            int headerY = top + 1;
            frame.Put(area.X, headerY, "PROMPT PREVIEW", Tone.Dim);

            int linesTop = headerY + 1;
            int linesHeight = Math.Max(1, area.Bottom - linesTop);
            _previewHeight = linesHeight;
            _previewLines = TextUtil.Wrap(string.IsNullOrEmpty(_prompt) ? "(empty)" : _prompt, area.W);

            int max = Math.Max(0, _previewLines.Count - linesHeight);
            if (_previewOffset > max) _previewOffset = max;
            if (_previewOffset < 0) _previewOffset = 0;

            for (int i = 0; i < linesHeight && _previewOffset + i < _previewLines.Count; i++)
                frame.Put(area.X, linesTop + i, _previewLines[_previewOffset + i], Tone.Default);

            string range = (_previewOffset + 1) + "-" + Math.Min(_previewLines.Count, _previewOffset + linesHeight) + " of " + _previewLines.Count;
            frame.Put(area.Right - range.Length, headerY, range, Tone.Dim);

            _previewRect = new Rect(area.X, linesTop, area.W, linesHeight);
        }

        private int SelectWidth()
        {
            int max = 4;
            for (int i = 0; i < _fields.Count; i++)
            {
                Field field = _fields[i];
                if (field.Kind != FieldKind.Select)
                    continue;

                if (field.Key == "profile")
                {
                    string[] ids = ProfileCatalog.Ids;
                    for (int j = 0; j < ids.Length; j++)
                        max = Math.Max(max, ProfileCatalog.NameOf(ids[j]).Length);
                }
                else if (field.Key == "mode")
                {
                    for (int j = 0; j < Installer.Modes.Length; j++)
                        max = Math.Max(max, Installer.Modes[j].Length);
                }
                else if (field.Key == "permissions")
                {
                    max = Math.Max(max, "Inherit".Length);
                    max = Math.Max(max, "Trusted".Length);
                    max = Math.Max(max, "Strict".Length);
                }
            }
            return max;
        }

        private static string Display(Field field)
        {
            if (field.Key == "profile")
                return ProfileCatalog.NameOf(field.Value);
            if (field.Key == "permissions")
                return field.Value;
            return field.Value;
        }

        private static string Placeholder(Field field)
        {
            if (field.Key == "name") return "(required)";
            if (field.Key == "model") return "(inherit)";
            if (field.Key == "steps") return "(inherit)";
            if (field.Key == "description") return "(auto)";
            return "";
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Tab)
            {
                int direction = (key.Modifiers & ConsoleModifiers.Shift) != 0 ? -1 : 1;
                _fieldIndex = (_fieldIndex + direction + _fields.Count) % _fields.Count;
                return true;
            }
            if (key.Key == ConsoleKey.PageUp)
            {
                _previewOffset = Math.Max(0, _previewOffset - Math.Max(1, _previewHeight - 1));
                return true;
            }
            if (key.Key == ConsoleKey.PageDown)
            {
                _previewOffset += Math.Max(1, _previewHeight - 1);
                return true;
            }
            if (key.Key == ConsoleKey.UpArrow)
            {
                _fieldIndex = (_fieldIndex - 1 + _fields.Count) % _fields.Count;
                return true;
            }
            if (key.Key == ConsoleKey.DownArrow)
            {
                _fieldIndex = (_fieldIndex + 1) % _fields.Count;
                return true;
            }
            if (key.Key == ConsoleKey.LeftArrow || key.Key == ConsoleKey.RightArrow)
            {
                int dir = key.Key == ConsoleKey.LeftArrow ? -1 : 1;
                Field field = _fields[_fieldIndex];
                if (field.Kind == FieldKind.Select)
                    CycleSelect(app, field, dir);
                else
                    _fieldIndex = (_fieldIndex + dir + _fields.Count) % _fields.Count;
                return true;
            }
            if (key.Key == ConsoleKey.Enter || key.Key == ConsoleKey.Spacebar)
            {
                Activate(app, _fields[_fieldIndex]);
                return true;
            }
            return false;
        }

        private void Activate(App app, Field field)
        {
            if (field.Kind == FieldKind.Select)
            {
                CycleSelect(app, field, 1);
                return;
            }
            if (field.Kind == FieldKind.Button)
            {
                if (field.Key == "install")
                    DoInstall(app);
                else
                    app.NavigateTo("Dashboard");
                return;
            }
            if (field.Kind == FieldKind.Prompt)
            {
                string result = app.ShowEditor("System prompt", _prompt);
                if (result != null)
                {
                    _prompt = result;
                    _previewOffset = 0;
                }
                return;
            }

            string value = app.ShowInput(field.Label, "Value for " + field.Label + ".", field.Value, FieldValidator(field.Key));
            if (value != null)
                field.Value = value.Trim();
        }

        private static Func<string, string> FieldValidator(string key)
        {
            if (key == "name")
            {
                return delegate(string value)
                {
                    if (Installer.Slugify(value).Length == 0)
                        return "Name must contain at least one letter or digit.";
                    return null;
                };
            }
            if (key == "steps")
            {
                return delegate(string value)
                {
                    if (string.IsNullOrWhiteSpace(value))
                        return null;
                    int steps;
                    if (!int.TryParse(value.Trim(), out steps) || steps <= 0)
                        return "Steps must be a positive whole number, or empty.";
                    return null;
                };
            }
            return null;
        }

        private void CycleSelect(App app, Field field, int direction)
        {
            if (field.Key == "profile")
            {
                string[] ids = ProfileCatalog.Ids;
                int index = Array.FindIndex(ids, delegate(string id) { return string.Equals(id, field.Value, StringComparison.OrdinalIgnoreCase); });
                index = (index + direction + ids.Length) % ids.Length;
                field.Value = ids[index];
                _prompt = ProfileCatalog.Get(field.Value, app.Settings).Prompt;
                _previewOffset = 0;
            }
            else if (field.Key == "mode")
            {
                string[] modes = Installer.Modes;
                int index = Array.FindIndex(modes, delegate(string mode) { return string.Equals(mode, field.Value, StringComparison.OrdinalIgnoreCase); });
                index = (index + direction + modes.Length) % modes.Length;
                field.Value = modes[index];
            }
            else if (field.Key == "permissions")
            {
                PermissionPreset preset = ParsePermission(field.Value);
                preset = Installer.NextPermission(preset, direction);
                field.Value = Installer.PermissionName(preset);
            }
        }

        private static PermissionPreset ParsePermission(string value)
        {
            if (string.Equals(value, "Trusted", StringComparison.OrdinalIgnoreCase)) return PermissionPreset.Trusted;
            if (string.Equals(value, "Strict", StringComparison.OrdinalIgnoreCase)) return PermissionPreset.Strict;
            return PermissionPreset.Inherit;
        }

        private InstallOptions BuildOptions()
        {
            InstallOptions options = new InstallOptions();
            options.Name = Find("name").Value;
            options.ProfileId = CurrentProfileId();
            options.Mode = Find("mode").Value;
            options.Model = Find("model").Value;
            options.Steps = Find("steps").Value;
            options.Description = Find("description").Value;
            options.Permissions = ParsePermission(Find("permissions").Value);
            options.Prompt = _prompt;
            return options;
        }

        private void DoInstall(App app)
        {
            InstallOptions options = BuildOptions();
            string error;
            if (!Installer.Validate(options, out error))
            {
                app.ShowMessage("Check the form", error);
                return;
            }

            string slug = Installer.Slugify(options.Name);
            bool replace = false;

            while (true)
            {
                List<AgentRecord> existing = app.Repo.FindCollisions(slug);
                if (existing.Count == 0)
                    break;

                bool anyManaged = false;
                List<string> lines = new List<string>();
                for (int i = 0; i < existing.Count && i < 6; i++)
                {
                    anyManaged = anyManaged || existing[i].Managed;
                    lines.Add("  \u2022 " + existing[i].SourceShort + (existing[i].Managed ? "  (XAgent)" : ""));
                }
                if (existing.Count > 6)
                    lines.Add("  \u2026 +" + (existing.Count - 6) + " more");

                int choice = app.ShowMenu(
                    "Agent already exists",
                    "An agent already exists at '" + slug + "' in " + existing.Count + " definition(s).\n\n"
                        + string.Join("\n", lines.ToArray())
                        + "\n\nReplace it, or install under a different name?",
                    new string[] { "Replace existing (backup first)", "Create with a different name", "Cancel" },
                    anyManaged ? 0 : 1,
                    new int[] { 0 });

                if (choice == 0)
                {
                    replace = true;
                    break;
                }
                if (choice == 1)
                {
                    string next = app.ShowInput("New agent name", "The agent ID is derived from the name. Choose one that is not in use.", slug + "-2", FieldValidator("name"));
                    if (next == null)
                        return;
                    Find("name").Value = next.Trim();
                    options.Name = next.Trim();
                    slug = Installer.Slugify(options.Name);
                    continue;
                }
                return;
            }

            try
            {
                Installer installer = app.CreateInstaller();
                InstallResult result = installer.Install(options, replace);
                app.ReloadEnvironment();
                app.RefreshAgents();

                string message = "Saved to:\n" + result.Path;
                if (result.Replaced.Count > 0)
                    message += "\n\nReplaced " + result.Replaced.Count + " existing definition(s). A backup was created first.";

                int next = app.ShowMenu("Agent installed", message, new string[] { "Open Agents", "Stay here" }, 0, new int[0]);
                if (next == 0)
                    app.NavigateTo("Agents");
            }
            catch (Exception ex)
            {
                app.ShowMessage("Install failed", ex.Message);
            }
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if ((mouse.Action == MouseAction.WheelUp || mouse.Action == MouseAction.WheelDown)
                && _previewRect.W > 0 && _previewRect.Contains(mouse.X, mouse.Y))
            {
                _previewOffset += mouse.Action == MouseAction.WheelDown ? 3 : -3;
                if (_previewOffset < 0) _previewOffset = 0;
                return true;
            }

            if (mouse.Action == MouseAction.WheelUp)
            {
                _fieldIndex = (_fieldIndex - 1 + _fields.Count) % _fields.Count;
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                _fieldIndex = (_fieldIndex + 1) % _fields.Count;
                return true;
            }

            int index = mouse.Y - _fieldsTop;
            if (index < 0 || index >= _fields.Count)
                return false;

            if (mouse.Action == MouseAction.Move)
            {
                if (index == _fieldIndex)
                    return false;
                _fieldIndex = index;
                return true;
            }

            if (mouse.Action == MouseAction.LeftClick || mouse.Action == MouseAction.DoubleClick)
            {
                _fieldIndex = index;
                Field field = _fields[index];

                if (mouse.Action == MouseAction.DoubleClick)
                {
                    // The first click of a double-click already handled buttons.
                    if (field.Kind != FieldKind.Button)
                        Activate(app, field);
                    return true;
                }

                if (field.Kind == FieldKind.Button)
                    Activate(app, field);
                return true;
            }
            return false;
        }

        public override string Hints
        {
            get { return "\u2191\u2193 field   \u2190\u2192 change   Tab next   Enter edit/activate   PgUp/PgDn preview"; }
        }
    }
}
