using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace XAgent.Core
{
    public enum JsonKind
    {
        Object,
        Array,
        String,
        Number,
        Boolean,
        Null
    }

    public sealed class JsoncException : Exception
    {
        public int Position;

        public JsoncException(string message, int position)
            : base(message + " (at offset " + position + ")")
        {
            Position = position;
        }
    }

    public sealed class JsonMember
    {
        public string Key;
        public int KeyStart;
        public int KeyEnd;
        public int Start;   // key start
        public int End;     // value end
        public JsonNode Value;
        public int CommaIndex = -1;
    }

    public sealed class JsonNode
    {
        public JsonKind Kind;
        public int Start;
        public int End;
        public string StringValue;
        public bool BooleanValue;
        public List<JsonMember> Members = new List<JsonMember>();
        public List<JsonNode> Items = new List<JsonNode>();
        public List<int> ItemCommas = new List<int>();

        public JsonMember FindMember(string key)
        {
            if (Kind != JsonKind.Object)
                return null;

            JsonMember found = null;
            for (int i = 0; i < Members.Count; i++)
            {
                if (string.Equals(Members[i].Key, key, StringComparison.Ordinal))
                    found = Members[i];
            }
            return found;
        }

        public string GetString(string key, string fallback)
        {
            JsonMember member = FindMember(key);
            if (member == null || member.Value.Kind != JsonKind.String)
                return fallback;
            return member.Value.StringValue;
        }

        public bool GetBool(string key, bool fallback)
        {
            JsonMember member = FindMember(key);
            if (member == null || member.Value.Kind != JsonKind.Boolean)
                return fallback;
            return member.Value.BooleanValue;
        }

        public int GetInt(string key, int fallback)
        {
            JsonMember member = FindMember(key);
            if (member == null)
                return fallback;

            int value;
            if (member.Value.Kind == JsonKind.Number
                && int.TryParse(member.Value.StringValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return value;
            return fallback;
        }

        public List<string> GetStringArray(string key)
        {
            List<string> result = new List<string>();
            JsonMember member = FindMember(key);
            if (member == null || member.Value.Kind != JsonKind.Array)
                return result;

            for (int i = 0; i < member.Value.Items.Count; i++)
            {
                JsonNode item = member.Value.Items[i];
                if (item.Kind == JsonKind.String)
                    result.Add(item.StringValue);
            }
            return result;
        }

        public JsonNode GetObject(params string[] path)
        {
            JsonNode current = this;
            for (int i = 0; i < path.Length; i++)
            {
                if (current == null || current.Kind != JsonKind.Object)
                    return null;
                JsonMember member = current.FindMember(path[i]);
                current = member == null ? null : member.Value;
            }
            return current;
        }
    }

    /// <summary>
    /// JSONC reader that keeps source offsets, so a single property can be
    /// removed without reformatting or losing comments in the rest of the file.
    /// Accepts // comments, /* */ comments and trailing commas, matching what
    /// OpenCode accepts for opencode.jsonc.
    /// </summary>
    public sealed class JsoncDocument
    {
        public string Text { get; private set; }
        public JsonNode Root { get; private set; }

        private JsoncDocument(string text, JsonNode root)
        {
            Text = text;
            Root = root;
        }

        public static JsoncDocument Parse(string text)
        {
            if (text == null)
                throw new ArgumentNullException("text");

            Parser parser = new Parser(text);
            JsonNode root = parser.ParseRoot();
            return new JsoncDocument(text, root);
        }

        public static bool TryParse(string text, out JsoncDocument document, out string error)
        {
            try
            {
                document = Parse(text);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                document = null;
                error = ex.Message;
                return false;
            }
        }

        public JsonNode FindObject(params string[] path)
        {
            return Root.GetObject(path);
        }

        /// <summary>
        /// Removes one member from an object and returns the new text. The
        /// result is re-parsed before it is returned; a failed edit throws and
        /// the caller still has the original file on disk.
        /// </summary>
        public string RemoveMember(JsonNode obj, string key)
        {
            if (obj == null || obj.Kind != JsonKind.Object)
                throw new ArgumentException("Target node is not an object.");

            JsonMember target = null;
            int index = -1;
            for (int i = 0; i < obj.Members.Count; i++)
            {
                if (string.Equals(obj.Members[i].Key, key, StringComparison.Ordinal))
                {
                    target = obj.Members[i];
                    index = i;
                }
            }

            if (target == null)
                throw new JsoncException("Member '" + key + "' was not found.", obj.Start);

            int start;
            int end;

            if (target.CommaIndex >= 0)
            {
                start = target.Start;
                end = target.CommaIndex + 1;
            }
            else if (index > 0 && obj.Members[index - 1].CommaIndex >= 0)
            {
                // Remove the member first, then the preceding comma on its own,
                // so any comment between the two members survives.
                string withoutMember = Text.Remove(target.Start, target.End - target.Start);
                string edited = withoutMember.Remove(obj.Members[index - 1].CommaIndex, 1);
                JsoncDocument checkComment = Parse(edited);
                if (checkComment.Root.Kind != JsonKind.Object)
                    throw new JsoncException("Edit would not leave a valid root object.", target.Start);
                return edited;
            }
            else
            {
                start = target.Start;
                end = target.End;
            }

            string result = Text.Substring(0, start) + Text.Substring(end);
            JsoncDocument check = Parse(result);
            if (check.Root.Kind != JsonKind.Object)
                throw new JsoncException("Edit would not leave a valid root object.", start);
            return result;
        }

        public string RemoveArrayItem(JsonNode array, int index)
        {
            if (array == null || array.Kind != JsonKind.Array)
                throw new ArgumentException("Target node is not an array.");
            if (index < 0 || index >= array.Items.Count)
                throw new ArgumentOutOfRangeException("index");

            JsonNode item = array.Items[index];
            int comma = array.ItemCommas[index];
            int start;
            int end;

            if (comma >= 0)
            {
                start = item.Start;
                end = comma + 1;
            }
            else if (index > 0 && array.ItemCommas[index - 1] >= 0)
            {
                start = array.ItemCommas[index - 1];
                end = item.End;
            }
            else
            {
                start = item.Start;
                end = item.End;
            }

            string result = Text.Substring(0, start) + Text.Substring(end);
            Parse(result);
            return result;
        }

        public static string DescribePosition(string text, int position)
        {
            int line = 1;
            int column = 1;
            for (int i = 0; i < position && i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    line++;
                    column = 1;
                }
                else
                {
                    column++;
                }
            }
            return "line " + line + ", column " + column;
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _pos;

            public Parser(string text)
            {
                _text = text;
                _pos = 0;
            }

            public JsonNode ParseRoot()
            {
                SkipTrivia();
                if (_pos >= _text.Length)
                    throw new JsoncException("Document is empty.", _pos);

                JsonNode value = ParseValue();
                SkipTrivia();
                if (_pos < _text.Length)
                    throw new JsoncException("Unexpected content after the root value.", _pos);
                return value;
            }

            private void SkipTrivia()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (char.IsWhiteSpace(c))
                    {
                        _pos++;
                        continue;
                    }

                    if (c == '/' && _pos + 1 < _text.Length)
                    {
                        char next = _text[_pos + 1];
                        if (next == '/')
                        {
                            _pos += 2;
                            while (_pos < _text.Length && _text[_pos] != '\n' && _text[_pos] != '\r')
                                _pos++;
                            continue;
                        }
                        if (next == '*')
                        {
                            _pos += 2;
                            while (_pos + 1 < _text.Length && !(_text[_pos] == '*' && _text[_pos + 1] == '/'))
                                _pos++;
                            if (_pos + 1 >= _text.Length)
                                throw new JsoncException("Unterminated block comment.", _pos);
                            _pos += 2;
                            continue;
                        }
                    }

                    break;
                }
            }

            private char Peek()
            {
                return _pos < _text.Length ? _text[_pos] : '\0';
            }

            private JsonNode ParseValue()
            {
                SkipTrivia();
                if (_pos >= _text.Length)
                    throw new JsoncException("Expected a value.", _pos);

                char c = _text[_pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                if (MatchLiteral("true")) return MakeLiteral(JsonKind.Boolean, true);
                if (MatchLiteral("false")) return MakeLiteral(JsonKind.Boolean, false);
                if (MatchLiteral("null")) return MakeLiteral(JsonKind.Null, false);

                throw new JsoncException("Unexpected character '" + c + "'.", _pos);
            }

            private JsonNode MakeLiteral(JsonKind kind, bool value)
            {
                int start = _pos - (kind == JsonKind.Null ? 4 : (value ? 4 : 5));
                JsonNode node = new JsonNode();
                node.Kind = kind;
                node.Start = start;
                node.End = _pos;
                node.BooleanValue = value;
                return node;
            }

            private bool MatchLiteral(string literal)
            {
                if (_pos + literal.Length > _text.Length)
                    return false;
                if (string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0)
                    return false;
                _pos += literal.Length;
                return true;
            }

            private JsonNode ParseObject()
            {
                JsonNode node = new JsonNode();
                node.Kind = JsonKind.Object;
                node.Start = _pos;
                _pos++; // {
                SkipTrivia();

                while (true)
                {
                    SkipTrivia();
                    if (Peek() == '}')
                    {
                        _pos++;
                        break;
                    }
                    if (_pos >= _text.Length)
                        throw new JsoncException("Unterminated object.", _pos);

                    int keyStart = _pos;
                    if (Peek() != '"')
                        throw new JsoncException("Expected an object key.", _pos);
                    string key = ReadStringRaw();
                    int keyEnd = _pos;

                    SkipTrivia();
                    if (Peek() != ':')
                        throw new JsoncException("Expected ':' after object key.", _pos);
                    _pos++;

                    JsonNode value = ParseValue();

                    JsonMember member = new JsonMember();
                    member.Key = key;
                    member.KeyStart = keyStart;
                    member.KeyEnd = keyEnd;
                    member.Start = keyStart;
                    member.End = value.End;
                    member.Value = value;
                    node.Members.Add(member);

                    SkipTrivia();
                    if (Peek() == ',')
                    {
                        member.CommaIndex = _pos;
                        _pos++;
                        continue;
                    }
                    if (Peek() == '}')
                    {
                        _pos++;
                        break;
                    }
                    throw new JsoncException("Expected ',' or '}' in object.", _pos);
                }

                node.End = _pos;
                return node;
            }

            private JsonNode ParseArray()
            {
                JsonNode node = new JsonNode();
                node.Kind = JsonKind.Array;
                node.Start = _pos;
                _pos++; // [
                SkipTrivia();

                while (true)
                {
                    SkipTrivia();
                    if (Peek() == ']')
                    {
                        _pos++;
                        break;
                    }
                    if (_pos >= _text.Length)
                        throw new JsoncException("Unterminated array.", _pos);

                    JsonNode value = ParseValue();
                    node.Items.Add(value);

                    SkipTrivia();
                    int comma = -1;
                    if (Peek() == ',')
                    {
                        comma = _pos;
                        _pos++;
                    }
                    node.ItemCommas.Add(comma);

                    if (comma < 0)
                    {
                        SkipTrivia();
                        if (Peek() == ']')
                        {
                            _pos++;
                            break;
                        }
                        throw new JsoncException("Expected ',' or ']' in array.", _pos);
                    }
                }

                node.End = _pos;
                return node;
            }

            private JsonNode ParseString()
            {
                int start = _pos;
                string value = ReadStringRaw();
                JsonNode node = new JsonNode();
                node.Kind = JsonKind.String;
                node.Start = start;
                node.End = _pos;
                node.StringValue = value;
                return node;
            }

            private string ReadStringRaw()
            {
                if (Peek() != '"')
                    throw new JsoncException("Expected a string.", _pos);
                _pos++;

                StringBuilder sb = new StringBuilder();
                while (_pos < _text.Length)
                {
                    char c = _text[_pos++];
                    if (c == '"')
                        return sb.ToString();

                    if (c == '\\')
                    {
                        if (_pos >= _text.Length)
                            throw new JsoncException("Unterminated escape.", _pos);
                        char esc = _text[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_pos + 4 > _text.Length)
                                    throw new JsoncException("Truncated unicode escape.", _pos);
                                int code;
                                if (!int.TryParse(_text.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    throw new JsoncException("Invalid unicode escape.", _pos);
                                sb.Append((char)code);
                                _pos += 4;
                                break;
                            default:
                                throw new JsoncException("Invalid escape '\\" + esc + "'.", _pos - 1);
                        }
                        continue;
                    }

                    if (c == '\n' || c == '\r')
                        throw new JsoncException("Newline inside a string.", _pos - 1);
                    if (c < ' ')
                        throw new JsoncException("Control character inside a string.", _pos - 1);

                    sb.Append(c);
                }

                throw new JsoncException("Unterminated string.", _pos);
            }

            private JsonNode ParseNumber()
            {
                int start = _pos;
                if (Peek() == '-')
                    _pos++;

                if (Peek() == '0')
                {
                    _pos++;
                }
                else if (Peek() >= '1' && Peek() <= '9')
                {
                    while (Peek() >= '0' && Peek() <= '9')
                        _pos++;
                }
                else
                {
                    throw new JsoncException("Invalid number.", _pos);
                }

                if (Peek() == '.')
                {
                    _pos++;
                    if (!(Peek() >= '0' && Peek() <= '9'))
                        throw new JsoncException("Invalid fraction.", _pos);
                    while (Peek() >= '0' && Peek() <= '9')
                        _pos++;
                }

                if (Peek() == 'e' || Peek() == 'E')
                {
                    _pos++;
                    if (Peek() == '+' || Peek() == '-')
                        _pos++;
                    if (!(Peek() >= '0' && Peek() <= '9'))
                        throw new JsoncException("Invalid exponent.", _pos);
                    while (Peek() >= '0' && Peek() <= '9')
                        _pos++;
                }

                string token = _text.Substring(start, _pos - start);
                double check;
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out check))
                    throw new JsoncException("Invalid number.", start);

                JsonNode node = new JsonNode();
                node.Kind = JsonKind.Number;
                node.Start = start;
                node.End = _pos;
                node.StringValue = token;
                return node;
            }
        }
    }

    /// <summary>Tiny JSON string helpers for the few files XAgent writes itself.</summary>
    public static class Json
    {
        public static string Quote(string value)
        {
            return "\"" + Escape(value) + "\"";
        }

        public static string Escape(string value)
        {
            if (value == null)
                return "";

            StringBuilder sb = new StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ')
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
