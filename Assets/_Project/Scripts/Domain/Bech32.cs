using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ZapFlow.Domain;

/// <summary>Bech32（BIP-173）。Nostr も Lightning も、もとの長さの上限（90字）は使わない。</summary>
public static class Bech32
{
    const string Alphabet = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";
    const int ChecksumLength = 6;

    public enum Error { None, Malformed, Checksum }

    /// <summary>接頭辞と、5ビットずつの値（チェックサムは除く）に分ける。大文字だけなら受け付け、混ざっていれば断る。</summary>
    public static Error TryDecode(string? text, out string prefix, out byte[] data)
    {
        prefix = "";
        data = Array.Empty<byte>();
        if (text is null || text.Any(x => x is < '!' or > '~')) return Error.Malformed;
        if (text.Any(x => x is >= 'A' and <= 'Z') && text.Any(x => x is >= 'a' and <= 'z')) return Error.Malformed;
        text = text.ToLowerInvariant();
        var separator = text.LastIndexOf('1');
        if (separator < 1 || text.Length - separator - 1 < ChecksumLength) return Error.Malformed;
        var values = new byte[text.Length - separator - 1];
        for (var i = 0; i < values.Length; i++)
        {
            var value = Alphabet.IndexOf(text[separator + 1 + i]);
            if (value < 0) return Error.Malformed;
            values[i] = (byte)value;
        }
        if (Checksum(text[..separator], values) != 1) return Error.Checksum;
        prefix = text[..separator];
        data = values[..^ChecksumLength];
        return Error.None;
    }

    public static string Encode(string prefix, IReadOnlyList<byte> data)
    {
        var check = Checksum(prefix, data.Concat(new byte[ChecksumLength])) ^ 1;
        var tail = Enumerable.Range(0, ChecksumLength).Select(i => (byte)(check >> 5 * (ChecksumLength - 1 - i) & 31));
        return prefix + "1" + string.Concat(data.Concat(tail).Select(x => Alphabet[x]));
    }

    public static string EncodeBytes(string prefix, byte[] bytes) => Encode(prefix, ToWords(bytes));

    /// <summary>8ビットの列を、5ビットの列にする。余りは0で埋める。</summary>
    public static byte[] ToWords(byte[] bytes) => Regroup(bytes, 8, 5, true)!;

    /// <summary>5ビットの列を、8ビットの列にする。余りが5ビット以上か、0でなければ null。</summary>
    public static byte[]? ToBytes(ReadOnlySpan<byte> words) => Regroup(words, 5, 8, false);

    /// <summary>余りを0で埋めて8ビットの列にする。BOLT11 の署名の対象を作るときに使う。</summary>
    public static byte[] ToPaddedBytes(ReadOnlySpan<byte> words) => Regroup(words, 5, 8, true)!;

    static byte[]? Regroup(ReadOnlySpan<byte> source, int from, int to, bool pad)
    {
        List<byte> result = new(source.Length * from / to + 1);
        int buffer = 0, bits = 0;
        foreach (var value in source)
        {
            buffer = (buffer << from | value) & 0xFFF;
            bits += from;
            while (bits >= to) { bits -= to; result.Add((byte)(buffer >> bits & (1 << to) - 1)); }
        }
        var rest = buffer & (1 << bits) - 1;
        if (pad) { if (bits > 0) result.Add((byte)(rest << to - bits)); }
        else if (bits >= from || rest != 0) return null;
        return result.ToArray();
    }

    static uint Checksum(string prefix, IEnumerable<byte> data)
    {
        var sum = 1u;
        foreach (var value in prefix.Select(x => (byte)(x >> 5)).Append((byte)0).Concat(prefix.Select(x => (byte)(x & 31))).Concat(data))
        {
            var top = sum >> 25;
            sum = (sum & 0x1FFFFFF) << 5 ^ value;
            if ((top & 1) != 0) sum ^= 0x3B6A57B2;
            if ((top & 2) != 0) sum ^= 0x26508E6D;
            if ((top & 4) != 0) sum ^= 0x1EA119FA;
            if ((top & 8) != 0) sum ^= 0x3D4233DD;
            if ((top & 16) != 0) sum ^= 0x2A1462B3;
        }
        return sum;
    }
}
