using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using XAgent.Core;

namespace XAgent.UI
{
    /// <summary>
    /// Raw console access: alternate screen, hidden cursor, UTF-8, ANSI on
    /// Windows 10+, and native key/mouse events through ReadConsoleInput.
    /// Falls back to Console.ReadKey when native input is unavailable.
    /// </summary>
    public sealed class Terminal : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool ReadConsoleInput(IntPtr hConsoleInput, [Out] INPUT_RECORD[] lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleScreenBufferInfo(IntPtr hConsoleOutput, out CONSOLE_SCREEN_BUFFER_INFO lpConsoleScreenBufferInfo);

        [StructLayout(LayoutKind.Sequential)]
        internal struct COORD
        {
            public short X;
            public short Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SMALL_RECT
        {
            public short Left;
            public short Top;
            public short Right;
            public short Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct CONSOLE_SCREEN_BUFFER_INFO
        {
            public COORD dwSize;
            public COORD dwCursorPosition;
            public ushort wAttributes;
            public SMALL_RECT srWindow;
            public COORD dwMaximumWindowSize;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct KEY_EVENT_RECORD
        {
            // Win32 BOOL. Deliberately int, not bool: a MarshalAs(Bool) field
            // inside the INPUT_RECORD union makes the .NET Framework marshaller
            // shift every following field by two bytes, which breaks all key
            // input while leaving mouse input intact.
            public int bKeyDown;
            public ushort wRepeatCount;
            public ushort wVirtualKeyCode;
            public ushort wVirtualScanCode;
            public char UnicodeChar;
            public uint dwControlKeyState;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MOUSE_EVENT_RECORD
        {
            public COORD dwMousePosition;
            public uint dwButtonState;
            public uint dwControlKeyState;
            public uint dwEventFlags;
        }

        [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
        internal struct INPUT_RECORD
        {
            [FieldOffset(0)]
            public ushort EventType;
            [FieldOffset(4)]
            public KEY_EVENT_RECORD KeyEvent;
            [FieldOffset(4)]
            public MOUSE_EVENT_RECORD MouseEvent;
        }

        private const int StdInputHandle = -10;
        private const int StdOutputHandle = -11;

        private const uint EnableProcessedInput = 0x0001;
        private const uint EnableLineInput = 0x0002;
        private const uint EnableEchoInput = 0x0004;
        private const uint EnableWindowInput = 0x0008;
        private const uint EnableMouseInput = 0x0010;
        private const uint EnableQuickEditMode = 0x0040;
        private const uint EnableExtendedFlags = 0x0080;
        private const uint EnableVirtualTerminalInput = 0x0200;
        private const uint EnableVirtualTerminalProcessing = 0x0004;

        private const ushort KeyEventType = 0x0001;
        private const ushort MouseEventType = 0x0002;
        private const ushort WindowBufferSizeEventType = 0x0004;

        private const uint MouseMoved = 0x0001;
        private const uint DoubleClick = 0x0002;
        private const uint MouseWheeled = 0x0004;
        private const uint MouseHorizontalWheeled = 0x0008;
        private const uint LeftButton = 0x0001;
        private const uint RightButton = 0x0002;

        private const uint ShiftPressed = 0x0010;
        private const uint LeftAltPressed = 0x0002;
        private const uint RightAltPressed = 0x0001;
        private const uint LeftCtrlPressed = 0x0008;
        private const uint RightCtrlPressed = 0x0004;

        private readonly IntPtr _inputHandle;
        private readonly IntPtr _outputHandle;
        private readonly Queue<InputEvent> _pending = new Queue<InputEvent>();
        private readonly bool _ansi;
        private readonly bool _windows;

        private uint _originalInputMode;
        private bool _haveOriginalInputMode;
        private bool _nativeInput;
        private bool _entered;
        private bool _disposed;
        private ConsoleCancelEventHandler _cancelHandler;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool Ansi { get { return _ansi; } }

        public Terminal()
        {
            _windows = AppPaths.IsWindows;
            try { Console.Title = "XAgent Manager"; } catch { }
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            try { Console.InputEncoding = new UTF8Encoding(false); } catch { }

            if (_windows)
            {
                _outputHandle = GetStdHandle(StdOutputHandle);
                _inputHandle = GetStdHandle(StdInputHandle);

                uint mode;
                if (GetConsoleMode(_inputHandle, out mode))
                {
                    _originalInputMode = mode;
                    _haveOriginalInputMode = true;
                }

                _ansi = EnableAnsi();
            }
            else
            {
                // Unix terminals speak ANSI natively. Keys are read through
                // Mono's Console.ReadKey; mouse input is Windows-only.
                _ansi = true;
            }

            RefreshSize();
        }

        private bool EnableAnsi()
        {
            try
            {
                uint mode;
                if (!GetConsoleMode(_outputHandle, out mode))
                    return false;
                return SetConsoleMode(_outputHandle, mode | EnableVirtualTerminalProcessing);
            }
            catch
            {
                return false;
            }
        }

        private bool EnableRawInput()
        {
            if (!_haveOriginalInputMode)
                return false;

            uint mode = _originalInputMode;
            mode |= EnableMouseInput | EnableWindowInput | EnableExtendedFlags;
            // VT input would turn arrow keys into escape sequences and break
            // ReadConsoleInput based navigation.
            mode &= ~(EnableQuickEditMode | EnableLineInput | EnableEchoInput | EnableProcessedInput | EnableVirtualTerminalInput);
            return SetConsoleMode(_inputHandle, mode);
        }

        private void RestoreInput()
        {
            if (!_haveOriginalInputMode)
                return;
            try { SetConsoleMode(_inputHandle, _originalInputMode); } catch { }
        }

        public void RefreshSize()
        {
            try
            {
                int w = Console.WindowWidth;
                int h = Console.WindowHeight;
                if (w > 0 && h > 0)
                {
                    Width = Math.Max(20, w);
                    Height = Math.Max(10, h);
                    return;
                }
            }
            catch
            {
            }

            int columns;
            int lines;
            if (int.TryParse(Environment.GetEnvironmentVariable("COLUMNS"), out columns)
                && int.TryParse(Environment.GetEnvironmentVariable("LINES"), out lines)
                && columns > 0 && lines > 0)
            {
                Width = Math.Max(20, columns);
                Height = Math.Max(10, lines);
                return;
            }

            Width = 100;
            Height = 30;
        }

        public void Enter()
        {
            if (_entered)
                return;

            if (_ansi)
                Console.Write("\u001b[?1049h\u001b[?25l\u001b[2J\u001b[H");
            else
                Console.Clear();

            if (_windows)
            {
                _nativeInput = EnableRawInput();
                if (!_nativeInput)
                {
                    try { Console.TreatControlCAsInput = true; } catch { }
                }
            }
            else
            {
                _nativeInput = false;
                // Restore the terminal before exiting on SIGINT.
                _cancelHandler = delegate(object sender, ConsoleCancelEventArgs e)
                {
                    e.Cancel = true;
                    try { Leave(); } catch { }
                    Environment.Exit(130);
                };
                try { Console.CancelKeyPress += _cancelHandler; } catch { }
            }

            _entered = true;
        }

        public void Leave()
        {
            if (!_entered)
                return;

            if (_windows)
            {
                RestoreInput();
            }
            else if (_cancelHandler != null)
            {
                try { Console.CancelKeyPress -= _cancelHandler; } catch { }
                _cancelHandler = null;
            }

            if (_ansi)
                Console.Write("\u001b[0m\u001b[?25h\u001b[?1049l");
            else
            {
                Console.ResetColor();
                Console.Clear();
            }
            _entered = false;
        }

        public void Render(Frame frame)
        {
            if (!_ansi)
                Console.Clear();

            StringBuilder sb = new StringBuilder(frame.Width * frame.Height + 256);
            frame.Render(sb, _ansi);
            Console.Write(sb.ToString());
        }

        /// <summary>
        /// Reads one key or mouse event. Mouse events are only produced when the
        /// console input handle accepted ENABLE_MOUSE_INPUT; otherwise the
        /// caller simply gets keys.
        /// </summary>
        public InputEvent ReadEvent()
        {
            while (true)
            {
                if (_pending.Count > 0)
                    return _pending.Dequeue();

                if (!_nativeInput)
                    return InputEvent.FromKey(Console.ReadKey(true));

                INPUT_RECORD[] buffer = new INPUT_RECORD[1];
                uint read;
                if (!ReadConsoleInput(_inputHandle, buffer, (uint)buffer.Length, out read))
                {
                    _nativeInput = false;
                    try { Console.TreatControlCAsInput = true; } catch { }
                    return InputEvent.FromKey(Console.ReadKey(true));
                }

                for (int i = 0; i < read; i++)
                {
                    INPUT_RECORD record = buffer[i];

                    if (record.EventType == KeyEventType)
                    {
                        KEY_EVENT_RECORD key = record.KeyEvent;
                        if (key.bKeyDown == 0 || IsModifierKey(key))
                            continue;

                        bool shift = (key.dwControlKeyState & ShiftPressed) != 0;
                        bool alt = (key.dwControlKeyState & (LeftAltPressed | RightAltPressed)) != 0;
                        bool control = (key.dwControlKeyState & (LeftCtrlPressed | RightCtrlPressed)) != 0;

                        InputEvent ev = InputEvent.FromKey(new ConsoleKeyInfo(
                            key.UnicodeChar,
                            (ConsoleKey)key.wVirtualKeyCode,
                            shift,
                            alt,
                            control));

                        for (int repeat = 1; repeat < key.wRepeatCount; repeat++)
                            _pending.Enqueue(ev);
                        return ev;
                    }

                    if (record.EventType == MouseEventType)
                    {
                        MouseEvent mouse;
                        if (TryReadMouse(record.MouseEvent, out mouse))
                            return InputEvent.FromMouse(mouse);
                        continue;
                    }

                    if (record.EventType == WindowBufferSizeEventType)
                    {
                        RefreshSize();
                        return InputEvent.Resize();
                    }
                }
            }
        }

        private bool TryReadMouse(MOUSE_EVENT_RECORD record, out MouseEvent mouse)
        {
            mouse = new MouseEvent();

            int left = 0;
            int top = 0;
            CONSOLE_SCREEN_BUFFER_INFO info;
            if (GetConsoleScreenBufferInfo(_outputHandle, out info))
            {
                left = info.srWindow.Left;
                top = info.srWindow.Top;
            }
            int x = record.dwMousePosition.X - left;
            int y = record.dwMousePosition.Y - top;

            if ((record.dwEventFlags & MouseHorizontalWheeled) != 0)
                return false;

            if ((record.dwEventFlags & MouseWheeled) != 0)
            {
                short delta = (short)((record.dwButtonState >> 16) & 0xFFFF);
                if (delta == 0)
                    return false;
                mouse = new MouseEvent(x, y, delta > 0 ? MouseAction.WheelUp : MouseAction.WheelDown);
                return true;
            }

            if ((record.dwEventFlags & MouseMoved) != 0)
            {
                // Hover only: ignore drags so text selection and button holds
                // do not repaint the world on every pixel.
                if (record.dwButtonState != 0)
                    return false;
                mouse = new MouseEvent(x, y, MouseAction.Move);
                return true;
            }

            MouseAction action;
            if ((record.dwEventFlags & DoubleClick) != 0)
                action = MouseAction.DoubleClick;
            else if ((record.dwButtonState & LeftButton) != 0)
                action = MouseAction.LeftClick;
            else if ((record.dwButtonState & RightButton) != 0)
                action = MouseAction.RightClick;
            else
                return false;

            mouse = new MouseEvent(x, y, action);
            return true;
        }

        private static bool IsModifierKey(KEY_EVENT_RECORD key)
        {
            if (key.UnicodeChar != '\0')
                return false;

            ushort vk = key.wVirtualKeyCode;
            return vk == 0x10 // shift
                || vk == 0x11 // control
                || vk == 0x12 // alt
                || vk == 0x14 // caps lock
                || vk == 0x5B || vk == 0x5C // windows keys
                || vk == 0x90 || vk == 0x91; // num lock, scroll lock
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            Leave();
            _disposed = true;
        }
    }
}
