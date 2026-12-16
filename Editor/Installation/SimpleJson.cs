using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Minimal JSON reader and writer for merging <c>.claude/settings.json</c> without a third-party dependency.
    /// Objects keep their key order (<see cref="JsonObject"/>), arrays are <see cref="List{T}"/> of values,
    /// numbers keep their source text (<see cref="JsonNumber"/>), and strings, booleans and null map to
    /// <see cref="string"/>, <see cref="bool"/> and <c>null</c>. <see cref="Serialize"/> writes the same text as
    /// Python's <c>json.dumps(value, indent=2, ensure_ascii=False)</c> plus a trailing newline, so the C# and
    /// shell installers produce identical files.
    /// </summary>
    public static class SimpleJson
    {
        #region Executes
        /// <summary>Parses <paramref name="text"/>; throws <see cref="FormatException"/> when it is not valid JSON.</summary>
        public static object Parse(string text)
        {
            Reader reader = new Reader(text ?? string.Empty);
            reader.SkipWhitespace();
            object value = reader.ReadValue();
            reader.SkipWhitespace();

            if (!reader.AtEnd)
                throw reader.Error("unexpected text after the JSON value");

            return value;
        }

        /// <summary>Writes <paramref name="value"/> with two-space indentation and a trailing newline.</summary>
        public static string Serialize(object value)
        {
            StringBuilder builder = new StringBuilder();
            Write(builder, value, 0);

            return builder.Append('\n').ToString();
        }
        #endregion

        #region Utilities
        private static void Write(StringBuilder builder, object value, int depth)
        {
            switch (value)
            {
                case null:
                    builder.Append("null");
                    break;
                case bool flag:
                    builder.Append(flag ? "true" : "false");
                    break;
                case string text:
                    WriteString(builder, text);
                    break;
                case JsonNumber number:
                    builder.Append(number.Text);
                    break;
                case int integer:
                    builder.Append(integer.ToString(CultureInfo.InvariantCulture));
                    break;
                case JsonObject obj:
                    if (obj.Count == 0)
                    {
                        builder.Append("{}");
                        break;
                    }

                    builder.Append('{');

                    for (int index = 0; index < obj.Count; index++)
                    {
                        builder.Append(index == 0 ? "\n" : ",\n").Append(' ', (depth + 1) * 2);
                        WriteString(builder, obj.Entries[index].Key);
                        builder.Append(": ");
                        Write(builder, obj.Entries[index].Value, depth + 1);
                    }

                    builder.Append('\n').Append(' ', depth * 2).Append('}');
                    break;
                case List<object> list:
                    if (list.Count == 0)
                    {
                        builder.Append("[]");
                        break;
                    }

                    builder.Append('[');

                    for (int index = 0; index < list.Count; index++)
                    {
                        builder.Append(index == 0 ? "\n" : ",\n").Append(' ', (depth + 1) * 2);
                        Write(builder, list[index], depth + 1);
                    }

                    builder.Append('\n').Append(' ', depth * 2).Append(']');
                    break;
                default:
                    throw new ArgumentException($"Unsupported JSON value type: {value.GetType().Name}");
            }
        }

        private static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');

            foreach (char character in text)
            {
                switch (character)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    default:
                        if (character < 0x20)
                            builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(character);
                        break;
                }
            }

            builder.Append('"');
        }
        #endregion

        #region Reader
        private sealed class Reader
        {
            private readonly string _text;
            private int _position;

            public Reader(string text) => _text = text;

            public bool AtEnd => _position >= _text.Length;

            public FormatException Error(string message) =>
                new FormatException($"Invalid JSON at character {_position}: {message}");

            public void SkipWhitespace()
            {
                while (!AtEnd && (_text[_position] == ' ' || _text[_position] == '\t' ||
                                  _text[_position] == '\n' || _text[_position] == '\r' ||
                                  _text[_position] == '﻿'))
                    _position++;
            }

            public object ReadValue()
            {
                if (AtEnd)
                    throw Error("unexpected end");

                char current = _text[_position];

                switch (current)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (current == '-' || (current >= '0' && current <= '9'))
                            return ReadNumber();

                        throw Error($"unexpected character '{current}'");
                }
            }

            private JsonObject ReadObject()
            {
                JsonObject obj = new JsonObject();
                _position++;
                SkipWhitespace();

                if (Peek('}'))
                {
                    _position++;
                    return obj;
                }

                while (true)
                {
                    SkipWhitespace();

                    if (!Peek('"'))
                        throw Error("expected a property name");

                    string key = ReadString();
                    SkipWhitespace();
                    Consume(':');
                    SkipWhitespace();
                    obj.Set(key, ReadValue());
                    SkipWhitespace();

                    if (Peek(','))
                    {
                        _position++;
                        continue;
                    }

                    Consume('}');
                    return obj;
                }
            }

            private List<object> ReadArray()
            {
                List<object> list = new List<object>();
                _position++;
                SkipWhitespace();

                if (Peek(']'))
                {
                    _position++;
                    return list;
                }

                while (true)
                {
                    SkipWhitespace();
                    list.Add(ReadValue());
                    SkipWhitespace();

                    if (Peek(','))
                    {
                        _position++;
                        continue;
                    }

                    Consume(']');
                    return list;
                }
            }

            private string ReadString()
            {
                Consume('"');
                StringBuilder builder = new StringBuilder();

                while (true)
                {
                    if (AtEnd)
                        throw Error("unterminated string");

                    char current = _text[_position++];

                    if (current == '"')
                        return builder.ToString();

                    if (current < 0x20)
                        throw Error("control character in string");

                    if (current != '\\')
                    {
                        builder.Append(current);
                        continue;
                    }

                    if (AtEnd)
                        throw Error("unterminated escape");

                    char escape = _text[_position++];

                    switch (escape)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u':
                            if (_position + 4 > _text.Length ||
                                !int.TryParse(_text.Substring(_position, 4), NumberStyles.HexNumber,
                                    CultureInfo.InvariantCulture, out int code))
                                throw Error("invalid unicode escape");

                            builder.Append((char)code);
                            _position += 4;
                            break;
                        default:
                            throw Error($"invalid escape '\\{escape}'");
                    }
                }
            }

            private JsonNumber ReadNumber()
            {
                int start = _position;

                if (Peek('-'))
                    _position++;

                ReadDigits();

                if (Peek('.'))
                {
                    _position++;
                    ReadDigits();
                }

                if (Peek('e') || Peek('E'))
                {
                    _position++;

                    if (Peek('+') || Peek('-'))
                        _position++;

                    ReadDigits();
                }

                return new JsonNumber(_text.Substring(start, _position - start));
            }

            private void ReadDigits()
            {
                int start = _position;

                while (!AtEnd && _text[_position] >= '0' && _text[_position] <= '9')
                    _position++;

                if (_position == start)
                    throw Error("expected a digit");
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_text, _position, word, 0, word.Length) != 0)
                    throw Error($"expected '{word}'");

                _position += word.Length;
            }

            private bool Peek(char character) => !AtEnd && _text[_position] == character;

            private void Consume(char character)
            {
                if (!Peek(character))
                    throw Error($"expected '{character}'");

                _position++;
            }
        }
        #endregion
    }

    /// <summary>
    /// A JSON object that keeps its keys in insertion order.
    /// </summary>
    public sealed class JsonObject
    {
        #region ReadonlyFields
        private readonly List<KeyValuePair<string, object>> _entries = new List<KeyValuePair<string, object>>();
        #endregion

        #region Getters
        /// <summary>Properties in order.</summary>
        public IReadOnlyList<KeyValuePair<string, object>> Entries => _entries;
        /// <summary>Number of properties.</summary>
        public int Count => _entries.Count;
        #endregion

        #region Executes
        /// <summary>True when <paramref name="key"/> exists; <paramref name="value"/> is its value.</summary>
        public bool TryGet(string key, out object value)
        {
            int index = IndexOf(key);
            value = index >= 0 ? _entries[index].Value : null;

            return index >= 0;
        }

        /// <summary>Replaces the value of <paramref name="key"/> in place, or appends it.</summary>
        public void Set(string key, object value)
        {
            int index = IndexOf(key);

            if (index >= 0)
                _entries[index] = new KeyValuePair<string, object>(key, value);
            else
                _entries.Add(new KeyValuePair<string, object>(key, value));
        }

        /// <summary>Removes <paramref name="key"/>; false when it did not exist.</summary>
        public bool Remove(string key)
        {
            int index = IndexOf(key);

            if (index < 0)
                return false;

            _entries.RemoveAt(index);

            return true;
        }
        #endregion

        #region Utilities
        private int IndexOf(string key) => _entries.FindIndex(entry => string.Equals(entry.Key, key, StringComparison.Ordinal));
        #endregion
    }

    /// <summary>
    /// A JSON number kept as its source text, so merging never changes how a number is written.
    /// </summary>
    public readonly struct JsonNumber
    {
        #region ReadonlyFields
        private readonly string _text;
        #endregion

        #region Getters
        /// <summary>The number as written in the source.</summary>
        public string Text => _text;
        #endregion

        #region Constructor
        public JsonNumber(string text) => _text = text;
        #endregion
    }
}
