using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace INVedit.Formats
{
    /// <summary>
    /// The JSON text of 1.8 to 1.12 written-book pages, as far as plain text needs it. The
    /// .NET assemblies the app references have no JSON reader, hence this small one.
    /// </summary>
    internal static class BookText
    {
        /// <summary>Deepest nesting read; anything deeper is treated as not JSON.</summary>
        const int MaxDepth = 32;

        /// <summary>Stands for a JSON number, true, false or null.</summary>
        static readonly object Literal = new object();

        /// <summary>A component key, or a quoted list item, in text that the game's lenient
        /// reader may take as a component although it is not strict JSON.</summary>
        static readonly Regex Component = new Regex(
            "[{\\[,;]\\s*[\"']?(text|translate|extra|score|selector|keybind)[\"']?\\s*[:=]"
            + "|[\\[,]\\s*[\"']");

        /// <summary>Encodes plain text as a JSON string literal.</summary>
        public static string Encode(string text)
        {
            var result = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') result.Append('\\').Append(c);
                else if (c == '\n') result.Append("\\n");
                else if (c == '\r') result.Append("\\r");
                else if (c == '\t') result.Append("\\t");
                else if (c < ' ') result.Append("\\u").Append(((int)c).ToString("x4"));
                else result.Append(c);
            }
            return result.Append('"').ToString();
        }

        /// <summary>Gets the plain text of a stored page. A page that is not JSON is its own
        /// text, as in the game. Single-quoted strings are read, as the game reads them;
        /// other lenient forms of a component are refused, never taken as plain text.
        /// </summary>
        /// <param name="stored">The page as stored.</param>
        /// <param name="text">The plain text; the stored page when this fails.</param>
        /// <returns>False when the page is JSON with formatting or other components that
        /// plain text would lose.</returns>
        public static bool TryDecode(string stored, out string text)
        {
            text = stored;
            string trimmed = stored.Trim();
            if (trimmed.Length == 0 || "\"'{[".IndexOf(trimmed[0]) < 0) return true;
            int position = 0;
            object value;
            if (!Read(trimmed, ref position, 0, out value) || position != trimmed.Length)
                return "{[".IndexOf(trimmed[0]) < 0 || !Component.IsMatch(trimmed);
            var plain = new StringBuilder();
            if (!Flatten(value, plain)) return false;
            text = plain.ToString();
            return true;
        }

        /// <summary>Appends the text of a component that has nothing but text.</summary>
        static bool Flatten(object value, StringBuilder result)
        {
            if (value is string s)
            {
                result.Append(s);
                return true;
            }
            if (value is List<object> list)
            {
                foreach (object item in list)
                    if (!Flatten(item, result)) return false;
                return true;
            }
            var map = value as Dictionary<string, object>;
            if (map == null || !map.ContainsKey("text")) return false;
            foreach (string key in map.Keys)
                if (key != "text" && key != "extra") return false;
            if (!Flatten(map["text"], result)) return false;
            return !map.ContainsKey("extra") || Flatten(map["extra"], result);
        }

        /// <summary>Skips white space.</summary>
        static void Skip(string json, ref int position)
        {
            while (position < json.Length && char.IsWhiteSpace(json[position])) position++;
        }

        /// <summary>Consumes a character, with white space around it, if it is next.</summary>
        static bool Take(string json, ref int position, char expected)
        {
            Skip(json, ref position);
            if (position >= json.Length || json[position] != expected) return false;
            position++;
            Skip(json, ref position);
            return true;
        }

        /// <summary>Reads one value.</summary>
        static bool Read(string json, ref int position, int depth, out object value)
        {
            value = null;
            if (depth > MaxDepth) return false;
            Skip(json, ref position);
            if (position >= json.Length) return false;
            if (json[position] == '"' || json[position] == '\'')
            {
                string text;
                bool ok = ReadString(json, ref position, out text);
                value = text;
                return ok;
            }
            if (Take(json, ref position, '['))
            {
                var list = new List<object>();
                value = list;
                if (Take(json, ref position, ']')) return true;
                do
                {
                    object item;
                    if (!Read(json, ref position, depth + 1, out item)) return false;
                    list.Add(item);
                }
                while (Take(json, ref position, ','));
                return Take(json, ref position, ']');
            }
            if (Take(json, ref position, '{'))
            {
                var map = new Dictionary<string, object>();
                value = map;
                if (Take(json, ref position, '}')) return true;
                do
                {
                    string key;
                    object item;
                    if (!ReadString(json, ref position, out key)
                        || !Take(json, ref position, ':')
                        || !Read(json, ref position, depth + 1, out item)) return false;
                    map[key] = item;
                }
                while (Take(json, ref position, ','));
                return Take(json, ref position, '}');
            }
            int start = position;
            while (position < json.Length
                && (char.IsLetterOrDigit(json[position]) || "+-.".IndexOf(json[position]) >= 0))
                position++;
            value = Literal;
            // Any other bare word is not JSON: "[note]" is plain text.
            string word = json.Substring(start, position - start);
            double number;
            return word == "true" || word == "false" || word == "null"
                || double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture,
                    out number);
        }

        /// <summary>Reads a string literal.</summary>
        static bool ReadString(string json, ref int position, out string value)
        {
            value = null;
            if (position >= json.Length || "\"'".IndexOf(json[position]) < 0) return false;
            char quote = json[position];
            var result = new StringBuilder();
            for (position++; position < json.Length; position++)
            {
                char c = json[position];
                if (c == quote)
                {
                    position++;
                    value = result.ToString();
                    return true;
                }
                if (c == '\\')
                {
                    if (++position >= json.Length) return false;
                    c = json[position];
                    if (c == 'n') c = '\n';
                    else if (c == 'r') c = '\r';
                    else if (c == 't') c = '\t';
                    else if (c == 'b') c = '\b';
                    else if (c == 'f') c = '\f';
                    else if (c == 'u')
                    {
                        int code;
                        if (position + 4 >= json.Length || !int.TryParse(
                                json.Substring(position + 1, 4), NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture, out code))
                            return false;
                        c = (char)code;
                        position += 4;
                    }
                }
                result.Append(c);
            }
            return false;
        }
    }
}
