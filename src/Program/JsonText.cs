// ============================================================================
//  JsonText.cs  -  Reads JSON with comments and edits it in place
//
//  settings.json belongs to the user and contains comments, which a normal JSON library would
//  delete. This reader remembers where each value is, so that only single values are replaced
//  and everything else stays as it is, character by character.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerminalEffects
{
    /// <summary>A value and its position in the text.</summary>
    public class JsonNode
    {
        /// <summary>'{' object, '[' array, '"' string, 'v' other.</summary>
        public char Kind;
        /// <summary>Position in the text. End is the first character after the value.</summary>
        public int Start, End;
        /// <summary>The decoded string (Kind '"') or the literal as it is written (Kind 'v').</summary>
        public string Text;
        /// <summary>Members of an object.</summary>
        public List<JsonMember> Members = new List<JsonMember>();
        /// <summary>Values of an array.</summary>
        public List<JsonNode> Items = new List<JsonNode>();

        /// <summary>The member with a name, or null.</summary>
        public JsonMember Find(string name)
        {
            return Members.Find(m => m.Name == name);
        }

        /// <summary>The value of a member, or null.</summary>
        public JsonNode Get(string name)
        {
            JsonMember m = Find(name);
            return m == null ? null : m.Value;
        }

        /// <summary>The text of a member, or null if it is missing or not a string.</summary>
        public string GetString(string name)
        {
            JsonNode n = Get(name);
            return n != null && n.Kind == '"' ? n.Text : null;
        }
    }

    /// <summary>A name with its value in an object.</summary>
    public class JsonMember
    {
        /// <summary>The name without quotation marks.</summary>
        public string Name;
        /// <summary>Position of the name in the text.</summary>
        public int Start;
        /// <summary>The value.</summary>
        public JsonNode Value;
    }

    /// <summary>The reader, and functions that change the text.</summary>
    public class JsonText
    {
        /// <summary>The text.</summary>
        private readonly string s;
        /// <summary>Position of the reader.</summary>
        private int i;

        /// <summary>Use Parse().</summary>
        private JsonText(string text) { s = text; }

        /// <summary>Reads a text. Throws a FormatException if it is not valid.</summary>
        public static JsonNode Parse(string text)
        {
            var p = new JsonText(text);
            p.Skip();
            JsonNode root = p.Value();
            p.Skip();
            if (p.i != text.Length) throw p.Error("unexpected text after the end");
            return root;
        }

        /// <summary>Creates the exception for an error at the current position.</summary>
        private FormatException Error(string what)
        {
            return new FormatException("JSON: " + what + " (position " + i + ")");
        }

        /// <summary>Skips blanks, line breaks, comments and a byte order mark.</summary>
        private void Skip()
        {
            while (i < s.Length)
            {
                if (char.IsWhiteSpace(s[i]) || s[i] == '﻿') i++;
                else if (At("//")) { while (i < s.Length && s[i] != '\n') i++; }
                else if (At("/*"))
                {
                    int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (e < 0) throw Error("comment is not closed");
                    i = e + 2;
                }
                else break;
            }
        }

        /// <summary>True if a text is at the current position.</summary>
        private bool At(string t)
        {
            return string.CompareOrdinal(s, i, t, 0, t.Length) == 0;
        }

        /// <summary>Reads a value of any kind.</summary>
        private JsonNode Value()
        {
            if (i >= s.Length) throw Error("unexpected end");
            var n = new JsonNode { Start = i, Kind = s[i] };
            if (s[i] == '{')
            {
                i++;
                for (Skip(); !Close('}'); Skip())
                {
                    var m = new JsonMember { Start = i };
                    m.Name = String();
                    Skip();
                    if (i >= s.Length || s[i] != ':') throw Error("':' expected");
                    i++;
                    Skip();
                    m.Value = Value();
                    n.Members.Add(m);
                    Separator('}');
                }
            }
            else if (s[i] == '[')
            {
                i++;
                for (Skip(); !Close(']'); Skip())
                {
                    n.Items.Add(Value());
                    Separator(']');
                }
            }
            else if (s[i] == '"')
            {
                n.Text = String();
            }
            else
            {
                n.Kind = 'v';
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || "+-.".IndexOf(s[i]) >= 0)) i++;
                if (i == n.Start) throw Error("value expected");
                n.Text = s.Substring(n.Start, i - n.Start);
            }
            n.End = i;
            return n;
        }

        /// <summary>Reads the closing bracket if it is there.</summary>
        private bool Close(char c)
        {
            if (i >= s.Length) throw Error("'" + c + "' expected");
            if (s[i] != c) return false;
            i++;
            return true;
        }

        /// <summary>Reads the comma between two values. One after the last value is allowed, too.</summary>
        private void Separator(char close)
        {
            Skip();
            if (i < s.Length && s[i] == ',') i++;
            else if (i >= s.Length || s[i] != close) throw Error("',' expected");
        }

        /// <summary>Reads a string and resolves its escape sequences.</summary>
        private string String()
        {
            if (i >= s.Length || s[i] != '"') throw Error("string expected");
            var b = new StringBuilder();
            for (i++; i < s.Length && s[i] != '"'; i++)
            {
                if (s[i] != '\\') { b.Append(s[i]); continue; }
                if (++i >= s.Length) break;
                switch (s[i])
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        if (i + 4 >= s.Length) throw Error("bad escape");
                        b.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: b.Append(s[i]); break;
                }
            }
            if (i >= s.Length) throw Error("string is not closed");
            i++;
            return b.ToString();
        }

        // --- Editing: each method returns the new text; parse again before the next edit ---------

        /// <summary>A text as a JSON string.</summary>
        public static string Quote(string value)
        {
            var b = new StringBuilder("\"");
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        /// <summary>The line break that a text uses.</summary>
        public static string NewLine(string text)
        {
            return text.Contains("\r\n") ? "\r\n" : "\n";
        }

        /// <summary>The blanks at the beginning of the line at a position.</summary>
        private static string LineIndent(string text, int pos)
        {
            int a = text.LastIndexOf('\n', Math.Max(pos - 1, 0)) + 1, b = a;
            while (b < text.Length && (text[b] == ' ' || text[b] == '\t')) b++;
            return text.Substring(a, b - a);
        }

        /// <summary>Replaces a member's value, or adds the member at the start of the object.</summary>
        public static string SetMember(string text, JsonNode obj, string name, string json)
        {
            JsonNode old = obj.Get(name);
            if (old != null) return text.Substring(0, old.Start) + json + text.Substring(old.End);
            return Insert(text, obj.Start, obj.Members.Count > 0 ? obj.Members[0].Start : -1, Quote(name) + ": " + json);
        }

        /// <summary>Adds a value at the end of an array.</summary>
        public static string AddItem(string text, JsonNode array, string json)
        {
            if (array.Items.Count == 0) return Insert(text, array.Start, -1, json);
            JsonNode last = array.Items[array.Items.Count - 1];
            return text.Insert(last.End, "," + NewLine(text) + LineIndent(text, last.Start) + json);
        }

        /// <summary>
        /// Inserts a member or value at the start of an object or array. first is the position of the first one,
        /// or -1.
        /// </summary>
        private static string Insert(string text, int open, int first, string what)
        {
            if (first >= 0)
            {
                int a = first;
                while (a > 0 && char.IsWhiteSpace(text[a - 1])) a--;
                string gap = a < first ? text.Substring(a, first - a) : " ";
                return text.Insert(first, what + "," + gap);
            }
            string nl = NewLine(text), indent = LineIndent(text, open);
            return text.Insert(open + 1, nl + indent + "    " + what + nl + indent);
        }

        /// <summary>Removes a member of an object.</summary>
        public static string RemoveMember(string text, JsonNode obj, string name)
        {
            int k = obj.Members.FindIndex(m => m.Name == name);
            if (k < 0) return text;
            return Remove(text, k, obj.Members.ConvertAll(m => new[] { m.Start, m.Value.End }));
        }

        /// <summary>Removes a value of an array.</summary>
        public static string RemoveItem(string text, JsonNode array, JsonNode item)
        {
            int k = array.Items.IndexOf(item);
            if (k < 0) return text;
            return Remove(text, k, array.Items.ConvertAll(n => new[] { n.Start, n.End }));
        }

        /// <summary>
        /// Removes number k of several values with the comma that belongs to it. spans contains start and end of
        /// each.
        /// </summary>
        private static string Remove(string text, int k, List<int[]> spans)
        {
            int a = spans[k][0], b = spans[k][1];
            if (k + 1 < spans.Count) b = spans[k + 1][0];
            else if (k > 0) a = spans[k - 1][1];
            else
            {
                int c = b;
                while (c < text.Length && char.IsWhiteSpace(text[c])) c++;
                if (c < text.Length && text[c] == ',') b = c + 1;
                // Nothing left: also remove the line breaks, so that {} stays {}
                int open = a, close = b;
                while (open > 0 && char.IsWhiteSpace(text[open - 1])) open--;
                while (close < text.Length && char.IsWhiteSpace(text[close])) close++;
                if (open > 0 && close < text.Length && (text[open - 1] == '{' || text[open - 1] == '[') && (text[close] == '}' || text[close] == ']')) { a = open; b = close; }
            }
            return text.Remove(a, b - a);
        }
    }
}
