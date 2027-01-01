using System;
using System.Security.Cryptography;
using System.Text;

namespace ZapFlow.Domain;

/// <summary>小文字の16進文字列。Nostr の ID や公開鍵はこの形だけが正しい（NIP-01）。</summary>
public static class Hex
{
    public static string Format(ReadOnlySpan<byte> bytes)
    {
        const string Digits = "0123456789abcdef";
        var text = new char[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++) (text[i * 2], text[i * 2 + 1]) = (Digits[bytes[i] >> 4], Digits[bytes[i] & 15]);
        return new(text);
    }

    /// <summary>大文字や、長さが違うものは null。</summary>
    public static byte[]? Parse(string? text, int length = 32)
    {
        if (text is null || text.Length != length * 2) return null;
        var bytes = new byte[length];
        for (var i = 0; i < text.Length; i++)
        {
            var digit = text[i] switch { >= '0' and <= '9' => text[i] - '0', >= 'a' and <= 'f' => text[i] - 'a' + 10, _ => -1 };
            if (digit < 0) return null;
            bytes[i / 2] = (byte)(bytes[i / 2] << 4 | digit);
        }
        return bytes;
    }
}

public static class Sha256
{
    public static byte[] Hash(byte[] data) { using var sha = SHA256.Create(); return sha.ComputeHash(data); }
    public static byte[] Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));
}
