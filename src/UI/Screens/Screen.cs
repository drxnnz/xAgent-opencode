using System;

namespace XAgent.UI
{
    public abstract class Screen
    {
        public abstract string Title { get; }

        public virtual void OnEnter(App app)
        {
        }

        public abstract void Draw(App app, Frame frame, Rect area, bool focused);

        /// <summary>Handles a key while the content pane is focused. Return true when consumed.</summary>
        public abstract bool HandleKey(App app, ConsoleKeyInfo key);

        /// <summary>Handles a mouse event inside the content pane. Return true when consumed.</summary>
        public virtual bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            return false;
        }

        /// <summary>When true, j/k/g/G and Ctrl+D/Ctrl+U are translated to list navigation.</summary>
        public virtual bool VimNavigation
        {
            get { return false; }
        }

        public virtual string Hints
        {
            get { return ""; }
        }

        protected static void Section(Frame frame, Rect area, ref int y, string title)
        {
            if (y >= area.Bottom)
                return;

            frame.Put(area.X, y, title, Tone.Accent);
            int used = title.Length + 2;
            if (area.W > used)
                frame.HLine(area.X + used, y, area.W - used, '\u2500', Tone.Border);
            y++;
        }

        protected static void LabelValue(Frame frame, int x, int y, int labelWidth, int totalWidth, string label, string value, Tone valueTone)
        {
            frame.Put(x, y, TextUtil.PadRight(label, labelWidth), Tone.Dim);
            frame.Put(x + labelWidth, y, TextUtil.Fit(value, Math.Max(0, totalWidth - labelWidth)), valueTone);
        }

        protected static void EmptyState(Frame frame, Rect area, string title, string detail)
        {
            int y = area.Y + Math.Max(0, area.H / 2 - 2);
            frame.Center(area.X, y, area.W, title, Tone.Bright);
            frame.Center(area.X, y + 2, area.W, detail, Tone.Dim);
        }

        /// <summary>Total width for a bracketed button, based on the longest label.</summary>
        protected static int UniformButtonWidth(params string[] labels)
        {
            int max = 0;
            for (int i = 0; i < labels.Length; i++)
                max = Math.Max(max, labels[i] == null ? 0 : labels[i].Length);
            return max + 4;
        }

        /// <summary>Draws "[ label ]" padded to a uniform width.</summary>
        protected static string ButtonText(string label, int width)
        {
            int inner = Math.Max(0, width - 2);
            string text = " " + (label ?? "") + " ";
            if (text.Length > inner)
                text = text.Substring(0, inner);
            return "[" + text.PadRight(inner) + "]";
        }
    }
}
