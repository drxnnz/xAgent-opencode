using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace XAgent.Core
{
    public enum LogLevel
    {
        Debug,
        Info,
        Warn,
        Error
    }

    /// <summary>Small rotating text log. One file, three rotated generations.</summary>
    public sealed class AppLog
    {
        private const long MaxBytes = 1024 * 1024;
        private readonly object _gate = new object();
        private readonly string _path;

        public AppLog(string path)
        {
            _path = path;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
        }

        public string FilePath { get { return _path; } }

        public void Info(string message) { Write(LogLevel.Info, message); }
        public void Warn(string message) { Write(LogLevel.Warn, message); }
        public void Error(string message) { Write(LogLevel.Error, message); }
        public void Debug(string message) { Write(LogLevel.Debug, message); }

        public void Error(string message, Exception ex)
        {
            Write(LogLevel.Error, message + " :: " + ex.GetType().Name + ": " + ex.Message);
        }

        private void Write(LogLevel level, string message)
        {
            if (message == null)
                message = "";

            lock (_gate)
            {
                try
                {
                    RotateIfNeeded();
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
                        + "  " + level.ToString().ToUpperInvariant().PadRight(5)
                        + "  " + message.Replace("\r\n", "\n").Replace("\n", "\n                          ");
                    File.AppendAllText(_path, line + Environment.NewLine, new UTF8Encoding(false));
                }
                catch
                {
                    // Logging must never take the app down.
                }
            }
        }

        private void RotateIfNeeded()
        {
            if (!File.Exists(_path) || new FileInfo(_path).Length < MaxBytes)
                return;

            string baseName = Path.Combine(
                Path.GetDirectoryName(_path),
                Path.GetFileNameWithoutExtension(_path));
            string ext = Path.GetExtension(_path);

            string oldest = baseName + ".3" + ext;
            if (File.Exists(oldest))
                File.Delete(oldest);

            for (int i = 2; i >= 1; i--)
            {
                string from = baseName + "." + i + ext;
                string to = baseName + "." + (i + 1) + ext;
                if (File.Exists(from))
                    File.Move(from, to);
            }

            File.Move(_path, baseName + ".1" + ext);
        }

        public IList<string> Tail(int count)
        {
            List<string> lines = new List<string>();
            lock (_gate)
            {
                if (!File.Exists(_path))
                    return lines;

                try
                {
                    Queue<string> queue = new Queue<string>();
                    using (StreamReader reader = new StreamReader(_path, Encoding.UTF8, true))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            queue.Enqueue(line);
                            if (queue.Count > count)
                                queue.Dequeue();
                        }
                    }
                    lines.AddRange(queue);
                }
                catch
                {
                }
            }
            return lines;
        }

        public void Clear()
        {
            lock (_gate)
            {
                try
                {
                    if (File.Exists(_path))
                        File.Delete(_path);
                }
                catch
                {
                }
            }
        }
    }
}
