using System;
using System.IO;
using System.Text;

namespace XAgent.Core
{
    /// <summary>
    /// Reads text with BOM detection and writes it back atomically while
    /// preserving the original encoding. Config files are never truncated in
    /// place: a failed write leaves the original untouched.
    /// </summary>
    public sealed class TextFile
    {
        public string Text;
        public Encoding Encoding;
        public bool HasBom;

        private TextFile() { }

        public static TextFile Read(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Encoding encoding;
            int offset = DetectBom(bytes, out encoding);

            if (encoding == null)
                encoding = new UTF8Encoding(false);

            string text = encoding.GetString(bytes, offset, bytes.Length - offset);
            TextFile file = new TextFile();
            file.Text = text;
            file.Encoding = encoding;
            file.HasBom = offset > 0;
            return file;
        }

        public static void WriteAtomic(string path, string text, Encoding sourceEncoding, bool bom)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(dir);

            Encoding encoding = Normalize(sourceEncoding, bom);
            byte[] body = encoding.GetBytes(text);
            byte[] preamble = encoding.GetPreamble();

            string temp = Path.Combine(dir, Path.GetFileName(path) + ".xagent-tmp-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    if (preamble != null && preamble.Length > 0)
                        stream.Write(preamble, 0, preamble.Length);
                    stream.Write(body, 0, body.Length);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); } catch { }
                }
            }
        }

        public static void WriteAtomic(string path, string text)
        {
            WriteAtomic(path, text, new UTF8Encoding(false), false);
        }

        private static Encoding Normalize(Encoding encoding, bool bom)
        {
            if (encoding is UTF8Encoding)
                return new UTF8Encoding(bom);
            if (encoding is UnicodeEncoding)
                return new UnicodeEncoding(encoding.CodePage == 1201, bom);
            if (encoding is UTF32Encoding)
                return new UTF32Encoding(encoding.CodePage == 12001, bom);
            return encoding ?? new UTF8Encoding(bom);
        }

        private static int DetectBom(byte[] bytes, out Encoding encoding)
        {
            encoding = null;

            // Four-byte BOMs must be checked before the two-byte UTF-16 ones:
            // FF FE 00 00 is UTF-32 LE, not UTF-16 LE.
            if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
            {
                encoding = new UTF32Encoding(false, true);
                return 4;
            }
            if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
            {
                encoding = new UTF32Encoding(true, true);
                return 4;
            }
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encoding = new UTF8Encoding(true);
                return 3;
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                encoding = new UnicodeEncoding(false, true);
                return 2;
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                encoding = new UnicodeEncoding(true, true);
                return 2;
            }
            return 0;
        }
    }
}
