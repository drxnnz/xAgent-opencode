using System;
using System.Collections.Generic;
using System.Globalization;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class LogsScreen : Screen
    {
        internal sealed class LogEntry
        {
            public DateTime? Time;
            public string Level = "";
            public string Message = "";
            public int LineNumber;
        }

        private sealed class Row
        {
            public bool IsHeader;
            public string Header = "";
            public int EntryIndex = -1;
        }

        private List<LogEntry> _entries = new List<LogEntry>();
        private List<Row> _rows = new List<Row>();
        private int _rowIndex = -1;
        private int _rowOffset;
        private int _visibleRows = 10;
        private int _rowsTop;

        public override string Title { get { return "Logs"; } }

        public override void OnEnter(App app)
        {
            Load(app);
        }

        private void Load(App app)
        {
            _entries = ParseEntries(app.Log.Tail(2000));
            BuildRows();
            _rowIndex = LastEntryRow();
            _rowOffset = 0;
        }

        private void BuildRows()
        {
            _rows.Clear();
            bool hasDate = false;
            DateTime lastDate = DateTime.MinValue;

            for (int i = 0; i < _entries.Count; i++)
            {
                DateTime date = _entries[i].Time.HasValue ? _entries[i].Time.Value.Date : DateTime.MinValue;
                if (!hasDate || date != lastDate)
                {
                    Row header = new Row();
                    header.IsHeader = true;
                    header.Header = _entries[i].Time.HasValue
                        ? _entries[i].Time.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : "undated";
                    _rows.Add(header);
                    hasDate = true;
                    lastDate = date;
                }

                Row row = new Row();
                row.EntryIndex = i;
                _rows.Add(row);
            }
        }

        private int LastEntryRow()
        {
            for (int i = _rows.Count - 1; i >= 0; i--)
                if (!_rows[i].IsHeader)
                    return i;
            return -1;
        }

        private LogEntry SelectedEntry()
        {
            if (_rowIndex < 0 || _rowIndex >= _rows.Count || _rows[_rowIndex].IsHeader)
                return null;
            return _entries[_rows[_rowIndex].EntryIndex];
        }

        private void ClampOffset()
        {
            if (_rowIndex < 0)
            {
                _rowOffset = 0;
                return;
            }
            if (_rowIndex < _rowOffset)
                _rowOffset = _rowIndex;
            if (_rowIndex >= _rowOffset + _visibleRows)
                _rowOffset = _rowIndex - _visibleRows + 1;
            if (_rowOffset < 0)
                _rowOffset = 0;
        }

        private void MoveSelection(int entries)
        {
            if (_rows.Count == 0)
                return;
            if (_rowIndex < 0)
            {
                _rowIndex = LastEntryRow();
                return;
            }

            int target = _rowIndex;
            int remaining = Math.Abs(entries);
            int step = entries >= 0 ? 1 : -1;
            while (remaining > 0)
            {
                do { target += step; }
                while (target >= 0 && target < _rows.Count && _rows[target].IsHeader);

                if (target < 0 || target >= _rows.Count)
                    break;
                remaining--;
            }

            if (target >= 0 && target < _rows.Count && !_rows[target].IsHeader)
                _rowIndex = target;
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            HashSet<DateTime> days = new HashSet<DateTime>();
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i].Time.HasValue)
                    days.Add(_entries[i].Time.Value.Date);

            string summary = _entries.Count + " entries \u00b7 " + days.Count + (days.Count == 1 ? " day" : " days") + " \u00b7 " + app.Log.FilePath;
            frame.Put(area.X, area.Y, TextUtil.Fit(summary, area.W), Tone.Dim);

            if (_entries.Count == 0)
            {
                EmptyState(frame, area, "No log entries", "Actions and errors are recorded here automatically.");
                return;
            }

            int detailTop = area.Bottom - 4;
            _rowsTop = area.Y + 1;
            _visibleRows = Math.Max(1, detailTop - _rowsTop);
            ClampOffset();

            for (int i = 0; i < _visibleRows; i++)
            {
                int rowIndex = _rowOffset + i;
                if (rowIndex >= _rows.Count)
                    break;

                Row row = _rows[rowIndex];
                int y = _rowsTop + i;

                if (row.IsHeader)
                {
                    frame.Put(area.X, y, "\u2500\u2500", Tone.Border);
                    frame.Put(area.X + 3, y, row.Header, Tone.Bright);
                    int used = 3 + row.Header.Length + 1;
                    if (area.W > used)
                        frame.HLine(area.X + used, y, area.W - used, '\u2500', Tone.Border);
                    continue;
                }

                LogEntry entry = _entries[row.EntryIndex];
                bool current = rowIndex == _rowIndex;
                if (current)
                    frame.FillRect(new Rect(area.X, y, area.W, 1), ' ', focused ? Tone.Selected : Tone.SelectedDim);

                Tone baseTone = current ? (focused ? Tone.Selected : Tone.SelectedDim) : Tone.Default;
                string time = entry.Time.HasValue ? entry.Time.Value.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) : "            ";
                string level = TextUtil.PadRight(entry.Level.Length == 0 ? "-" : entry.Level, 5);
                string message = entry.Message.Length == 0 ? "" : entry.Message.Split('\n')[0];

                int x = area.X;
                frame.Put(x, y, time, current ? baseTone : Tone.Dim);
                x += 14;
                frame.Put(x, y, level, current ? baseTone : LevelTone(entry.Level));
                x += 7;
                frame.Put(x, y, TextUtil.Fit(message, Math.Max(0, area.W - 21)), current ? baseTone : Tone.Default);
            }

            frame.HLine(area.X, detailTop, area.W, '\u2500', Tone.Border);
            LogEntry selected = SelectedEntry();
            if (selected == null)
                return;

            int dy = detailTop + 1;
            string stamp = selected.Time.HasValue
                ? selected.Time.Value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
                : "undated";
            frame.Put(area.X, dy, stamp, Tone.Bright);
            if (selected.Level.Length > 0)
                frame.Put(area.X + stamp.Length + 2, dy, selected.Level, LevelTone(selected.Level));
            dy++;

            string preview = selected.Message.Replace("\r", " ").Replace("\n", "  \u21b5  ");
            frame.Put(area.X, dy++, TextUtil.Fit(preview, area.W), Tone.Default);

            string position = "entry " + (selectedIndex() + 1) + " of " + _entries.Count;
            string hints = "Enter/double-click: full entry   \u00b7   \u2191\u2193 move";
            frame.Put(area.X, dy, TextUtil.Fit(hints, Math.Max(0, area.W - position.Length - 2)), Tone.Dim);
            frame.Put(area.Right - position.Length, dy, position, Tone.Dim);
        }

        private int selectedIndex()
        {
            if (_rowIndex < 0 || _rowIndex >= _rows.Count)
                return 0;
            return _rows[_rowIndex].EntryIndex;
        }

        private static Tone LevelTone(string level)
        {
            if (level == "ERROR") return Tone.Danger;
            if (level == "WARN") return Tone.Warning;
            if (level == "DEBUG" || level == "TRACE") return Tone.Dim;
            return Tone.Info;
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: MoveSelection(-1); return true;
                case ConsoleKey.DownArrow: MoveSelection(1); return true;
                case ConsoleKey.PageUp: MoveSelection(-Math.Max(1, _visibleRows - 1)); return true;
                case ConsoleKey.PageDown: MoveSelection(Math.Max(1, _visibleRows - 1)); return true;
                case ConsoleKey.Home:
                    _rowIndex = FirstEntryRow();
                    return true;
                case ConsoleKey.End:
                    _rowIndex = LastEntryRow();
                    return true;
                case ConsoleKey.Enter:
                    ShowDetails(app);
                    return true;
            }

            char c = char.ToLowerInvariant(key.KeyChar);
            if (c == 'r')
            {
                Load(app);
                app.Toast("Log reloaded.");
                return true;
            }
            if (c == 'c')
            {
                int confirm = app.ShowMenu("Clear log", "Delete all log entries?", new string[] { "Clear", "Cancel" }, 1, new int[] { 0 });
                if (confirm == 0)
                {
                    app.Log.Clear();
                    Load(app);
                    app.Toast("Log cleared.");
                }
                return true;
            }
            return false;
        }

        private int FirstEntryRow()
        {
            for (int i = 0; i < _rows.Count; i++)
                if (!_rows[i].IsHeader)
                    return i;
            return -1;
        }

        private void ShowDetails(App app)
        {
            LogEntry entry = SelectedEntry();
            if (entry == null)
                return;

            List<KeyValuePair<string, string>> fields = new List<KeyValuePair<string, string>>();
            fields.Add(new KeyValuePair<string, string>("Timestamp", entry.Time.HasValue
                ? entry.Time.Value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
                : "unknown"));
            fields.Add(new KeyValuePair<string, string>("Level", entry.Level.Length == 0 ? "unknown" : entry.Level));
            fields.Add(new KeyValuePair<string, string>("Line", entry.LineNumber.ToString(CultureInfo.InvariantCulture)));
            fields.Add(new KeyValuePair<string, string>("Message", entry.Message.Length == 0 ? "unknown" : entry.Message));
            app.RunModal(new InfoModal("Log entry", fields));
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (mouse.Action == MouseAction.WheelUp)
            {
                MoveSelection(-3);
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                MoveSelection(3);
                return true;
            }

            int rowIndex = _rowOffset + (mouse.Y - _rowsTop);
            if (mouse.Y < _rowsTop || rowIndex < 0 || rowIndex >= _rows.Count || _rows[rowIndex].IsHeader)
                return false;

            if (mouse.Action == MouseAction.LeftClick)
            {
                _rowIndex = rowIndex;
                return true;
            }
            if (mouse.Action == MouseAction.DoubleClick)
            {
                _rowIndex = rowIndex;
                ShowDetails(app);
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
            get { return "\u2191\u2193 move   PgUp/PgDn   Home/End   Enter details   r reload   c clear"; }
        }

        /// <summary>
        /// Parses "yyyy-MM-dd HH:mm:ss.fff  LEVEL  message" lines and folds
        /// indented continuation lines into the previous entry.
        /// </summary>
        internal static List<LogEntry> ParseEntries(IEnumerable<string> lines)
        {
            List<LogEntry> entries = new List<LogEntry>();
            LogEntry current = null;
            int number = 0;

            foreach (string raw in lines)
            {
                number++;
                string line = raw ?? "";

                DateTime timestamp;
                int consumed;
                if (TryParseTimestamp(line, out timestamp, out consumed))
                {
                    LogEntry entry = new LogEntry();
                    entry.Time = timestamp;
                    entry.LineNumber = number;

                    string rest = line.Substring(consumed).TrimStart();
                    int space = rest.IndexOf(' ');
                    string head = space >= 0 ? rest.Substring(0, space) : rest;
                    if (IsLevel(head))
                    {
                        entry.Level = NormalizeLevel(head);
                        entry.Message = space >= 0 ? rest.Substring(space + 1).TrimStart() : "";
                    }
                    else
                    {
                        entry.Message = rest;
                    }

                    entries.Add(entry);
                    current = entry;
                }
                else if (current != null && (line.Length == 0 || char.IsWhiteSpace(line[0])))
                {
                    current.Message += "\n" + line.Trim();
                }
                else
                {
                    LogEntry entry = new LogEntry();
                    entry.Time = null;
                    entry.LineNumber = number;
                    entry.Message = line.TrimEnd();
                    entries.Add(entry);
                    current = entry;
                }
            }
            return entries;
        }

        private static bool TryParseTimestamp(string line, out DateTime value, out int consumed)
        {
            value = DateTime.MinValue;
            consumed = 0;
            if (line.Length < 19)
                return false;
            if (line[4] != '-' || line[7] != '-' || line[10] != ' ' || line[13] != ':' || line[16] != ':')
                return false;

            int end = 19;
            if (line.Length >= 23 && line[19] == '.' && char.IsDigit(line[20]) && char.IsDigit(line[21]) && char.IsDigit(line[22]))
                end = 23;

            string token = line.Substring(0, end);
            string[] formats = end == 23
                ? new string[] { "yyyy-MM-dd HH:mm:ss.fff" }
                : new string[] { "yyyy-MM-dd HH:mm:ss" };

            if (!DateTime.TryParseExact(token, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
                return false;

            consumed = end;
            return true;
        }

        private static bool IsLevel(string token)
        {
            string level = token.ToUpperInvariant();
            return level == "INFO" || level == "WARN" || level == "WARNING"
                || level == "ERROR" || level == "DEBUG" || level == "TRACE";
        }

        private static string NormalizeLevel(string token)
        {
            string level = token.ToUpperInvariant();
            return level == "WARNING" ? "WARN" : level;
        }
    }
}
