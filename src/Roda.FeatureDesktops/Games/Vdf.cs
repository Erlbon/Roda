// Roda addition (new file, 7 Dec 2026, the games desktop 2235C, 2242B). Licensed under the Apache License 2.0.
// Steam's key-value files, our own reader: the text form (libraryfolders.vdf, appmanifest_*.acf, localconfig.vdf,
// loginusers.vdf) and the binary form (shortcuts.vdf, the non-Steam games). Read only; Roda never writes Steam's files.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>One key with either a value or child keys. Keys are matched without regard to case, as Steam does.</summary>
    public sealed class VdfNode
    {
        private readonly List<VdfNode> _children = new List<VdfNode>();

        public VdfNode(string key, string value = null)
        {
            Key = key ?? "";
            Value = value;
        }

        public string Key { get; }

        /// <summary>The value; null for a node with children.</summary>
        public string Value { get; }

        public IReadOnlyList<VdfNode> Children => _children;

        internal void Add(VdfNode child) => _children.Add(child);

        /// <summary>The first child with this key, or null.</summary>
        public VdfNode this[string key] =>
            _children.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));

        /// <summary>Follows a path of keys ("Software", "Valve", "Steam", "apps"); null where one is missing.</summary>
        public VdfNode Path(params string[] keys)
        {
            VdfNode n = this;
            foreach (string k in keys)
            {
                n = n?[k];
                if (n == null) return null;
            }
            return n;
        }

        /// <summary>A child's value, or null.</summary>
        public string Get(string key) => this[key]?.Value;

        public long GetLong(string key, long fallback = 0) =>
            long.TryParse(Get(key), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long v) ? v : fallback;

        public override string ToString() => Value == null ? Key + " {" + _children.Count + "}" : Key + " = " + Value;
    }

    public static class Vdf
    {
        /// <summary>Reads Steam's text key-value form. The result is a root node whose children are the file's
        /// top-level keys (usually one, such as "AppState"). Anything unreadable after a point is left out, never thrown.</summary>
        public static VdfNode ParseText(string text)
        {
            var root = new VdfNode("");
            if (string.IsNullOrEmpty(text)) return root;
            var stack = new Stack<VdfNode>();
            stack.Push(root);
            int i = 0;
            string pendingKey = null;
            while (true)
            {
                string token = NextToken(text, ref i, out bool quoted);
                if (token == null) break;
                if (!quoted && token == "{")
                {
                    var node = new VdfNode(pendingKey ?? "");
                    stack.Peek().Add(node);
                    stack.Push(node);
                    pendingKey = null;
                }
                else if (!quoted && token == "}")
                {
                    pendingKey = null;
                    if (stack.Count > 1) stack.Pop();
                }
                else if (!quoted && token.StartsWith("[", StringComparison.Ordinal))
                {
                    // a condition such as [$WIN32] after a value: ignored
                }
                else if (pendingKey == null)
                {
                    pendingKey = token;
                }
                else
                {
                    stack.Peek().Add(new VdfNode(pendingKey, token));
                    pendingKey = null;
                }
            }
            return root;
        }

        public static VdfNode ReadTextFile(string path)
        {
            try { return File.Exists(path) ? ParseText(File.ReadAllText(path, Encoding.UTF8)) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string NextToken(string s, ref int i, out bool quoted)
        {
            quoted = false;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    continue;
                }
                break;
            }
            if (i >= s.Length) return null;

            char first = s[i];
            if (first == '{' || first == '}')
            {
                i++;
                return first.ToString();
            }
            var sb = new StringBuilder();
            if (first == '"')
            {
                quoted = true;
                i++;
                while (i < s.Length && s[i] != '"')
                {
                    char c = s[i];
                    if (c == '\\' && i + 1 < s.Length)
                    {
                        char e = s[i + 1];
                        switch (e)
                        {
                            case 'n': sb.Append('\n'); break;
                            case 't': sb.Append('\t'); break;
                            case '\\': sb.Append('\\'); break;
                            case '"': sb.Append('"'); break;
                            default: sb.Append(c).Append(e); break;
                        }
                        i += 2;
                        continue;
                    }
                    sb.Append(c);
                    i++;
                }
                i++;   // the closing quote
                return sb.ToString();
            }
            if (first == '[')
            {
                while (i < s.Length && s[i] != ']') sb.Append(s[i++]);
                if (i < s.Length) sb.Append(s[i++]);
                return sb.ToString();
            }
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}' && s[i] != '"') sb.Append(s[i++]);
            return sb.ToString();
        }

        // ---- the binary form (shortcuts.vdf) ----

        private const byte TypeMap = 0x00, TypeString = 0x01, TypeInt32 = 0x02, TypeFloat = 0x03, TypeUInt64 = 0x07, TypeEnd = 0x08, TypeInt64 = 0x0A;

        /// <summary>Reads Steam's binary key-value form. Whole numbers become their decimal text (an int32 as Steam
        /// writes it, so a shortcut's appid can be negative). Stops quietly at anything it does not know.</summary>
        public static VdfNode ParseBinary(byte[] data)
        {
            var root = new VdfNode("");
            if (data == null || data.Length == 0) return root;
            int i = 0;
            try { ReadMap(data, ref i, root); }
            catch (IndexOutOfRangeException) { /* a cut-off file: what was read stays */ }
            catch (ArgumentException) { }
            return root;
        }

        public static VdfNode ReadBinaryFile(string path)
        {
            try { return File.Exists(path) ? ParseBinary(File.ReadAllBytes(path)) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static void ReadMap(byte[] d, ref int i, VdfNode into)
        {
            while (i < d.Length)
            {
                byte type = d[i++];
                if (type == TypeEnd) return;
                string key = ReadCString(d, ref i);
                switch (type)
                {
                    case TypeMap:
                        var child = new VdfNode(key);
                        into.Add(child);
                        ReadMap(d, ref i, child);
                        break;
                    case TypeString:
                        into.Add(new VdfNode(key, ReadCString(d, ref i)));
                        break;
                    case TypeInt32:
                        into.Add(new VdfNode(key, BitConverter.ToInt32(d, i).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        i += 4;
                        break;
                    case TypeFloat:
                        into.Add(new VdfNode(key, BitConverter.ToSingle(d, i).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        i += 4;
                        break;
                    case TypeUInt64:
                        into.Add(new VdfNode(key, BitConverter.ToUInt64(d, i).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        i += 8;
                        break;
                    case TypeInt64:
                        into.Add(new VdfNode(key, BitConverter.ToInt64(d, i).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        i += 8;
                        break;
                    default:
                        i = d.Length;   // unknown type: stop
                        return;
                }
            }
        }

        private static string ReadCString(byte[] d, ref int i)
        {
            int start = i;
            while (d[i] != 0) i++;
            string s = Encoding.UTF8.GetString(d, start, i - start);
            i++;
            return s;
        }
    }
}
