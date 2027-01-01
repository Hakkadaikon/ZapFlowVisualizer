using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ZapFlow.Domain;

/// <summary>署名付きのイベント（NIP-01）。形だけを確かめてあり、ID と署名が正しいとは限らない。</summary>
public sealed record NostrEvent(string Id, string Pubkey, long CreatedAt, int Kind, IReadOnlyList<IReadOnlyList<string>> Tags, string Content, string Sig)
{
    public static bool TryParse(string? text, out NostrEvent? result)
    {
        result = null;
        return JsonValue.TryParse(text, out var json) && TryRead(json!, out result);
    }

    public static bool TryRead(JsonValue json, out NostrEvent? result)
    {
        result = null;
        if (json["id"]?.AsString is not { } id || Hex.Parse(id) is null
            || json["pubkey"]?.AsString is not { } pubkey || Hex.Parse(pubkey) is null
            || json["sig"]?.AsString is not { } sig || Hex.Parse(sig, 64) is null
            || json["created_at"]?.AsLong is not (>= 0 and { } createdAt)
            || json["kind"]?.AsLong is not (>= 0 and <= 65535 and { } kind)
            || json["content"]?.AsString is not { } content
            || json["tags"] is not { IsArray: true } tags || tags.Items.Any(x => !x.IsArray || x.Items.Any(y => y.AsString is null))) return false;
        result = new(id, pubkey, createdAt, (int)kind, tags.Items.Select(x => x.Items.Select(y => y.AsString!).ToArray()).ToArray(), content, sig);
        return true;
    }

    /// <summary>その名前のタグの、1つ目の値。値が書かれていないタグは空文字列にする。</summary>
    public IReadOnlyList<string> TagValues(string name) => Tags.Where(x => x.Count > 0 && x[0] == name).Select(x => x.Count > 1 ? x[1] : "").ToArray();

    public string ComputeId() => Hex.Format(Sha256.Hash(Serialize()));

    /// <summary>ID の計算のもとになる文字列（NIP-01）。空白を入れず、決まった7種類の文字だけを逃がす。</summary>
    public string Serialize()
        => $"[0,{Quote(Pubkey)},{CreatedAt.ToString(CultureInfo.InvariantCulture)},{Kind.ToString(CultureInfo.InvariantCulture)},[{string.Join(",", Tags.Select(x => $"[{string.Join(",", x.Select(Quote))}]"))}],{Quote(Content)}]";

    public static string Quote(string text)
    {
        var result = new StringBuilder(text.Length + 2).Append('"');
        foreach (var c in text)
            _ = c switch
            {
                '\n' => result.Append("\\n"),
                '"' => result.Append("\\\""),
                '\\' => result.Append("\\\\"),
                '\r' => result.Append("\\r"),
                '\t' => result.Append("\\t"),
                '\b' => result.Append("\\b"),
                '\f' => result.Append("\\f"),
                _ => result.Append(c),
            };
        return result.Append('"').ToString();
    }
}
