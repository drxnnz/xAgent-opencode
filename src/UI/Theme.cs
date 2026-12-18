using System;

namespace XAgent.UI
{
    public enum Tone
    {
        Default,
        Dim,
        Bright,
        Accent,
        Info,
        Danger,
        Warning,
        Success,
        Border,
        Title,
        Selected,
        SelectedDim,
        SelectedAccent,
        Marked,
        Hover,
        Scrim,
        Link,
        Inverted,
        NavSelected,
        NavAccent,
        AccentInverse
    }

    /// <summary>
    /// Restrained palette: white/gray base, cyan for the brand and active
    /// chrome, green for healthy/default, blue for config-defined agents,
    /// amber for warnings and red for destructive actions. Every sequence
    /// starts with a reset so bold/background never bleeds into the next cell.
    /// </summary>
    public static class Theme
    {
        public static string Sgr(Tone tone)
        {
            string style;
            switch (tone)
            {
                case Tone.Dim: style = "\u001b[38;5;244m"; break;
                case Tone.Bright: style = "\u001b[38;5;255;1m"; break;
                case Tone.Accent: style = "\u001b[38;5;73;1m"; break;
                case Tone.Info: style = "\u001b[38;5;110m"; break;
                case Tone.Danger: style = "\u001b[38;5;203;1m"; break;
                case Tone.Warning: style = "\u001b[38;5;179m"; break;
                case Tone.Success: style = "\u001b[38;5;114m"; break;
                case Tone.Border: style = "\u001b[38;5;240m"; break;
                case Tone.Title: style = "\u001b[38;5;255;1m"; break;
                case Tone.Selected: style = "\u001b[38;5;255;48;5;237;1m"; break;
                case Tone.SelectedDim: style = "\u001b[38;5;250;48;5;237m"; break;
                case Tone.SelectedAccent: style = "\u001b[38;5;73;48;5;237;1m"; break;
                case Tone.Marked: style = "\u001b[38;5;250;48;5;235m"; break;
                case Tone.Hover: style = "\u001b[38;5;255;48;5;235m"; break;
                case Tone.Scrim: style = "\u001b[38;5;238m"; break;
                case Tone.Link: style = "\u001b[38;5;73;4m"; break;
                case Tone.Inverted: style = "\u001b[38;5;16;48;5;255;1m"; break;
                case Tone.NavSelected: style = "\u001b[38;5;255;48;5;237;1m"; break;
                case Tone.NavAccent: style = "\u001b[38;5;73;48;5;237;1m"; break;
                case Tone.AccentInverse: style = "\u001b[38;5;16;48;5;73;1m"; break;
                default: style = "\u001b[38;5;252m"; break;
            }
            return "\u001b[0m" + style;
        }

        public const string Reset = "\u001b[0m";
    }
}
