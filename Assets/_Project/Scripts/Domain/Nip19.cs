using System;
using System.Collections.Generic;
using System.Text;

namespace ZapFlow.Domain;

public enum Nip19Type { Npub, Note, Nprofile, Nevent, Naddr }

public enum Nip19Error
{
    None,
    Malformed,
    /// <summary>秘密鍵（nsec）が入力された。中身は読まない。</summary>
    PrivateKey,
}

/// <summary>NIP-19 の文字列を読み解いたもの。</summary>
/// <param name="Hex">公開鍵かイベント ID。Naddr では投稿者の公開鍵。</param>
/// <param name="Relays">リレーヒント。つないでよい URL だけを残してある。</param>
public sealed record Nip19(Nip19Type Type, string Hex, IReadOnlyList<Uri> Relays, string? Author = null, int? Kind = null, string? Identifier = null)
{
    /// <summary>NIP-19 が勧める長さの上限。</summary>
    const int MaxLength = 5000;

    /// <summary>置き換え可能なイベントの座標。Naddr のときだけ入る。</summary>
    public string? Coordinate => Type is Nip19Type.Naddr ? $"{Kind}:{Hex}:{Identifier}" : null;

    public static Nip19Error TryParse(string? text, out Nip19? entity)
    {
        entity = null;
        text = text?.Trim();
        // 途中で切れた nsec も鍵の一部なので、正しく読めるかどうかより先に断る
        if (text?.StartsWith("nsec1", StringComparison.OrdinalIgnoreCase) == true) return Nip19Error.PrivateKey;
        if (text is null || text.Length > MaxLength || Bech32.TryDecode(text, out var prefix, out var words) is not Bech32.Error.None) return Nip19Error.Malformed;
        if (Bech32.ToBytes(words) is not { } bytes) return Nip19Error.Malformed;
        entity = prefix switch
        {
            "npub" when bytes.Length == 32 => new(Nip19Type.Npub, Domain.Hex.Format(bytes), Array.Empty<Uri>()),
            "note" when bytes.Length == 32 => new(Nip19Type.Note, Domain.Hex.Format(bytes), Array.Empty<Uri>()),
            "nprofile" => ReadTlv(Nip19Type.Nprofile, bytes),
            "nevent" => ReadTlv(Nip19Type.Nevent, bytes),
            "naddr" => ReadTlv(Nip19Type.Naddr, bytes),
            _ => null,
        };
        return entity is null ? Nip19Error.Malformed : Nip19Error.None;
    }

    /// <summary>種類、長さ、値の並びを読む。知らない種類は読み飛ばす。</summary>
    static Nip19? ReadTlv(Nip19Type type, byte[] bytes)
    {
        byte[]? special = null;
        string? author = null;
        int? kind = null;
        List<Uri> relays = new();
        for (var at = 0; at < bytes.Length;)
        {
            if (at + 2 > bytes.Length || at + 2 + bytes[at + 1] > bytes.Length) return null;
            var value = bytes[(at + 2)..(at + 2 + bytes[at + 1])];
            switch (bytes[at])
            {
                case 0: special ??= value; break;
                case 1: if (RelayUrl.TryParse(Encoding.ASCII.GetString(value), out var url)) relays.Add(url!); break;
                case 2: if (value.Length != 32) return null; author ??= Domain.Hex.Format(value); break;
                case 3:
                    if (value.Length != 4 || value[0] != 0 || value[1] != 0) return null; // kind は 65535 まで
                    kind ??= value[2] << 8 | value[3];
                    break;
            }
            at += 2 + value.Length;
        }
        if (special is null) return null;
        if (type is Nip19Type.Naddr) return author is null || kind is null ? null : new(type, author, relays, author, kind, Encoding.UTF8.GetString(special));
        return special.Length == 32 ? new(type, Domain.Hex.Format(special), relays, author, kind) : null;
    }
}
