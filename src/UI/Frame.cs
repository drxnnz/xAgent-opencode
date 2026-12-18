using System;
using System.Text;

namespace XAgent.UI
{
    public struct Rect
    {
        public int X;
        public int Y;
        public int W;
        public int H;

        public Rect(int x, int y, int w, int h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public int Right { get { return X + W; } }
        public int Bottom { get { return Y + H; } }

        public Rect Inset(int padX, int padY)
        {
            return new Rect(X + padX, Y + padY, Math.Max(0, W - padX * 2), Math.Max(0, H - padY * 2));
        }

        public Rect Inset(int left, int top, int right, int bottom)
        {
            return new Rect(
                X + left,
                Y + top,
                Math.Max(0, W - left - right),
                Math.Max(0, H - top - bottom));
        }

        public bool Contains(int x, int y)
        {
            return x >= X && x < Right && y >= Y && y < Bottom;
        }
    }

    /// <summary>
    /// Full-screen character buffer. Every cell carries a tone, and every frame
    /// is fully repainted, so there are no leftover artifacts from a previous
    /// screen.
    /// </summary>
    public sealed class Frame
    {
        private readonly int _width;
        private readonly int _height;
        private readonly char[] _chars;
        private readonly Tone[] _tones;

        public Frame(int width, int height)
        {
            _width = Math.Max(1, width);
            _height = Math.Max(1, height);
            _chars = new char[_width * _height];
            _tones = new Tone[_width * _height];
            Clear(Tone.Default);
        }

        public int Width { get { return _width; } }
        public int Height { get { return _height; } }

        public void Clear(Tone tone)
        {
            for (int i = 0; i < _chars.Length; i++)
            {
                _chars[i] = ' ';
                _tones[i] = tone;
            }
        }

        public void Set(int x, int y, char c, Tone tone)
        {
            if (x < 0 || y < 0 || x >= _width || y >= _height)
                return;

            // Never let file content inject terminal control sequences or
            // broken surrogate halves into the frame.
            if (c < ' ' || c == '\u007f' || char.IsSurrogate(c))
                c = ' ';

            int index = y * _width + x;
            _chars[index] = c;
            _tones[index] = tone;
        }

        public void Put(int x, int y, string text, Tone tone)
        {
            if (text == null)
                return;

            int cx = x;
            int cy = y;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                    continue;
                if (c == '\n')
                {
                    cy++;
                    cx = x;
                    continue;
                }
                if (c == '\t')
                {
                    for (int t = 0; t < 4; t++)
                        Set(cx++, cy, ' ', tone);
                    continue;
                }
                Set(cx++, cy, c, tone);
            }
        }

        public void FillRect(Rect rect, char c, Tone tone)
        {
            for (int y = rect.Y; y < rect.Bottom; y++)
                for (int x = rect.X; x < rect.Right; x++)
                    Set(x, y, c, tone);
        }

        /// <summary>
        /// Flattens the frame to a dark scrim. Used behind modals so the popup
        /// owns the focus; the modal's own box repaints its surface.
        /// </summary>
        public void DimAll()
        {
            for (int i = 0; i < _tones.Length; i++)
                _tones[i] = Tone.Scrim;
        }

        internal Tone GetTone(int x, int y)
        {
            if (x < 0 || y < 0 || x >= _width || y >= _height)
                return Tone.Default;
            return _tones[y * _width + x];
        }

        public void HLine(int x, int y, int width, char c, Tone tone)
        {
            for (int i = 0; i < width; i++)
                Set(x + i, y, c, tone);
        }

        public void VLine(int x, int y, int height, char c, Tone tone)
        {
            for (int i = 0; i < height; i++)
                Set(x, y + i, c, tone);
        }

        public void Box(Rect rect, string title, Tone borderTone, Tone titleTone)
        {
            if (rect.W < 2 || rect.H < 2)
                return;

            int right = rect.Right - 1;
            int bottom = rect.Bottom - 1;

            Set(rect.X, rect.Y, '\u250c', borderTone);
            Set(right, rect.Y, '\u2510', borderTone);
            Set(rect.X, bottom, '\u2514', borderTone);
            Set(right, bottom, '\u2518', borderTone);

            for (int x = rect.X + 1; x < right; x++)
            {
                Set(x, rect.Y, '\u2500', borderTone);
                Set(x, bottom, '\u2500', borderTone);
            }
            for (int y = rect.Y + 1; y < bottom; y++)
            {
                Set(rect.X, y, '\u2502', borderTone);
                Set(right, y, '\u2502', borderTone);
            }

            if (!string.IsNullOrEmpty(title) && rect.W > 6)
            {
                string label = " " + TextUtil.Fit(title, rect.W - 6) + " ";
                Put(rect.X + 2, rect.Y, label, titleTone);
            }
        }

        public int TextBlock(Rect rect, string text, Tone tone)
        {
            System.Collections.Generic.List<string> lines = TextUtil.Wrap(text, rect.W);
            int count = Math.Min(rect.H, lines.Count);
            for (int i = 0; i < count; i++)
                Put(rect.X, rect.Y + i, lines[i], tone);
            return count;
        }

        public void Center(int x, int y, int width, string text, Tone tone)
        {
            string fitted = TextUtil.Fit(text, width);
            int offset = Math.Max(0, (width - fitted.Length) / 2);
            Put(x + offset, y, fitted, tone);
        }

        public string ToPlainText()
        {
            StringBuilder sb = new StringBuilder();
            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                    sb.Append(_chars[y * _width + x]);
                if (y < _height - 1)
                    sb.Append('\n');
            }
            return sb.ToString();
        }

        public void Render(StringBuilder sb, bool ansi)
        {
            sb.Length = 0;
            if (ansi)
                sb.Append("\u001b[H");

            for (int y = 0; y < _height; y++)
            {
                Tone active = Tone.Default;
                if (ansi)
                    sb.Append(Theme.Sgr(active));

                for (int x = 0; x < _width; x++)
                {
                    int index = y * _width + x;
                    Tone tone = _tones[index];
                    if (ansi && tone != active)
                    {
                        sb.Append(Theme.Sgr(tone));
                        active = tone;
                    }
                    sb.Append(_chars[index]);
                }

                if (ansi)
                    sb.Append(Theme.Reset);
                if (y < _height - 1)
                    sb.Append("\r\n");
            }
        }
    }
}
