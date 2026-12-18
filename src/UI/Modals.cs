using System;
using System.Collections.Generic;
using System.Text;

namespace XAgent.UI
{
    public abstract class Modal
    {
        public bool Closed;
        public Rect Surface;

        public abstract void Draw(Frame frame);
        public abstract void HandleKey(ConsoleKeyInfo key);

        public virtual bool HandleMouse(MouseEvent mouse)
        {
            return false;
        }

        /// <summary>Closes the dialog the same way Esc would.</summary>
        public virtual void Cancel()
        {
            Closed = true;
        }

        /// <summary>
        /// A left click outside the dialog surface cancels it. Returns true
        /// when the click was consumed this way.
        /// </summary>
        public bool HandleOutsideClick(MouseEvent mouse)
        {
            if (mouse.Action != MouseAction.LeftClick)
                return false;
            if (Surface.W <= 0 || Surface.Contains(mouse.X, mouse.Y))
                return false;
            Cancel();
            return true;
        }

        protected static Rect CenterBox(Frame frame, int width, int height)
        {
            width = Math.Min(width, Math.Max(10, frame.Width - 4));
            height = Math.Min(height, Math.Max(6, frame.Height - 2));
            int x = Math.Max(0, (frame.Width - width) / 2);
            int y = Math.Max(0, (frame.Height - height) / 2);
            return new Rect(x, y, width, height);
        }

        protected void Box(Frame frame, Rect box, string title)
        {
            Surface = box;
            frame.FillRect(box, ' ', Tone.Default);
            frame.Box(box, title, Tone.Border, Tone.Title);
        }
    }

    public sealed class MenuModal : Modal
    {
        public string Title;
        public string Message;
        public string[] Options;
        public int Selected;
        public HashSet<int> Danger = new HashSet<int>();
        public List<Rect> OptionRects = new List<Rect>();
        public int Result = -1;

        public MenuModal(string title, string message, string[] options, int selected)
        {
            Title = title;
            Message = message ?? "";
            Options = options == null || options.Length == 0 ? new string[] { "OK" } : options;
            Selected = Math.Max(0, Math.Min(selected, Options.Length - 1));
        }

        public override void Draw(Frame frame)
        {
            int width = Math.Min(88, Math.Max(40, frame.Width - 10));
            int textWidth = width - 4;
            List<string> message = TextUtil.Wrap(Message, textWidth);
            int height = 2 + 1 + (message.Count > 0 ? message.Count + 1 : 0) + Options.Length + 1 + 1;
            Rect box = CenterBox(frame, width, height);
            Box(frame, box, null);

            int y = box.Y + 1;
            frame.Put(box.X + 2, y++, TextUtil.Fit(Title, textWidth), Tone.Title);
            for (int i = 0; i < message.Count && y < box.Bottom - Options.Length - 2; i++)
                frame.Put(box.X + 2, y++, message[i], Tone.Default);

            y++;
            OptionRects.Clear();
            for (int i = 0; i < Options.Length; i++)
            {
                if (y >= box.Bottom - 2)
                    break;

                OptionRects.Add(new Rect(box.X + 1, y, box.W - 2, 1));
                if (i == Selected)
                {
                    frame.FillRect(new Rect(box.X + 1, y, box.W - 2, 1), ' ', Tone.Selected);
                    frame.Put(box.X + 2, y, "\u258c", Tone.SelectedAccent);
                    frame.Put(box.X + 4, y, TextUtil.Fit(Options[i], textWidth - 4), Tone.Selected);
                }
                else
                {
                    Tone tone = Danger.Contains(i) ? Tone.Danger : Tone.Default;
                    frame.Put(box.X + 2, y, "  " + TextUtil.Fit(Options[i], textWidth - 2), tone);
                }
                y++;
            }

            frame.Put(box.X + 2, box.Bottom - 2, TextUtil.Fit("\u2191\u2193 select   Enter confirm   Esc cancel", textWidth), Tone.Dim);
        }

        public override void HandleKey(ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.UpArrow || key.Key == ConsoleKey.LeftArrow)
                Selected = (Selected - 1 + Options.Length) % Options.Length;
            else if (key.Key == ConsoleKey.DownArrow || key.Key == ConsoleKey.RightArrow)
                Selected = (Selected + 1) % Options.Length;
            else if (key.Key == ConsoleKey.Home)
                Selected = 0;
            else if (key.Key == ConsoleKey.End)
                Selected = Options.Length - 1;
            else if (key.KeyChar == 'k')
                Selected = (Selected - 1 + Options.Length) % Options.Length;
            else if (key.KeyChar == 'j')
                Selected = (Selected + 1) % Options.Length;
            else if (key.Key == ConsoleKey.Enter)
            {
                Result = Selected;
                Closed = true;
            }
            else if (key.Key == ConsoleKey.Escape)
            {
                Result = -1;
                Closed = true;
            }
        }

        public override bool HandleMouse(MouseEvent mouse)
        {
            if (mouse.Action == MouseAction.Move)
            {
                for (int i = 0; i < OptionRects.Count; i++)
                {
                    if (OptionRects[i].Contains(mouse.X, mouse.Y))
                    {
                        if (Selected == i)
                            return false;
                        Selected = i;
                        return true;
                    }
                }
                return false;
            }

            if (mouse.Action == MouseAction.WheelUp)
            {
                Selected = (Selected - 1 + Options.Length) % Options.Length;
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                Selected = (Selected + 1) % Options.Length;
                return true;
            }
            if (mouse.Action == MouseAction.RightClick)
            {
                Cancel();
                return true;
            }
            if (mouse.Action == MouseAction.LeftClick || mouse.Action == MouseAction.DoubleClick)
            {
                for (int i = 0; i < OptionRects.Count; i++)
                {
                    if (OptionRects[i].Contains(mouse.X, mouse.Y))
                    {
                        Selected = i;
                        Result = i;
                        Closed = true;
                        return true;
                    }
                }
            }
            return false;
        }
    }

    public sealed class InputModal : Modal
    {
        public string Title;
        public string Label;
        public string Text;
        public int Cursor;
        public Func<string, string> Validator;
        public string Error;
        public string Result;
        private Rect _fieldRect;
        private int _fieldStart;

        public InputModal(string title, string label, string initial)
        {
            Title = title;
            Label = label ?? "";
            Text = initial ?? "";
            Cursor = Text.Length;
        }

        public override void Draw(Frame frame)
        {
            int width = Math.Min(80, Math.Max(40, frame.Width - 8));
            int textWidth = width - 4;
            List<string> label = TextUtil.Wrap(Label, textWidth);
            int height = 2 + 1 + label.Count + 1 + 1 + (string.IsNullOrEmpty(Error) ? 0 : 1) + 1;
            Rect box = CenterBox(frame, width, height);
            Box(frame, box, null);

            int y = box.Y + 1;
            frame.Put(box.X + 2, y++, TextUtil.Fit(Title, textWidth), Tone.Title);
            for (int i = 0; i < label.Count; i++)
                frame.Put(box.X + 2, y++, label[i], Tone.Default);

            y++;
            _fieldRect = new Rect(box.X + 2, y, textWidth, 1);
            _fieldStart = DrawField(frame, _fieldRect, Text, Cursor, true);
            y++;

            if (!string.IsNullOrEmpty(Error))
                frame.Put(box.X + 2, y++, TextUtil.Fit(Error, textWidth), Tone.Danger);

            frame.Put(box.X + 2, box.Bottom - 2, TextUtil.Fit("Enter accept   Esc cancel", textWidth), Tone.Dim);
        }

        public override void HandleKey(ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Enter)
            {
                string error = Validator == null ? null : Validator(Text);
                if (error != null)
                {
                    Error = error;
                    return;
                }
                Result = Text;
                Closed = true;
                return;
            }
            if (key.Key == ConsoleKey.Escape)
            {
                Result = null;
                Closed = true;
                return;
            }

            TextEditing.Edit(key, ref Text, ref Cursor);
            Error = null;
        }

        internal static int DrawField(Frame frame, Rect rect, string text, int cursor, bool focused)
        {
            frame.Put(rect.X, rect.Y, "> ", Tone.Dim);
            int fieldWidth = Math.Max(1, rect.W - 2);
            int start = cursor >= fieldWidth ? cursor - fieldWidth + 1 : 0;
            string visible = text.Length > start ? text.Substring(start) : "";
            visible = TextUtil.Fit(visible, fieldWidth);
            frame.Put(rect.X + 2, rect.Y, visible, Tone.Default);

            int cursorX = rect.X + 2 + (cursor - start);
            if (cursorX < rect.Right)
            {
                char c = cursor < text.Length ? text[cursor] : ' ';
                frame.Set(cursorX, rect.Y, c, focused ? Tone.Inverted : Tone.SelectedDim);
            }
            return start;
        }

        public override bool HandleMouse(MouseEvent mouse)
        {
            if (mouse.Action == MouseAction.RightClick)
            {
                Result = null;
                Closed = true;
                return true;
            }
            if (mouse.Action == MouseAction.LeftClick && _fieldRect.W > 0 && _fieldRect.Contains(mouse.X, mouse.Y))
            {
                int position = _fieldStart + (mouse.X - (_fieldRect.X + 2));
                Cursor = Math.Max(0, Math.Min(Text.Length, position));
                return true;
            }
            return false;
        }
    }

    public sealed class TypedConfirmModal : Modal
    {
        public string Title;
        public string Message;
        public string Required;
        public string Text = "";
        public string Error;
        public bool Result;
        private int _cursor;
        private Rect _fieldRect;
        private int _fieldStart;

        public TypedConfirmModal(string title, string message, string required)
        {
            Title = title;
            Message = message ?? "";
            Required = required;
        }

        public override void Draw(Frame frame)
        {
            int width = Math.Min(88, Math.Max(40, frame.Width - 10));
            int textWidth = width - 4;
            List<string> message = TextUtil.Wrap(Message, textWidth);
            int height = 2 + 1 + message.Count + 1 + 1 + 1 + (string.IsNullOrEmpty(Error) ? 0 : 1) + 1;
            Rect box = CenterBox(frame, width, height);
            Box(frame, box, null);

            int y = box.Y + 1;
            frame.Put(box.X + 2, y++, TextUtil.Fit(Title, textWidth), Tone.Title);
            for (int i = 0; i < message.Count; i++)
                frame.Put(box.X + 2, y++, message[i], Tone.Default);

            y++;
            frame.Put(box.X + 2, y++, TextUtil.Fit("Type " + Required + " to confirm:", textWidth), Tone.Warning);
            _fieldRect = new Rect(box.X + 2, y, textWidth, 1);
            _fieldStart = InputModal.DrawField(frame, _fieldRect, Text, _cursor, true);
            y++;

            if (!string.IsNullOrEmpty(Error))
                frame.Put(box.X + 2, y, TextUtil.Fit(Error, textWidth), Tone.Danger);

            frame.Put(box.X + 2, box.Bottom - 2, TextUtil.Fit("Enter confirm   Esc cancel", textWidth), Tone.Dim);
        }

        public override void HandleKey(ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Enter)
            {
                if (string.Equals(Text, Required, StringComparison.Ordinal))
                {
                    Result = true;
                    Closed = true;
                }
                else
                {
                    Error = "Text does not match.";
                }
                return;
            }
            if (key.Key == ConsoleKey.Escape)
            {
                Result = false;
                Closed = true;
                return;
            }

            TextEditing.Edit(key, ref Text, ref _cursor);
            Error = null;
        }

        public override void Cancel()
        {
            Result = false;
            Closed = true;
        }

        public override bool HandleMouse(MouseEvent mouse)
        {
            if (mouse.Action == MouseAction.RightClick)
            {
                Cancel();
                return true;
            }
            if (mouse.Action == MouseAction.LeftClick && _fieldRect.W > 0 && _fieldRect.Contains(mouse.X, mouse.Y))
            {
                int position = _fieldStart + (mouse.X - (_fieldRect.X + 2));
                _cursor = Math.Max(0, Math.Min(Text.Length, position));
                return true;
            }
            return false;
        }
    }

    public sealed class MultilineModal : Modal
    {
        public string Title;
        public List<string> Lines = new List<string>();
        public int CursorLine;
        public int CursorCol;
        public int ScrollLine;
        public int HOffset;
        public string Result;

        private int _visibleLines = 10;
        private int _textWidth = 60;
        private int _gutter = 4;
        private Rect _editorRect;

        public MultilineModal(string title, string text)
        {
            Title = title;
            string normalized = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            string[] parts = normalized.Split('\n');
            for (int i = 0; i < parts.Length; i++)
                Lines.Add(parts[i]);
            if (Lines.Count == 0)
                Lines.Add("");
            CursorLine = 0;
            CursorCol = 0;
        }

        public string Text
        {
            get { return string.Join("\n", Lines.ToArray()); }
        }

        public override void Draw(Frame frame)
        {
            Rect box = CenterBox(frame, Math.Max(50, frame.Width - 8), Math.Max(12, frame.Height - 4));
            Box(frame, box, null);

            int y = box.Y + 1;
            frame.Put(box.X + 2, y++, TextUtil.Fit(Title + "  \u00b7  Ctrl+S save, Esc cancel", box.W - 4), Tone.Title);

            Rect editor = new Rect(box.X + 2, y, box.W - 4, Math.Max(3, box.Bottom - y - 3));
            _editorRect = editor;
            _visibleLines = editor.H;
            _gutter = Math.Min(6, Math.Max(3, Lines.Count.ToString().Length + 1));
            _textWidth = Math.Max(10, editor.W - _gutter - 2);

            EnsureCursorVisible();

            for (int row = 0; row < editor.H; row++)
            {
                int lineIndex = ScrollLine + row;
                if (lineIndex >= Lines.Count)
                    break;

                string number = (lineIndex + 1).ToString().PadLeft(_gutter - 1);
                frame.Put(editor.X, editor.Y + row, number + "\u2502", Tone.Dim);

                string line = Lines[lineIndex];
                int start = Math.Min(HOffset, line.Length);
                string visible = start < line.Length ? line.Substring(start) : "";
                visible = TextUtil.Fit(visible, _textWidth);
                frame.Put(editor.X + _gutter + 1, editor.Y + row, visible, Tone.Default);

                if (lineIndex == CursorLine)
                {
                    int screenCol = CursorCol - start;
                    if (screenCol >= 0 && screenCol < _textWidth)
                    {
                        char c = CursorCol < line.Length ? line[CursorCol] : ' ';
                        frame.Set(editor.X + _gutter + 1 + screenCol, editor.Y + row, c, Tone.Inverted);
                    }
                }
            }

            string position = "Ln " + (CursorLine + 1) + ", Col " + (CursorCol + 1) + "   \u00b7   " + Lines.Count + " lines";
            frame.Put(box.X + 2, box.Bottom - 2, TextUtil.Fit(position, box.W - 4), Tone.Dim);
        }

        public override void HandleKey(ConsoleKeyInfo key)
        {
            bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;

            if (control && key.Key == ConsoleKey.S)
            {
                Result = Text;
                Closed = true;
                return;
            }
            if (key.Key == ConsoleKey.Escape)
            {
                Result = null;
                Closed = true;
                return;
            }

            string line = Lines[CursorLine];

            if (control && key.Key == ConsoleKey.Home)
            {
                CursorLine = 0;
                CursorCol = 0;
                return;
            }
            if (control && key.Key == ConsoleKey.End)
            {
                CursorLine = Lines.Count - 1;
                CursorCol = Lines[CursorLine].Length;
                return;
            }
            if (control && key.Key == ConsoleKey.LeftArrow)
            {
                CursorCol = PreviousWord(line, CursorCol);
                return;
            }
            if (control && key.Key == ConsoleKey.RightArrow)
            {
                CursorCol = NextWord(line, CursorCol);
                return;
            }
            if (control && key.Key == ConsoleKey.Backspace)
            {
                int start = PreviousWord(line, CursorCol);
                Lines[CursorLine] = line.Remove(start, CursorCol - start);
                CursorCol = start;
                return;
            }
            if (control && key.Key == ConsoleKey.Delete)
            {
                int end = NextWord(line, CursorCol);
                Lines[CursorLine] = line.Remove(CursorCol, end - CursorCol);
                return;
            }

            if (key.Key == ConsoleKey.UpArrow)
            {
                if (CursorLine > 0)
                {
                    CursorLine--;
                    CursorCol = Math.Min(CursorCol, Lines[CursorLine].Length);
                }
                return;
            }
            if (key.Key == ConsoleKey.DownArrow)
            {
                if (CursorLine < Lines.Count - 1)
                {
                    CursorLine++;
                    CursorCol = Math.Min(CursorCol, Lines[CursorLine].Length);
                }
                return;
            }
            if (key.Key == ConsoleKey.PageUp)
            {
                CursorLine = Math.Max(0, CursorLine - Math.Max(1, _visibleLines - 1));
                CursorCol = Math.Min(CursorCol, Lines[CursorLine].Length);
                return;
            }
            if (key.Key == ConsoleKey.PageDown)
            {
                CursorLine = Math.Min(Lines.Count - 1, CursorLine + Math.Max(1, _visibleLines - 1));
                CursorCol = Math.Min(CursorCol, Lines[CursorLine].Length);
                return;
            }
            if (key.Key == ConsoleKey.LeftArrow)
            {
                if (CursorCol > 0) CursorCol--;
                else if (CursorLine > 0)
                {
                    CursorLine--;
                    CursorCol = Lines[CursorLine].Length;
                }
                return;
            }
            if (key.Key == ConsoleKey.RightArrow)
            {
                if (CursorCol < line.Length) CursorCol++;
                else if (CursorLine < Lines.Count - 1)
                {
                    CursorLine++;
                    CursorCol = 0;
                }
                return;
            }
            if (key.Key == ConsoleKey.Home)
            {
                CursorCol = 0;
                return;
            }
            if (key.Key == ConsoleKey.End)
            {
                CursorCol = line.Length;
                return;
            }
            if (key.Key == ConsoleKey.Enter)
            {
                string left = line.Substring(0, CursorCol);
                string right = line.Substring(CursorCol);
                Lines[CursorLine] = left;
                Lines.Insert(CursorLine + 1, right);
                CursorLine++;
                CursorCol = 0;
                return;
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (CursorCol > 0)
                {
                    Lines[CursorLine] = line.Remove(CursorCol - 1, 1);
                    CursorCol--;
                }
                else if (CursorLine > 0)
                {
                    int previousLength = Lines[CursorLine - 1].Length;
                    Lines[CursorLine - 1] = Lines[CursorLine - 1] + line;
                    Lines.RemoveAt(CursorLine);
                    CursorLine--;
                    CursorCol = previousLength;
                }
                return;
            }
            if (key.Key == ConsoleKey.Delete)
            {
                if (CursorCol < line.Length)
                    Lines[CursorLine] = line.Remove(CursorCol, 1);
                else if (CursorLine < Lines.Count - 1)
                {
                    Lines[CursorLine] = line + Lines[CursorLine + 1];
                    Lines.RemoveAt(CursorLine + 1);
                }
                return;
            }
            if (key.Key == ConsoleKey.Tab)
            {
                Lines[CursorLine] = line.Insert(CursorCol, "  ");
                CursorCol += 2;
                return;
            }

            if (key.KeyChar >= ' ' && key.KeyChar != '\u007f')
            {
                Lines[CursorLine] = line.Insert(CursorCol, key.KeyChar.ToString());
                CursorCol++;
            }
        }

        public override bool HandleMouse(MouseEvent mouse)
        {
            if (mouse.Action == MouseAction.RightClick)
            {
                Result = null;
                Closed = true;
                return true;
            }
            if (mouse.Action == MouseAction.WheelUp)
            {
                MoveCursorLines(-3);
                return true;
            }
            if (mouse.Action == MouseAction.WheelDown)
            {
                MoveCursorLines(3);
                return true;
            }
            if ((mouse.Action == MouseAction.LeftClick || mouse.Action == MouseAction.DoubleClick)
                && _editorRect.W > 0 && _editorRect.Contains(mouse.X, mouse.Y))
            {
                int line = ScrollLine + (mouse.Y - _editorRect.Y);
                if (line < 0) line = 0;
                if (line >= Lines.Count) line = Lines.Count - 1;
                CursorLine = line;
                int column = mouse.X - (_editorRect.X + _gutter + 1);
                if (column < 0) column = 0;
                CursorCol = Math.Min(Lines[line].Length, HOffset + column);
                return true;
            }
            return false;
        }

        private void MoveCursorLines(int delta)
        {
            CursorLine = Math.Max(0, Math.Min(Lines.Count - 1, CursorLine + delta));
            CursorCol = Math.Min(CursorCol, Lines[CursorLine].Length);
        }

        private static int PreviousWord(string line, int column)
        {
            int i = column;
            while (i > 0 && char.IsWhiteSpace(line[i - 1])) i--;
            while (i > 0 && !char.IsWhiteSpace(line[i - 1])) i--;
            return i;
        }

        private static int NextWord(string line, int column)
        {
            int i = column;
            while (i < line.Length && !char.IsWhiteSpace(line[i])) i++;
            while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
            return i;
        }

        private void EnsureCursorVisible()
        {
            if (CursorLine < ScrollLine)
                ScrollLine = CursorLine;
            if (CursorLine >= ScrollLine + _visibleLines)
                ScrollLine = CursorLine - _visibleLines + 1;
            if (ScrollLine < 0)
                ScrollLine = 0;

            if (CursorCol < HOffset)
                HOffset = CursorCol;
            if (CursorCol >= HOffset + _textWidth)
                HOffset = CursorCol - _textWidth + 1;
            if (HOffset < 0)
                HOffset = 0;
        }
    }

    public sealed class InfoModal : Modal
    {
        public string Title;
        public List<KeyValuePair<string, string>> Fields;
        private int _scroll;
        private int _visible = 10;

        public InfoModal(string title, List<KeyValuePair<string, string>> fields)
        {
            Title = title;
            Fields = fields ?? new List<KeyValuePair<string, string>>();
        }

        public override void Draw(Frame frame)
        {
            int width = Math.Min(96, Math.Max(48, frame.Width - 10));
            int inner = width - 4;
            int labelWidth = 0;
            for (int i = 0; i < Fields.Count; i++)
                labelWidth = Math.Max(labelWidth, Fields[i].Key.Length);
            labelWidth = Math.Min(18, labelWidth + 2);

            List<InfoLine> lines = new List<InfoLine>();
            for (int i = 0; i < Fields.Count; i++)
            {
                string value = string.IsNullOrEmpty(Fields[i].Value) ? "unknown" : Fields[i].Value;
                List<string> wrapped = TextUtil.Wrap(value, Math.Max(4, inner - labelWidth));
                for (int j = 0; j < wrapped.Count; j++)
                {
                    InfoLine line = new InfoLine();
                    line.Label = j == 0 ? Fields[i].Key : "";
                    line.Text = wrapped[j];
                    lines.Add(line);
                }
            }

            int height = Math.Min(frame.Height - 2, Math.Max(8, lines.Count + 5));
            Rect box = CenterBox(frame, width, height);
            Box(frame, box, null);

            int y = box.Y + 1;
            frame.Put(box.X + 2, y++, TextUtil.Fit(Title, inner), Tone.Title);

            int contentTop = y;
            int contentBottom = box.Bottom - 2;
            _visible = Math.Max(1, contentBottom - contentTop);
            int maxScroll = Math.Max(0, lines.Count - _visible);
            if (_scroll > maxScroll) _scroll = maxScroll;
            if (_scroll < 0) _scroll = 0;

            for (int i = 0; i < _visible && _scroll + i < lines.Count; i++)
            {
                InfoLine line = lines[_scroll + i];
                if (line.Label.Length > 0)
                    frame.Put(box.X + 2, contentTop + i, TextUtil.PadRight(line.Label, labelWidth), Tone.Dim);
                frame.Put(box.X + 2 + labelWidth, contentTop + i, TextUtil.Fit(line.Text, inner - labelWidth), Tone.Default);
            }

            frame.Put(box.X + 2, box.Bottom - 2, TextUtil.Fit("\u2191\u2193 scroll   Enter/Esc close", inner), Tone.Dim);
        }

        private sealed class InfoLine
        {
            public string Label = "";
            public string Text = "";
        }

        public override void HandleKey(ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Escape || key.Key == ConsoleKey.Enter)
            {
                Closed = true;
                return;
            }
            if (key.Key == ConsoleKey.UpArrow) _scroll = Math.Max(0, _scroll - 1);
            else if (key.Key == ConsoleKey.DownArrow) _scroll++;
            else if (key.Key == ConsoleKey.PageUp) _scroll = Math.Max(0, _scroll - Math.Max(1, _visible - 1));
            else if (key.Key == ConsoleKey.PageDown) _scroll += Math.Max(1, _visible - 1);
            else if (key.Key == ConsoleKey.Home) _scroll = 0;
            else if (key.Key == ConsoleKey.End) _scroll = int.MaxValue / 2;
        }

        public override bool HandleMouse(MouseEvent mouse)
        {
            if (mouse.Action == MouseAction.RightClick)
            {
                Closed = true;
                return true;
            }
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
            return false;
        }
    }

    internal static class TextEditing
    {
        /// <summary>Applies editing keys to a single-line field. Returns true when handled.</summary>
        public static bool Edit(ConsoleKeyInfo key, ref string text, ref int cursor)
        {
            if (cursor < 0) cursor = 0;
            if (cursor > text.Length) cursor = text.Length;

            switch (key.Key)
            {
                case ConsoleKey.Backspace:
                    if (cursor > 0)
                    {
                        text = text.Remove(cursor - 1, 1);
                        cursor--;
                    }
                    return true;
                case ConsoleKey.Delete:
                    if (cursor < text.Length)
                        text = text.Remove(cursor, 1);
                    return true;
                case ConsoleKey.LeftArrow:
                    if (cursor > 0) cursor--;
                    return true;
                case ConsoleKey.RightArrow:
                    if (cursor < text.Length) cursor++;
                    return true;
                case ConsoleKey.Home:
                    cursor = 0;
                    return true;
                case ConsoleKey.End:
                    cursor = text.Length;
                    return true;
            }

            if (key.KeyChar >= ' ' && key.KeyChar != '\u007f')
            {
                text = text.Insert(cursor, key.KeyChar.ToString());
                cursor++;
                return true;
            }
            return false;
        }
    }
}
