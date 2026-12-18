using System;
using System.Collections.Generic;
using System.IO;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class AgentsScreen : Screen
    {
        private List<AgentRecord> _all = new List<AgentRecord>();
        private List<AgentRecord> _view = new List<AgentRecord>();
        private HashSet<string> _selected = new HashSet<string>(AppPaths.PathComparer);
        private int _index;
        private int _offset;
        private int _visible = 10;
        private int _filter; // 0 all, 1 picker, 2 managed, 3 disabled
        private bool _filterLoaded;
        private int _rowsTop;
        private int _rowsHeight;

        public override string Title { get { return "Agents"; } }

        public override void OnEnter(App app)
        {
            if (!_filterLoaded)
            {
                _filter = app.Settings.ShowManagedOnly ? 2 : 0;
                _filterLoaded = true;
            }

            string currentKey = _index >= 0 && _index < _view.Count ? _view[_index].SelectionKey : null;
            HashSet<string> keep = new HashSet<string>(_selected, AppPaths.PathComparer);

            _all = app.Repo.Discover();
            _selected.Clear();
            for (int i = 0; i < _all.Count; i++)
            {
                if (keep.Contains(_all[i].SelectionKey))
                    _selected.Add(_all[i].SelectionKey);
            }

            RebuildView();
            if (currentKey != null)
            {
                for (int i = 0; i < _view.Count; i++)
                {
                    if (string.Equals(_view[i].SelectionKey, currentKey, StringComparison.OrdinalIgnoreCase))
                    {
                        _index = i;
                        break;
                    }
                }
            }
            ClampIndex();
        }

        private void RebuildView()
        {
            _view.Clear();
            for (int i = 0; i < _all.Count; i++)
            {
                AgentRecord record = _all[i];
                if (_filter == 1 && record.InPicker == false)
                    continue;
                if (_filter == 2 && !record.Managed)
                    continue;
                if (_filter == 3 && !record.EffectiveDisabled)
                    continue;
                _view.Add(record);
            }
            ClampIndex();
        }

        private void ClampIndex()
        {
            if (_view.Count == 0)
            {
                _index = 0;
                _offset = 0;
                return;
            }
            if (_index < 0) _index = 0;
            if (_index >= _view.Count) _index = _view.Count - 1;
            if (_offset < 0) _offset = 0;
            if (_index < _offset) _offset = _index;
            if (_index >= _offset + _visible) _offset = _index - _visible + 1;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            string filterName = _filter == 0 ? "all" : (_filter == 1 ? "picker" : (_filter == 2 ? "managed" : "disabled"));
            string summary = _view.Count + " shown \u00b7 " + _selected.Count + " selected \u00b7 filter " + filterName;
            string defaultAgent = app.Env.DefaultAgent ?? "";
            bool showDefault = !string.IsNullOrEmpty(defaultAgent) && area.W >= defaultAgent.Length + 20;
            int reserved = showDefault ? defaultAgent.Length + 8 : 0;
            frame.Put(area.X, area.Y, TextUtil.Fit(summary, Math.Max(10, area.W - reserved - 2)), Tone.Dim);
            if (showDefault)
            {
                int start = area.Right - defaultAgent.Length - 8;
                frame.Put(start, area.Y, "default ", Tone.Dim);
                frame.Put(start + 8, area.Y, defaultAgent, Tone.Bright);
            }

            int detailTop = area.Bottom - 4;
            int rowsTop = area.Y + 3;
            int rowsHeight = Math.Max(1, detailTop - rowsTop);
            _visible = rowsHeight;
            _rowsTop = rowsTop;
            _rowsHeight = rowsHeight;

            if (_index < _offset) _offset = _index;
            if (_index >= _offset + rowsHeight) _offset = _index - rowsHeight + 1;

            if (_view.Count == 0)
            {
                EmptyState(frame, area,
                    "No agents match filter \"" + filterName + "\"",
                    _filter == 0 ? "Press i to install an agent." : "Press f to show all agents, or i to install.");
            }
            else
            {
                int nameW = 8;
                int sourceW = 8;
                for (int i = 0; i < _view.Count; i++)
                {
                    nameW = Math.Max(nameW, _view[i].Id.Length);
                    sourceW = Math.Max(sourceW, _view[i].SourceShort.Length);
                }
                nameW = Math.Min(22, Math.Max(12, nameW + 2));
                sourceW = Math.Min(28, Math.Max(14, sourceW + 2));

                int modeW = 8;
                int statusW = 9;
                int descW = area.W - (nameW + sourceW + modeW + statusW + 10);
                if (descW < 8)
                {
                    int reduce = Math.Min(8 - descW, Math.Max(0, sourceW - 8));
                    sourceW -= reduce;
                    descW = area.W - (nameW + sourceW + modeW + statusW + 10);
                }
                if (descW < 8)
                    descW = 0;

                int headerY = area.Y + 1;
                string header = "  " + TextUtil.PadRight("", 3) + " "
                    + TextUtil.PadRight("NAME", nameW) + " "
                    + TextUtil.PadRight("SOURCE", sourceW) + " "
                    + TextUtil.PadRight("MODE", modeW) + " "
                    + TextUtil.PadRight("STATUS", statusW);
                if (descW > 0)
                    header += " " + TextUtil.PadRight("DESCRIPTION", descW);
                frame.Put(area.X, headerY, TextUtil.Fit(header, area.W), Tone.Dim);
                frame.HLine(area.X, headerY + 1, area.W, '\u2500', Tone.Border);

                for (int row = 0; row < rowsHeight; row++)
                {
                    int itemIndex = _offset + row;
                    if (itemIndex >= _view.Count)
                        break;

                    AgentRecord record = _view[itemIndex];
                    int y = rowsTop + row;
                    bool current = itemIndex == _index;
                    bool selected = _selected.Contains(record.SelectionKey);
                    bool marked = selected && !current;

                    if (current)
                        frame.FillRect(new Rect(area.X, y, area.W, 1), ' ', focused ? Tone.Selected : Tone.SelectedDim);
                    else if (marked)
                        frame.FillRect(new Rect(area.X, y, area.W, 1), ' ', Tone.Marked);

                    Tone baseTone = current
                        ? (focused ? Tone.Selected : Tone.SelectedDim)
                        : (marked ? Tone.Marked : Tone.Default);
                    bool highlighted = current || marked;

                    int x = area.X;
                    frame.Put(x++, y, current ? "\u258c" : " ", current ? Tone.SelectedAccent : baseTone);
                    frame.Put(x++, y, " ", baseTone);
                    frame.Put(x, y, selected ? "[x]" : "[ ]", highlighted ? baseTone : Tone.Dim);
                    x += 3;
                    frame.Put(x++, y, " ", baseTone);

                    frame.Put(x, y, TextUtil.PadRight(record.Id, nameW), highlighted ? baseTone : Tone.Bright);
                    x += nameW + 1;
                    frame.Put(x, y, TextUtil.PadRight(record.SourceShort, sourceW), highlighted ? baseTone : Tone.Dim);
                    x += sourceW + 1;
                    frame.Put(x, y, TextUtil.PadRight(record.ModeLabel, modeW), highlighted ? baseTone : Tone.Default);
                    x += modeW + 1;
                    frame.Put(x, y, TextUtil.PadRight(record.StatusLabel, statusW), highlighted ? baseTone : StatusTone(record));
                    x += statusW + 1;

                    if (descW > 0)
                        frame.Put(x, y, TextUtil.Fit(record.Description, descW), highlighted ? baseTone : Tone.Dim);
                }
            }

            DrawDetails(frame, area, detailTop);
        }

        private static Tone StatusTone(AgentRecord record)
        {
            if (record.IsBuiltinDefault) return record.IsDefault ? Tone.Success : Tone.Info;
            if (!record.SourceExists) return Tone.Danger;
            if (record.EffectiveDisabled) return Tone.Warning;
            if (record.IsDefault) return Tone.Success;
            if (record.Hidden) return Tone.Dim;
            if (record.Builtin) return Tone.Info;
            if (record.IsConfig) return Tone.Info;
            if (record.MergedWithConfig) return Tone.Accent;
            return Tone.Default;
        }

        private void DrawDetails(Frame frame, Rect area, int y)
        {
            frame.HLine(area.X, y, area.W, '\u2500', Tone.Border);
            if (_view.Count == 0)
                return;

            AgentRecord record = _view[_index];
            y++;
            if (record.IsBuiltinDefault)
                frame.Put(area.X, y++, TextUtil.Fit("opencode default \u00b7 defined by OpenCode", area.W), Tone.Dim);
            else
                frame.Put(area.X, y++, TextUtil.Fit(record.SourcePath, area.W), Tone.Default);

            string size = record.IsBuiltinDefault ? "n/a" : (record.IsConfig ? "inline" : TextUtil.HumanSize(record.Size));
            string modified = record.IsBuiltinDefault ? "n/a" : TextUtil.Clock(record.Modified);
            string managed = record.IsBuiltinDefault ? "n/a" : (record.Managed ? "yes" : "no");

            if (area.W >= 72 && y < area.Bottom)
            {
                int c1 = area.X;
                int c2 = c1 + Math.Max(20, area.W * 30 / 100);
                int c3 = c2 + Math.Max(20, area.W * 26 / 100);

                int label1 = 6;  // Model / Size
                int label2 = 9;  // Origin / Modified
                int label3 = 12; // Managed / Permissions

                Pair(frame, c1, y, "Model", record.ModelLabel, label1, c2 - c1, Tone.Default);
                Pair(frame, c2, y, "Origin", record.OriginLabel, label2, c3 - c2, record.Builtin ? Tone.Warning : Tone.Default);
                Pair(frame, c3, y, "Picker", record.PickerLabel, label3, area.Right - c3, record.InPicker == false ? Tone.Dim : Tone.Default);
                y++;

                if (y < area.Bottom)
                {
                    Pair(frame, c1, y, "Size", size, label1, c2 - c1, Tone.Default);
                    Pair(frame, c2, y, "Modified", modified, label2, c3 - c2, Tone.Default);
                    Pair(frame, c3, y, "Permissions", record.IsBuiltinDefault ? "n/a" : record.PermissionCount.ToString(), label3, area.Right - c3, Tone.Default);
                }
                return;
            }

            string meta = "Model " + record.ModelLabel
                + "   Origin " + record.OriginLabel
                + "   Managed " + managed;
            frame.Put(area.X, y++, TextUtil.Fit(meta, area.W), Tone.Dim);

            string extra = "Size " + size
                + "   Modified " + modified
                + "   Permissions " + (record.IsBuiltinDefault ? "n/a" : record.PermissionCount.ToString());
            frame.Put(area.X, y, TextUtil.Fit(extra, area.W), Tone.Dim);
        }

        private static void Pair(Frame frame, int x, int y, string label, string value, int labelWidth, int width, Tone valueTone)
        {
            frame.Put(x, y, TextUtil.PadRight(label, labelWidth), Tone.Dim);
            frame.Put(x + labelWidth, y, TextUtil.Fit(value, Math.Max(0, width - labelWidth - 1)), valueTone);
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    if (_index > 0) _index--;
                    return true;
                case ConsoleKey.DownArrow:
                    if (_index < _view.Count - 1) _index++;
                    return true;
                case ConsoleKey.PageUp:
                    _index = Math.Max(0, _index - Math.Max(1, _visible - 1));
                    return true;
                case ConsoleKey.PageDown:
                    _index = Math.Min(Math.Max(0, _view.Count - 1), _index + Math.Max(1, _visible - 1));
                    return true;
                case ConsoleKey.Home:
                    _index = 0;
                    return true;
                case ConsoleKey.End:
                    _index = Math.Max(0, _view.Count - 1);
                    return true;
                case ConsoleKey.Spacebar:
                    if (_view.Count > 0 && _view[_index].IsBuiltinDefault)
                        app.Toast("OpenCode built-in - nothing to select.");
                    else
                        ToggleCurrent();
                    return true;
                case ConsoleKey.Enter:
                    OpenActions(app);
                    return true;
            }

            char c = char.ToLowerInvariant(key.KeyChar);
            if (c == 'a') { SelectAllShown(); return true; }
            if (c == 'c') { _selected.Clear(); app.Toast("Selection cleared."); return true; }
            if (c == 'f')
            {
                _filter = (_filter + 1) % 4;
                RebuildView();
                return true;
            }
            if (c == 'i') { app.NavigateTo("Install Agent"); return true; }
            if (c == 'e')
            {
                if (_view.Count > 0) EditCurrent(app, _view[_index]);
                return true;
            }
            if (c == 'v')
            {
                if (_view.Count > 0) ShowInfo(app, _view[_index]);
                return true;
            }
            if (c == 'r') { OnEnter(app); app.Toast("Agent list refreshed."); return true; }
            return false;
        }

        private void ToggleCurrent()
        {
            if (_view.Count == 0 || _view[_index].IsBuiltinDefault)
                return;
            string key = _view[_index].SelectionKey;
            if (!_selected.Remove(key))
                _selected.Add(key);
        }

        private void SelectAllShown()
        {
            for (int i = 0; i < _view.Count; i++)
            {
                if (!_view[i].IsBuiltinDefault)
                    _selected.Add(_view[i].SelectionKey);
            }
        }

        private List<AgentRecord> SelectedRecords()
        {
            List<AgentRecord> result = new List<AgentRecord>();
            for (int i = 0; i < _all.Count; i++)
            {
                if (_selected.Contains(_all[i].SelectionKey))
                    result.Add(_all[i]);
            }
            return result;
        }

        private void OpenActions(App app)
        {
            List<AgentRecord> selected = SelectedRecords();
            AgentRecord current = _view.Count > 0 ? _view[_index] : null;

            List<string> labels = new List<string>();
            List<string> actions = new List<string>();
            List<int> danger = new List<int>();

            if (current != null)
            {
                labels.Add("Info: " + current.Id);
                actions.Add("info");

                if (!current.IsBuiltinDefault && current.SourceExists)
                {
                    labels.Add("Edit: " + current.Id + (current.IsConfig ? " (config)" : ""));
                    actions.Add("edit");
                }
            }

            if (selected.Count > 0)
            {
                labels.Add("Backup " + selected.Count + " selected");
                actions.Add("backup");

                labels.Add("Backup, then delete " + selected.Count + " selected (recoverable)");
                actions.Add("delete-backup");

                danger.Add(labels.Count);
                labels.Add("Delete " + selected.Count + " selected forever - no backup");
                actions.Add("delete-permanent");
            }

            labels.Add("Select all shown");
            actions.Add("select-all");

            if (selected.Count > 0)
            {
                labels.Add("Clear selection");
                actions.Add("clear");
            }

            labels.Add("Install a new agent");
            actions.Add("install");
            labels.Add("Cancel");
            actions.Add("cancel");

            string message;
            if (current == null)
                message = "No agent rows match the current filter.";
            else if (selected.Count == 0)
                message = "Info and Edit apply to the highlighted row. Select rows with Space for bulk actions.";
            else
                message = SelectionSummary(selected);

            int choice = app.ShowMenu("Agent actions \u00b7 " + (current != null ? current.Id : "no row"), message, labels.ToArray(), 0, danger.ToArray());
            if (choice < 0 || choice >= actions.Count)
                return;

            string action = actions[choice];
            if (action == "info")
            {
                ShowInfo(app, current);
            }
            else if (action == "edit")
            {
                EditCurrent(app, current);
            }
            else if (action == "backup")
            {
                OperationResult result = AgentOperations.Backup(selected, app.Backups, app.Log);
                ShowResult(app, "Backup", result);
            }
            else if (action == "delete-backup")
            {
                int confirm = app.ShowMenu(
                    "Delete with backup",
                    selected.Count + " definition(s) will be removed. A timestamped backup of every affected file is stored first.\n\n"
                        + SelectionSummary(selected) + DeleteWarning(app, selected),
                    new string[] { "Delete with backup", "Cancel" },
                    app.Settings.ConfirmDestructive ? 1 : 0,
                    new int[] { 0 });

                if (confirm == 0)
                {
                    OperationResult result = AgentOperations.Delete(selected, DeleteMode.WithBackup, app.Backups, app.Log);
                    ShowResult(app, "Delete with backup", result);
                }
            }
            else if (action == "delete-permanent")
            {
                TypedConfirmModal modal = new TypedConfirmModal(
                    "Delete permanently",
                    "This removes " + selected.Count + " definition(s) with NO backup. This cannot be undone.\n\n"
                        + SelectionSummary(selected) + DeleteWarning(app, selected),
                    "DELETE");
                app.RunModal(modal);
                if (modal.Result)
                {
                    OperationResult result = AgentOperations.Delete(selected, DeleteMode.Permanent, app.Backups, app.Log);
                    ShowResult(app, "Permanent delete", result);
                }
            }
            else if (action == "select-all")
            {
                SelectAllShown();
            }
            else if (action == "clear")
            {
                _selected.Clear();
            }
            else if (action == "install")
            {
                app.NavigateTo("Install Agent");
            }
        }

        private static void ShowInfo(App app, AgentRecord record)
        {
            if (record == null)
                return;

            List<KeyValuePair<string, string>> fields = new List<KeyValuePair<string, string>>();
            fields.Add(new KeyValuePair<string, string>("Name", record.Id));
            fields.Add(new KeyValuePair<string, string>("Status", record.StatusLabel));
            fields.Add(new KeyValuePair<string, string>("Origin", record.OriginLabel));

            if (record.IsBuiltinDefault)
                fields.Add(new KeyValuePair<string, string>("Source", "opencode default (no file)"));
            else
                fields.Add(new KeyValuePair<string, string>("Source", record.SourceExists ? record.SourcePath : record.SourcePath + "  (missing)"));

            if (record.IsConfig)
                fields.Add(new KeyValuePair<string, string>("Config key", record.ConfigContainer + "." + record.Id));

            fields.Add(new KeyValuePair<string, string>("Mode", record.ModeLabel));
            fields.Add(new KeyValuePair<string, string>("Model", record.IsBuiltinDefault ? "unknown" : record.ModelLabel));
            fields.Add(new KeyValuePair<string, string>("Managed", record.IsBuiltinDefault ? "n/a" : (record.Managed ? "yes" : "no")));
            fields.Add(new KeyValuePair<string, string>("In picker", record.PickerLabel));
            fields.Add(new KeyValuePair<string, string>("Permissions", record.IsBuiltinDefault ? "n/a" : record.PermissionCount.ToString()));
            fields.Add(new KeyValuePair<string, string>("Size", record.IsBuiltinDefault ? "n/a (built-in)" : (record.IsConfig ? "inline (stored in config)" : TextUtil.HumanSize(record.Size))));
            fields.Add(new KeyValuePair<string, string>("Modified", record.IsBuiltinDefault ? "n/a (built-in)" : TextUtil.Clock(record.Modified)));
            fields.Add(new KeyValuePair<string, string>("Built-in", record.Builtin ? "yes" : "no"));
            fields.Add(new KeyValuePair<string, string>("Default agent", record.IsDefault ? "yes" : "no"));
            if (record.IsMarkdown)
                fields.Add(new KeyValuePair<string, string>("Config override", record.MergedWithConfig ? "yes" : "no"));
            fields.Add(new KeyValuePair<string, string>("Description", string.IsNullOrEmpty(record.Description) ? "unknown" : record.Description));

            app.RunModal(new InfoModal("Agent info", fields));
        }

        private void EditCurrent(App app, AgentRecord record)
        {
            if (record == null)
                return;
            if (record.IsBuiltinDefault)
            {
                app.ShowMessage("Edit", "This agent is provided by OpenCode and has no file to edit.");
                return;
            }
            if (!record.SourceExists)
            {
                app.ShowMessage("Edit", "The source file is missing:\n" + record.SourcePath);
                return;
            }

            if (record.IsMarkdown)
                EditMarkdown(app, record);
            else
                EditConfig(app, record);
        }

        private void EditMarkdown(App app, AgentRecord record)
        {
            try
            {
                TextFile file = TextFile.Read(record.SourcePath);
                string text = file.Text;
                int line = 0;

                while (true)
                {
                    MultilineModal modal = new MultilineModal("Edit " + record.SourceLabel, text);
                    modal.CursorLine = Math.Min(line, modal.Lines.Count - 1);
                    app.RunModal(modal);

                    if (modal.Result == null || modal.Result == text)
                        return;

                    string error = ValidateAgentMarkdown(modal.Result);
                    if (error != null)
                    {
                        int choice = app.ShowMenu(
                            "Agent file looks invalid",
                            error + "\n\nFix it or discard the changes?",
                            new string[] { "Re-edit", "Discard" },
                            0,
                            null);
                        if (choice == 0)
                        {
                            text = modal.Result;
                            line = modal.CursorLine;
                            continue;
                        }
                        return;
                    }

                    int confirm = app.ShowMenu(
                        "Save agent file",
                        "Write changes to:\n" + record.SourcePath + "\n\nA backup is created first.",
                        new string[] { "Save", "Cancel" },
                        0,
                        null);
                    if (confirm != 0)
                        return;

                    app.Backups.CreateBackup(record.SourcePath, record.Id, "edit", "agent-file");
                    TextFile.WriteAtomic(record.SourcePath, MatchNewlines(file.Text, modal.Result), file.Encoding, file.HasBom);
                    app.RefreshAgents();
                    OnEnter(app);
                    app.Toast("Saved " + record.SourceLabel);
                    return;
                }
            }
            catch (Exception ex)
            {
                app.ShowMessage("Edit failed", ex.Message);
            }
        }

        private void EditConfig(App app, AgentRecord record)
        {
            try
            {
                TextFile file = TextFile.Read(record.SourcePath);
                string text = file.Text;
                int line = LineOfMember(text, record);

                while (true)
                {
                    MultilineModal modal = new MultilineModal("Edit " + Path.GetFileName(record.SourcePath), text);
                    modal.CursorLine = Math.Min(line, modal.Lines.Count - 1);
                    app.RunModal(modal);

                    if (modal.Result == null || modal.Result == text)
                        return;

                    JsoncDocument doc;
                    string error;
                    if (!JsoncDocument.TryParse(modal.Result, out doc, out error))
                    {
                        int choice = app.ShowMenu(
                            "Invalid JSONC",
                            error + "\n\nFix it or discard the changes?",
                            new string[] { "Re-edit", "Discard" },
                            0,
                            null);
                        if (choice == 0)
                        {
                            text = modal.Result;
                            line = modal.CursorLine;
                            continue;
                        }
                        return;
                    }

                    int confirm = app.ShowMenu(
                        "Save config",
                        "Write changes to:\n" + record.SourcePath + "\n\nA backup is created first.",
                        new string[] { "Save", "Cancel" },
                        0,
                        null);
                    if (confirm != 0)
                        return;

                    app.Backups.CreateBackup(record.SourcePath, record.Id, "edit", "config");
                    TextFile.WriteAtomic(record.SourcePath, MatchNewlines(file.Text, modal.Result), file.Encoding, file.HasBom);
                    app.ReloadEnvironment();
                    app.RefreshAgents();
                    OnEnter(app);
                    app.Toast("Saved " + Path.GetFileName(record.SourcePath));
                    return;
                }
            }
            catch (Exception ex)
            {
                app.ShowMessage("Edit failed", ex.Message);
            }
        }

        private static int LineOfMember(string text, AgentRecord record)
        {
            try
            {
                JsoncDocument doc = JsoncDocument.Parse(text);
                JsonMember container = doc.Root.FindMember(record.ConfigContainer);
                if (container == null || container.Value.Kind != JsonKind.Object)
                    return 0;

                JsonMember member = container.Value.FindMember(record.Id);
                if (member == null)
                    return 0;

                int line = 0;
                for (int i = 0; i < member.KeyStart && i < text.Length; i++)
                {
                    if (text[i] == '\n')
                        line++;
                }
                return line;
            }
            catch
            {
                return 0;
            }
        }

        private static string ValidateAgentMarkdown(string text)
        {
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            if (lines.Length == 0 || lines[0].Trim() != "---")
                return null;

            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "---")
                    return null;
            }
            return "Frontmatter starts with --- but has no closing --- line.";
        }

        private static string MatchNewlines(string original, string edited)
        {
            string normalized = edited.Replace("\r\n", "\n").Replace('\r', '\n');
            if (original.IndexOf("\r\n", StringComparison.Ordinal) >= 0)
                return normalized.Replace("\n", "\r\n");
            return normalized;
        }

        private void ShowResult(App app, string title, OperationResult result)
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < result.Messages.Count && i < 8; i++)
                lines.Add(result.Messages[i]);
            if (result.Messages.Count > 8)
                lines.Add("\u2026 +" + (result.Messages.Count - 8) + " more");
            for (int i = 0; i < result.Errors.Count && i < 8; i++)
                lines.Add("! " + result.Errors[i]);

            string message = lines.Count == 0 ? "Nothing changed." : string.Join("\n", lines.ToArray());
            app.ShowMenu(result.Ok ? title : title + " (with errors)", message, new string[] { "OK" }, 0, new int[0]);

            app.ReloadEnvironment();
            app.RefreshAgents();
            OnEnter(app);
        }

        private static string SelectionSummary(List<AgentRecord> records)
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < records.Count && i < 6; i++)
                lines.Add("  \u2022 " + records[i].Id + "  (" + records[i].SourceShort + ")");
            if (records.Count > 6)
                lines.Add("  \u2026 +" + (records.Count - 6) + " more");
            return string.Join("\n", lines.ToArray());
        }

        private static string DeleteWarning(App app, List<AgentRecord> records)
        {
            int instructionRefs = 0;
            int defaultRefs = 0;
            for (int i = 0; i < records.Count; i++)
            {
                AgentRecord record = records[i];
                if (record.IsDefault)
                    defaultRefs++;
                if (!record.IsMarkdown)
                    continue;
                for (int j = 0; j < app.Env.InstructionFiles.Count; j++)
                {
                    if (string.Equals(app.Env.InstructionFiles[j], record.SourcePath, AppPaths.PathComparison))
                        instructionRefs++;
                }
            }

            string warning = "";
            if (instructionRefs > 0)
                warning += "\n\nWarning: " + instructionRefs + " selected file(s) are also referenced by instructions in your OpenCode config. Remove those references or OpenCode may report a missing file.";
            if (defaultRefs > 0)
                warning += "\n\nWarning: a selected agent is the current default_agent. Update default_agent after deleting it.";
            return warning;
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (mouse.Action == MouseAction.WheelUp)
            {
                MoveIndex(-3);
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                MoveIndex(3);
                return true;
            }
            if (mouse.Action == MouseAction.Move)
            {
                if (mouse.Y < _rowsTop || mouse.Y >= _rowsTop + _rowsHeight)
                    return false;
                int hover = _offset + (mouse.Y - _rowsTop);
                if (hover < 0 || hover >= _view.Count || hover == _index)
                    return false;
                _index = hover;
                return true;
            }

            if (mouse.Y < _rowsTop || mouse.Y >= _rowsTop + _rowsHeight)
                return false;

            int index = _offset + (mouse.Y - _rowsTop);
            if (index < 0 || index >= _view.Count)
                return false;

            if (mouse.Action == MouseAction.LeftClick)
            {
                _index = index;
                if (mouse.X >= area.X + 2 && mouse.X < area.X + 5)
                    ToggleCurrent();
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

        private void MoveIndex(int delta)
        {
            if (_view.Count == 0)
                return;
            _index = Math.Max(0, Math.Min(_view.Count - 1, _index + delta));
        }

        public override bool VimNavigation
        {
            get { return true; }
        }

        public override string Hints
        {
            get { return "\u2191\u2193 move   Space select   Enter actions   e edit   v info   f filter   i install   r refresh"; }
        }
    }
}
