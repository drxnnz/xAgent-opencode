using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace XAgent.UI
{
    public static class TextUtil
    {
        public static string Fit(string text, int width)
        {
            if (width <= 0)
                return "";
            if (text == null)
                text = "";

            text = text.Replace("\r", " ").Replace("\n", " ").Replace("\t", "    ");
            if (text.Length <= width)
                return text;
            if (width == 1)
                return text.Substring(0, 1);
            return text.Substring(0, width - 1) + "\u2026";
        }

        public static string PadRight(string text, int width)
        {
            string fitted = Fit(text, width);
            if (fitted.Length >= width)
                return fitted;
            return fitted + new string(' ', width - fitted.Length);
        }

        public static List<string> Wrap(string text, int width)
        {
            List<string> lines = new List<string>();
            if (text == null)
                text = "";
            if (width < 2)
                width = 2;

            string[] raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < raw.Length; i++)
            {
                string paragraph = raw[i];
                if (paragraph.Length == 0)
                {
                    lines.Add("");
                    continue;
                }

                int indent = 0;
                while (indent < paragraph.Length && paragraph[indent] == ' ')
                    indent++;

                string prefix = new string(' ', Math.Min(indent, width - 1));
                int available = Math.Max(1, width - prefix.Length);
                WrapWords(paragraph.Substring(indent), available, prefix, lines);
            }
            return lines;
        }

        private static void WrapWords(string paragraph, int width, string prefix, List<string> lines)
        {
            if (paragraph.Length == 0)
            {
                lines.Add(prefix);
                return;
            }

            string[] words = paragraph.Split(' ');
            StringBuilder line = new StringBuilder();
            for (int w = 0; w < words.Length; w++)
            {
                string word = words[w];
                if (word.Length == 0)
                    continue;

                while (word.Length > width)
                {
                    if (line.Length > 0)
                    {
                        lines.Add(prefix + line.ToString());
                        line.Length = 0;
                    }
                    lines.Add(prefix + word.Substring(0, width));
                    word = word.Substring(width);
                }

                if (line.Length == 0)
                {
                    line.Append(word);
                }
                else if (line.Length + 1 + word.Length <= width)
                {
                    line.Append(' ').Append(word);
                }
                else
                {
                    lines.Add(prefix + line.ToString());
                    line.Length = 0;
                    line.Append(word);
                }
            }

            if (line.Length > 0)
                lines.Add(prefix + line.ToString());
        }

        public static string HumanSize(long bytes)
        {
            if (bytes < 1024)
                return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            double value = bytes / 1024.0;
            if (value < 1024)
                return value.ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            value /= 1024.0;
            if (value < 1024)
                return value.ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            value /= 1024.0;
            return value.ToString("0.0", CultureInfo.InvariantCulture) + " GB";
        }

        public static string ShortenPath(string path, int max)
        {
            if (string.IsNullOrEmpty(path) || path.Length <= max)
                return path ?? "";
            if (max <= 4)
                return path.Substring(path.Length - max);
            return "\u2026" + path.Substring(path.Length - (max - 1));
        }

        public static string Plural(int count, string one, string many)
        {
            return count + " " + (count == 1 ? one : many);
        }

        public static string Clock(DateTime value)
        {
            return value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
