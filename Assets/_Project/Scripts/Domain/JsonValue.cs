using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ZapFlow.Domain;

/// <summary>JSON の値。届いた文字列は他人が自由に書けるので、崩れていても例外を出さずに断る。</summary>
public sealed class JsonValue
{
    /// <summary>入れ子の深さの上限。深すぎる入力でスタックを使い切らないため。</summary>
    const int MaxDepth = 64;

    readonly object? value;
    JsonValue(object? value) => this.value = value;

    public string? AsString => value as string;
    public bool? AsBool => value as bool?;
    /// <summary>整数で書かれた数だけを返す。1.0 や 1e3 は null。</summary>
    public long? AsLong => value as long?;
    public IReadOnlyList<JsonValue> Items => value as List<JsonValue> ?? (IReadOnlyList<JsonValue>)Array.Empty<JsonValue>();
    public bool IsArray => value is List<JsonValue>;
    public bool IsObject => value is Dictionary<string, JsonValue>;
    public JsonValue? this[string name] => value is Dictionary<string, JsonValue> members && members.TryGetValue(name, out var member) ? member : null;

    public static bool TryParse(string? text, out JsonValue? json)
    {
        json = null;
        if (text is null) return false;
        var reader = new Reader(text);
        if (reader.Read(0) is not { } result || !reader.IsEnd()) return false;
        json = result;
        return true;
    }

    sealed class Reader
    {
        readonly string text;
        int at;
        public Reader(string text) => this.text = text;

        public bool IsEnd() { SkipSpace(); return at == text.Length; }

        void SkipSpace() { while (at < text.Length && text[at] is ' ' or '\t' or '\r' or '\n') at++; }

        bool Take(char expected)
        {
            SkipSpace();
            if (at >= text.Length || text[at] != expected) return false;
            at++;
            return true;
        }

        /// <summary>読めなければ null。</summary>
        public JsonValue? Read(int depth)
        {
            SkipSpace();
            if (at >= text.Length || depth > MaxDepth) return null;
            switch (text[at])
            {
                case '{': return ReadObject(depth);
                case '[': return ReadArray(depth);
                case '"': return ReadString() is { } s ? new(s) : null;
                case 't': return Word("true", true);
                case 'f': return Word("false", false);
                case 'n': return Word("null", null);
                default: return ReadNumber();
            }
        }

        JsonValue? Word(string word, object? result)
        {
            if (string.CompareOrdinal(text, at, word, 0, word.Length) != 0) return null;
            at += word.Length;
            return new(result);
        }

        JsonValue? ReadArray(int depth)
        {
            at++;
            List<JsonValue> items = new();
            if (Take(']')) return new(items);
            do
            {
                if (Read(depth + 1) is not { } item) return null;
                items.Add(item);
            } while (Take(','));
            return Take(']') ? new(items) : null;
        }

        JsonValue? ReadObject(int depth)
        {
            at++;
            Dictionary<string, JsonValue> members = new();
            if (Take('}')) return new(members);
            do
            {
                SkipSpace();
                if (at >= text.Length || text[at] != '"' || ReadString() is not { } name || !Take(':') || Read(depth + 1) is not { } member) return null;
                members[name] = member;
            } while (Take(','));
            return Take('}') ? new(members) : null;
        }

        string? ReadString()
        {
            at++;
            var result = new StringBuilder();
            while (at < text.Length)
            {
                var c = text[at++];
                if (c == '"') return result.ToString();
                if (c < ' ') return null;
                if (c != '\\') { result.Append(c); continue; }
                if (at >= text.Length) return null;
                switch (text[at++])
                {
                    case '"': result.Append('"'); break;
                    case '\\': result.Append('\\'); break;
                    case '/': result.Append('/'); break;
                    case 'b': result.Append('\b'); break;
                    case 'f': result.Append('\f'); break;
                    case 'n': result.Append('\n'); break;
                    case 'r': result.Append('\r'); break;
                    case 't': result.Append('\t'); break;
                    case 'u':
                        if (at + 4 > text.Length || !text.AsSpan(at, 4).ToArray().All(Uri.IsHexDigit)) return null;
                        result.Append((char)ushort.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        at += 4;
                        break;
                    default: return null;
                }
            }
            return null;
        }

        JsonValue? ReadNumber()
        {
            var start = at;
            if (text[at] == '-') at++;
            var first = at;
            if (Digits() == 0 || (text[first] == '0' && at - first > 1)) return null;
            var end = at;
            if (at < text.Length && text[at] == '.') { at++; if (Digits() == 0) return null; }
            if (at < text.Length && text[at] is 'e' or 'E')
            {
                at++;
                if (at < text.Length && text[at] is '+' or '-') at++;
                if (Digits() == 0) return null;
            }
            // 整数でない数を使う所は無いので、値は持たない
            return new(at == end && long.TryParse(text[start..end], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : new object());
        }

        int Digits() { var start = at; while (at < text.Length && text[at] is >= '0' and <= '9') at++; return at - start; }
    }
}
