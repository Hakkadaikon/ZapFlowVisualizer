using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ZapFlow.Domain;

/// <summary>インボイスとして読めない理由。</summary>
public enum Bolt11Error { None, Malformed, Checksum, Prefix, Amount, TooShort }

/// <summary>読めたが、BOLT11 に反する所。</summary>
public enum Bolt11Problem
{
    /// <summary>p が1つではない。</summary>
    PaymentHashCount,
    /// <summary>s が1つではない。</summary>
    PaymentSecretCount,
    /// <summary>d と h のどちらか一方、になっていない。</summary>
    DescriptionCount,
    /// <summary>p、h、s、n の長さが違う。</summary>
    FieldLength,
    /// <summary>d が UTF-8 として読めない。</summary>
    DescriptionEncoding,
    /// <summary>このツールが知らない、必須の機能。新しい仕様の可能性もある。</summary>
    UnknownRequiredFeature,
}

/// <summary>経路ヒントの1区間。</summary>
public sealed record RouteHintHop(string Pubkey, string ShortChannelId, uint FeeBaseMsat, uint FeeProportionalMillionths, int CltvExpiryDelta);

/// <summary>BOLT11 インボイスを読み解いたもの。署名はここでは確かめない。</summary>
public sealed class Bolt11Invoice
{
    const int SignatureWords = 104, TimestampWords = 7;
    /// <summary>BOLT9 で、インボイスに書いてよいと決まっている必須の機能（偶数のビット）。</summary>
    static readonly HashSet<int> KnownRequiredFeatures = new() { 8, 14, 16, 24, 36, 48 };

    /// <summary>通貨の接頭辞。bc が本番、tb、tbs、bcrt が試験用。</summary>
    public string Currency { get; private set; } = "";
    /// <summary>書かれていなければ null（金額を問わない）。</summary>
    public long? AmountMsat { get; private set; }
    public long Timestamp { get; private set; }
    public long ExpirySeconds { get; private set; } = 3600;
    public string? PaymentHash { get; private set; }
    public string? Description { get; private set; }
    public string? DescriptionHash { get; private set; }
    /// <summary>n に書かれた、支払い先のノードの公開鍵。無ければ署名から求める。</summary>
    public string? DeclaredPayee { get; private set; }
    public IReadOnlyList<IReadOnlyList<RouteHintHop>> RouteHints { get; private set; } = Array.Empty<IReadOnlyList<RouteHintHop>>();
    public IReadOnlyList<Bolt11Problem> Problems { get; private set; } = Array.Empty<Bolt11Problem>();
    /// <summary>署名の対象の SHA-256。</summary>
    public byte[] SigningHash { get; private set; } = Array.Empty<byte>();
    /// <summary>署名（64バイト）と、公開鍵を求めるための番号（1バイト）。</summary>
    public byte[] Signature { get; private set; } = Array.Empty<byte>();

    public long ExpiresAt => Timestamp + ExpirySeconds;

    public static Bolt11Error TryParse(string? text, out Bolt11Invoice? invoice)
    {
        invoice = null;
        switch (Bech32.TryDecode(text?.Trim(), out var prefix, out var words))
        {
            case Bech32.Error.Malformed: return Bolt11Error.Malformed;
            case Bech32.Error.Checksum: return Bolt11Error.Checksum;
        }
        var result = new Bolt11Invoice();
        if (result.ReadPrefix(prefix) is var error and not Bolt11Error.None) return error;
        if (words.Length < TimestampWords + SignatureWords) return Bolt11Error.TooShort;

        var signed = words.AsSpan(0, words.Length - SignatureWords);
        result.Signature = Bech32.ToPaddedBytes(words.AsSpan(signed.Length)); // 520ビットなので余りは出ない
        result.SigningHash = Sha256.Hash(Encoding.UTF8.GetBytes(prefix).Concat(Bech32.ToPaddedBytes(signed)).ToArray());
        result.Timestamp = ReadNumber(signed[..TimestampWords]);
        if (!result.ReadFields(signed[TimestampWords..])) return Bolt11Error.Malformed;
        invoice = result;
        return Bolt11Error.None;
    }

    Bolt11Error ReadPrefix(string prefix)
    {
        if (!prefix.StartsWith("ln")) return Bolt11Error.Prefix;
        var digits = prefix.IndexOfAny("0123456789".ToCharArray());
        Currency = prefix[2..(digits < 0 ? prefix.Length : digits)];
        if (Currency is not ("bc" or "tb" or "tbs" or "bcrt")) return Bolt11Error.Prefix;
        if (digits < 0) return Bolt11Error.None;

        var amount = prefix[digits..];
        // 1 BTC = 1000億 msat。p は msat の10分の1なので、末尾が0でなければ表せない
        var (msat, divisor) = amount[^1] switch { 'm' => (100_000_000L, 1), 'u' => (100_000L, 1), 'n' => (100L, 1), 'p' => (1L, 10), >= '0' and <= '9' => (100_000_000_000L, 1), _ => (0L, 1) };
        if (msat == 0) return Bolt11Error.Amount;
        if (!char.IsDigit(amount[^1])) amount = amount[..^1];
        if (amount.Length is 0 or > 18 || amount[0] == '0' || amount.Any(x => x is < '0' or > '9')) return Bolt11Error.Amount;
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) * msat;
        if (value % divisor != 0 || value / divisor > long.MaxValue) return Bolt11Error.Amount;
        AmountMsat = (long)(value / divisor);
        return Bolt11Error.None;
    }

    /// <summary>種類（5ビット）、長さ（10ビット）、値の並びを読む。途中で切れていれば false。</summary>
    bool ReadFields(ReadOnlySpan<byte> words)
    {
        List<Bolt11Problem> problems = new();
        List<IReadOnlyList<RouteHintHop>> hints = new();
        int hashes = 0, secrets = 0, descriptions = 0;
        while (words.Length > 0)
        {
            if (words.Length < 3) return false;
            var length = words[1] << 5 | words[2];
            if (words.Length < 3 + length) return false;
            var value = words.Slice(3, length);
            switch (words[0])
            {
                case 1: hashes++; PaymentHash ??= Fixed(value, 52); break;
                case 16: secrets++; Fixed(value, 52); break; // 値は使わないので持たない
                case 23: descriptions++; DescriptionHash ??= Fixed(value, 52); break;
                case 19: DeclaredPayee ??= Fixed(value, 53); break;
                case 13:
                    descriptions++;
                    try { Description ??= new UTF8Encoding(false, true).GetString(Truncated(value)); }
                    catch (ArgumentException) { problems.Add(Bolt11Problem.DescriptionEncoding); }
                    break;
                case 6: ExpirySeconds = ReadNumber(value); break;
                case 3: hints.Add(ReadRouteHint(Truncated(value))); break;
                case 5: if (HasUnknownRequiredFeature(value)) problems.Add(Bolt11Problem.UnknownRequiredFeature); break;
            }
            words = words[(3 + length)..];
        }
        if (hashes != 1) problems.Add(Bolt11Problem.PaymentHashCount);
        if (secrets != 1) problems.Add(Bolt11Problem.PaymentSecretCount);
        if (descriptions != 1) problems.Add(Bolt11Problem.DescriptionCount);
        RouteHints = hints;
        Problems = problems;
        return true;

        string? Fixed(ReadOnlySpan<byte> value, int length)
        {
            if (value.Length == length) return Hex.Format(Truncated(value));
            problems.Add(Bolt11Problem.FieldLength);
            return null;
        }
    }

    static byte[] Truncated(ReadOnlySpan<byte> words) => Bech32.ToPaddedBytes(words)[..(words.Length * 5 / 8)];

    /// <summary>大きすぎる値は、扱える上限に丸める。</summary>
    static long ReadNumber(ReadOnlySpan<byte> words)
    {
        const long Max = 1L << 50;
        var value = 0L;
        foreach (var word in words) value = Math.Min(value << 5 | word, Max);
        return value;
    }

    static IReadOnlyList<RouteHintHop> ReadRouteHint(byte[] bytes)
    {
        const int Size = 51;
        List<RouteHintHop> hops = new();
        for (var at = 0; at + Size <= bytes.Length; at += Size)
        {
            var hop = bytes.AsSpan(at, Size);
            hops.Add(new(Hex.Format(hop[..33]), $"{Number(hop[33..36])}x{Number(hop[36..39])}x{Number(hop[39..41])}", Number(hop[41..45]), Number(hop[45..49]), (int)Number(hop[49..51])));
        }
        return hops;

        static uint Number(ReadOnlySpan<byte> value)
        {
            var number = 0u;
            foreach (var part in value) number = number << 8 | part;
            return number;
        }
    }

    static bool HasUnknownRequiredFeature(ReadOnlySpan<byte> words)
    {
        for (var bit = 0; bit < words.Length * 5; bit += 2)
            if ((words[words.Length - 1 - bit / 5] >> bit % 5 & 1) != 0 && !KnownRequiredFeatures.Contains(bit)) return true;
        return false;
    }
}
