using System;
using System.Collections.Generic;
using System.IO;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class App
    {
        public const string Version = "3.1.1";

        private readonly List<Screen> _screens = new List<Screen>();
        private readonly List<string> _navLabels = new List<string>();
        private Terminal _terminal;
        private int _navIndex;
        private bool _navFocused = true;
        private bool _quitRequested;
        private int _navHover = -1;
        private string _status = "";
        private int _frameWidth = 110;
        private int _frameHeight = 34;

        public AppSettings Settings;
        public AppLog Log;
        public EnvironmentSnapshot Env { get; private set; }
        public AgentRepository Repo { get; private set; }
        public BackupService Backups { get; private set; }
        public string SettingsPath { get; private set; }

        public App(AppSettings settings, AppLog log, string settingsPath)
        {
            Settings = settings;
            Log = log;
            SettingsPath = settingsPath;
            Backups = new BackupService(AppPaths.Backups, log, Version);

            _screens.Add(new DashboardScreen());
            _screens.Add(new AgentsScreen());
            _screens.Add(new InstallScreen());
            _screens.Add(new ProfilesScreen());
            _screens.Add(new BackupsScreen());
            _screens.Add(new SettingsScreen());
            _screens.Add(new LogsScreen());
            _screens.Add(new HelpScreen());

            for (int i = 0; i < _screens.Count; i++)
                _navLabels.Add(_screens[i].Title);
            _navLabels.Add("Quit");

            ReloadEnvironment();
            RefreshAgents();
            SetNav(0, true);
        }

        public void Run(Terminal terminal)
        {
            _terminal = terminal;
            terminal.Enter();
            try
            {
                bool redraw = true;
                while (!_quitRequested)
                {
                    if (redraw)
                    {
                        terminal.RefreshSize();
                        Frame frame = BuildFrame(terminal.Width, terminal.Height);
                        terminal.Render(frame);
                        redraw = false;
                    }
                    redraw = ProcessEvent(terminal.ReadEvent());
                }
            }
            finally
            {
                terminal.Leave();
            }
        }

        public Frame BuildFrame(int width, int height)
        {
            _frameWidth = width;
            _frameHeight = height;
            Frame frame = new Frame(width, height);
            if (width < 72 || height < 20)
            {
                DrawTooSmall(frame);
                return frame;
            }

            DrawHeader(frame);
            DrawNav(frame);
            DrawContent(frame);
            DrawFooter(frame);
            return frame;
        }

        private static void DrawTooSmall(Frame frame)
        {
            frame.Center(0, frame.Height / 2 - 1, frame.Width, "Terminal too small", Tone.Bright);
            frame.Center(0, frame.Height / 2 + 1, frame.Width,
                "Resize to at least 72 x 20  (current " + frame.Width + " x " + frame.Height + ")", Tone.Dim);
        }

        private void DrawHeader(Frame frame)
        {
            frame.Put(1, 0, "XAGENT", Tone.Accent);
            frame.Put(10, 0, "OpenCode Agent Manager", Tone.Dim);
            string version = "v" + Version;
            frame.Put(frame.Width - 1 - version.Length, 0, version, Tone.Dim);
            frame.HLine(0, 1, frame.Width, '\u2500', Tone.Border);
        }

        private void DrawNav(Frame frame)
        {
            frame.Put(1, 2, "MENU", Tone.Dim);

            int top = 3;
            for (int i = 0; i < _navLabels.Count; i++)
            {
                int y = top + i;
                if (y >= frame.Height - 2)
                    break;

                bool active = i == _navIndex;
                if (active)
                {
                    Tone tone = _navFocused ? Tone.NavSelected : Tone.SelectedDim;
                    frame.FillRect(new Rect(0, y, 25, 1), ' ', tone);
                    frame.Put(1, y, "\u258c", Tone.NavAccent);
                    frame.Put(3, y, _navLabels[i], tone);
                }
                else if (i == _navHover)
                {
                    frame.FillRect(new Rect(0, y, 25, 1), ' ', Tone.Hover);
                    frame.Put(1, y, "  " + _navLabels[i], Tone.Hover);
                }
                else
                {
                    frame.Put(1, y, "  " + _navLabels[i], i < _screens.Count ? Tone.Default : Tone.Dim);
                }
            }

            int infoTop = frame.Height - 9;
            if (infoTop > top + _navLabels.Count + 1)
            {
                frame.HLine(1, infoTop, 23, '\u2500', Tone.Border);
                frame.Put(1, infoTop + 1, "DEFAULT AGENT", Tone.Dim);
                frame.Put(1, infoTop + 2, TextUtil.Fit(string.IsNullOrEmpty(Env.DefaultAgent) ? "(not set)" : Env.DefaultAgent, 23), Tone.Default);
                frame.Put(1, infoTop + 4, "CONFIG", Tone.Dim);
                frame.Put(1, infoTop + 5, TextUtil.Fit(TextUtil.ShortenPath(Env.PrimaryConfigDir, 23), 23), Tone.Default);
            }

            frame.VLine(25, 2, frame.Height - 4, '\u2502', Tone.Border);
        }

        private void DrawContent(Frame frame)
        {
            Rect content = ContentRect(frame.Width, frame.Height);
            if (_navIndex < _screens.Count)
            {
                Screen screen = _screens[_navIndex];
                frame.Box(content, screen.Title, Tone.Border, Tone.Title);
                Rect inner = ContentInner(frame.Width, frame.Height);
                screen.Draw(this, frame, inner, !_navFocused);
            }
            else
            {
                frame.Box(content, "Quit", Tone.Border, Tone.Title);
                frame.Put(content.X + 2, content.Y + 2, "Press Enter to exit XAgent.", Tone.Default);
                frame.Put(content.X + 2, content.Y + 4, "Agents, settings and backups stay on disk.", Tone.Dim);
                frame.Put(content.X + 2, content.Y + 6, "Esc returns to the menu.", Tone.Dim);
            }
        }

        private static Rect ContentRect(int width, int height)
        {
            return new Rect(27, 2, width - 28, height - 4);
        }

        private static Rect ContentInner(int width, int height)
        {
            Rect content = ContentRect(width, height);
            return new Rect(content.X + 2, content.Y + 1, content.W - 4, content.H - 2);
        }

        private void DrawFooter(Frame frame)
        {
            frame.HLine(0, frame.Height - 2, frame.Width, '\u2500', Tone.Border);

            string hints = _navFocused
                ? "\u2190\u2192\u2191\u2193 navigate   Enter open   ? help   q quit"
                : (_navIndex < _screens.Count ? _screens[_navIndex].Hints + "   \u2190/Esc menu" : "");

            int statusWidth = Math.Min(_status.Length, Math.Max(0, frame.Width / 2));
            int hintWidth = Math.Max(0, frame.Width - 3 - statusWidth);
            frame.Put(1, frame.Height - 1, TextUtil.Fit(hints, hintWidth), Tone.Dim);
            if (statusWidth > 0)
                frame.Put(frame.Width - 1 - statusWidth, frame.Height - 1, TextUtil.Fit(_status, statusWidth), Tone.Accent);
        }

        private bool ProcessEvent(InputEvent ev)
        {
            if (ev.Kind == InputKind.Mouse)
                return ProcessMouse(ev.Mouse);
            if (ev.Kind == InputKind.Key)
            {
                ProcessKey(ev.Key);
                return true;
            }
            return true;
        }

        private void ProcessKey(ConsoleKeyInfo key)
        {
            bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
            bool alt = (key.Modifiers & ConsoleModifiers.Alt) != 0;

            if ((control && !alt && key.Key == ConsoleKey.C) || key.KeyChar == '\u0003')
            {
                if (RequestQuit())
                    _quitRequested = true;
                return;
            }
            if (control && !alt && key.Key == ConsoleKey.Q)
            {
                if (RequestQuit())
                    _quitRequested = true;
                return;
            }
            if (key.Key == ConsoleKey.F1)
            {
                NavigateTo("Help");
                return;
            }

            if (_navFocused)
            {
                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                    case ConsoleKey.LeftArrow:
                        MoveNav(-1);
                        return;
                    case ConsoleKey.DownArrow:
                    case ConsoleKey.RightArrow:
                        MoveNav(1);
                        return;
                    case ConsoleKey.Enter:
                        if (_navIndex >= _screens.Count)
                        {
                            if (RequestQuit())
                                _quitRequested = true;
                        }
                        else
                        {
                            _navFocused = false;
                            _screens[_navIndex].OnEnter(this);
                        }
                        return;
                    case ConsoleKey.Tab:
                        _navFocused = false;
                        return;
                }

                if (key.KeyChar == 'q' || key.KeyChar == 'Q')
                {
                    if (RequestQuit())
                        _quitRequested = true;
                    return;
                }
                if (key.KeyChar == '?')
                {
                    NavigateTo("Help");
                    return;
                }
                return;
            }

            Screen screen = _navIndex < _screens.Count ? _screens[_navIndex] : null;
            if (screen != null && screen.VimNavigation)
                key = TranslateVim(key);

            if (screen != null && screen.HandleKey(this, key))
                return;

            if (key.Key == ConsoleKey.LeftArrow || key.Key == ConsoleKey.Escape || key.Key == ConsoleKey.Tab)
            {
                _navFocused = true;
                return;
            }
        }

        private static ConsoleKeyInfo TranslateVim(ConsoleKeyInfo key)
        {
            bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
            if (control && key.Key == ConsoleKey.D)
                return new ConsoleKeyInfo('\0', ConsoleKey.PageDown, false, false, false);
            if (control && key.Key == ConsoleKey.U)
                return new ConsoleKeyInfo('\0', ConsoleKey.PageUp, false, false, false);
            if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0)
                return key;

            if (key.KeyChar == 'j')
                return new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false);
            if (key.KeyChar == 'k')
                return new ConsoleKeyInfo('\0', ConsoleKey.UpArrow, false, false, false);
            if (key.KeyChar == 'g')
                return new ConsoleKeyInfo('\0', ConsoleKey.Home, false, false, false);
            if (key.KeyChar == 'G')
                return new ConsoleKeyInfo('\0', ConsoleKey.End, false, false, false);
            return key;
        }

        private bool ProcessMouse(MouseEvent mouse)
        {
            int width = _frameWidth;
            int height = _frameHeight;

            // Left menu.
            if (mouse.X < 25 && mouse.Y >= 3 && mouse.Y < 3 + _navLabels.Count)
            {
                int index = mouse.Y - 3;

                if (mouse.Action == MouseAction.Move)
                {
                    if (_navHover == index)
                        return false;
                    _navHover = index;
                    return true;
                }
                if (mouse.Action == MouseAction.WheelUp)
                {
                    MoveNav(-1);
                    return true;
                }
                if (mouse.Action == MouseAction.WheelDown)
                {
                    MoveNav(1);
                    return true;
                }
                if (mouse.Action == MouseAction.LeftClick)
                {
                    _navHover = index;
                    _navFocused = true;
                    SetNav(index, true);
                    return true;
                }
                if (mouse.Action == MouseAction.DoubleClick)
                {
                    _navHover = index;
                    _navFocused = true;
                    SetNav(index, true);
                    if (index < _screens.Count)
                        _navFocused = false;
                    else if (RequestQuit())
                        _quitRequested = true;
                    return true;
                }
                return false;
            }

            bool hoverChanged = _navHover != -1;
            _navHover = -1;

            // Content pane.
            if (mouse.X >= 27 && mouse.X < width - 1 && mouse.Y >= 2 && mouse.Y < height - 2)
            {
                bool focusChanged = false;
                if (mouse.Action == MouseAction.LeftClick && _navIndex < _screens.Count && _navFocused)
                {
                    _navFocused = false;
                    focusChanged = true;
                }

                Screen screen = _navIndex < _screens.Count ? _screens[_navIndex] : null;
                if (screen != null && screen.HandleMouse(this, mouse, ContentInner(width, height)))
                    return true;

                if (mouse.Action == MouseAction.RightClick)
                {
                    _navFocused = true;
                    return true;
                }
                return hoverChanged || focusChanged;
            }

            // Header or footer.
            if (mouse.Action == MouseAction.LeftClick && !_navFocused)
            {
                _navFocused = true;
                return true;
            }
            return hoverChanged;
        }

        private void MoveNav(int delta)
        {
            int next = (_navIndex + delta + _navLabels.Count) % _navLabels.Count;
            _navIndex = next;
            if (next < _screens.Count)
                _screens[next].OnEnter(this);
        }

        private void SetNav(int index, bool enter)
        {
            if (index < 0 || index >= _navLabels.Count)
                index = 0;
            _navIndex = index;
            if (enter && index < _screens.Count)
                _screens[index].OnEnter(this);
        }

        public void NavigateTo(string title)
        {
            for (int i = 0; i < _navLabels.Count; i++)
            {
                if (string.Equals(_navLabels[i], title, StringComparison.OrdinalIgnoreCase))
                {
                    _navIndex = i;
                    if (i < _screens.Count)
                        _screens[i].OnEnter(this);
                    _navFocused = i >= _screens.Count;
                    return;
                }
            }
        }

        private bool RequestQuit()
        {
            if (_terminal == null)
                return true;

            int choice = ShowMenu(
                "Quit XAgent?",
                "Agents, settings and backups stay on disk.",
                new string[] { "Quit", "Cancel" },
                0,
                new int[0]);
            return choice == 0;
        }

        public void ReloadEnvironment()
        {
            Env = OpenCodeEnvironment.Discover(Directory.GetCurrentDirectory(), Settings.AgentDirectoryOverride);
            Repo = new AgentRepository(Env, Log);
        }

        public void RefreshAgents()
        {
            if (Repo != null)
                Repo.Refresh();
        }

        public void SaveSettings()
        {
            Settings.Save(SettingsPath);
        }

        public Installer CreateInstaller()
        {
            return new Installer(Repo, Backups, Log, Version);
        }

        public void Toast(string message)
        {
            _status = message ?? "";
        }

        public void RunModal(Modal modal)
        {
            if (_terminal == null)
            {
                modal.Closed = true;
                return;
            }

            bool redraw = true;
            while (!modal.Closed)
            {
                if (redraw)
                {
                    _terminal.RefreshSize();
                    Frame frame = BuildFrame(_terminal.Width, _terminal.Height);
                    frame.DimAll();
                    modal.Draw(frame);
                    _terminal.Render(frame);
                    redraw = false;
                }

                InputEvent ev = _terminal.ReadEvent();
                if (ev.Kind == InputKind.Key)
                {
                    modal.HandleKey(ev.Key);
                    redraw = true;
                }
                else if (ev.Kind == InputKind.Mouse)
                {
                    if (modal.HandleOutsideClick(ev.Mouse))
                        redraw = true;
                    else
                        redraw = modal.HandleMouse(ev.Mouse);
                }
                else
                {
                    redraw = true;
                }
            }
        }

        public int ShowMenu(string title, string message, string[] options, int defaultIndex, int[] danger)
        {
            MenuModal modal = new MenuModal(title, message, options, defaultIndex);
            if (danger != null)
                for (int i = 0; i < danger.Length; i++)
                    modal.Danger.Add(danger[i]);
            RunModal(modal);
            return modal.Result;
        }

        public void ShowMessage(string title, string message)
        {
            ShowMenu(title, message, new string[] { "OK" }, 0, null);
        }

        public string ShowInput(string title, string label, string initial, Func<string, string> validator)
        {
            InputModal modal = new InputModal(title, label, initial);
            modal.Validator = validator;
            RunModal(modal);
            return modal.Result;
        }

        public bool ShowTypedConfirm(string title, string message, string required)
        {
            TypedConfirmModal modal = new TypedConfirmModal(title, message, required);
            RunModal(modal);
            return modal.Result;
        }

        public string ShowEditor(string title, string text)
        {
            MultilineModal modal = new MultilineModal(title, text);
            RunModal(modal);
            return modal.Result;
        }

        public string Snapshot(int width, int height)
        {
            return BuildFrame(width, height).ToPlainText();
        }

        /// <summary>Test hook: process one key and redraw, without a terminal.</summary>
        internal void SmokeKey(ConsoleKeyInfo key)
        {
            ProcessKey(key);
            BuildFrame(110, 34);
        }

        /// <summary>Test hook: process one mouse event and redraw, without a terminal.</summary>
        internal void SmokeMouse(MouseEvent mouse)
        {
            BuildFrame(110, 34);
            ProcessMouse(mouse);
            BuildFrame(110, 34);
        }

        internal bool QuitRequested
        {
            get { return _quitRequested; }
        }

        internal int NavIndex
        {
            get { return _navIndex; }
        }

        internal bool NavFocused
        {
            get { return _navFocused; }
        }
    }
}
