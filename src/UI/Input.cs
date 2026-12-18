using System;

namespace XAgent.UI
{
    public enum InputKind
    {
        Key,
        Mouse,
        Resize
    }

    public enum MouseAction
    {
        LeftClick,
        DoubleClick,
        RightClick,
        WheelUp,
        WheelDown,
        Move
    }

    public struct MouseEvent
    {
        public int X;
        public int Y;
        public MouseAction Action;

        public MouseEvent(int x, int y, MouseAction action)
        {
            X = x;
            Y = y;
            Action = action;
        }
    }

    /// <summary>
    /// One unit of input from the terminal. Keys keep the familiar
    /// ConsoleKeyInfo shape; mouse events carry 0-based screen coordinates.
    /// </summary>
    public struct InputEvent
    {
        public InputKind Kind;
        public ConsoleKeyInfo Key;
        public MouseEvent Mouse;

        public static InputEvent FromKey(ConsoleKeyInfo key)
        {
            InputEvent ev = new InputEvent();
            ev.Kind = InputKind.Key;
            ev.Key = key;
            return ev;
        }

        public static InputEvent FromMouse(MouseEvent mouse)
        {
            InputEvent ev = new InputEvent();
            ev.Kind = InputKind.Mouse;
            ev.Mouse = mouse;
            return ev;
        }

        public static InputEvent Resize()
        {
            InputEvent ev = new InputEvent();
            ev.Kind = InputKind.Resize;
            return ev;
        }
    }
}
