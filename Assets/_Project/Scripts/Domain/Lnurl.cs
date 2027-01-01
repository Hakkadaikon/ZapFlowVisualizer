using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ZapFlow.Domain;

/// <summary>LNURL の文字列と URL の変換（LUD-01、LUD-16）。</summary>
public static class Lnurl
{
    /// <summary>Lightning Address（name@domain）を、問い合わせの URL にする。つないでよい形でなければ null。</summary>
    public static Uri? FromAddress(string? address)
    {
        var match = Regex.Match(address?.Trim().ToLowerInvariant() ?? "", @"^([a-z0-9\-_.+]+)@([a-z0-9\-.]+(?::[0-9]{1,5})?)$", RegexOptions.CultureInvariant);
        return match.Success ? Allowed($"https://{match.Groups[2].Value}/.well-known/lnurlp/{match.Groups[1].Value}") : null;
    }

    public static Uri? Decode(string? text)
        => Bech32.TryDecode(text?.Trim(), out var prefix, out var words) is Bech32.Error.None && prefix == "lnurl" && Bech32.ToBytes(words) is { } bytes
            ? Allowed(Encoding.UTF8.GetString(bytes)) : null;

    public static string Encode(Uri url) => Bech32.EncodeBytes("lnurl", Encoding.UTF8.GetBytes(url.OriginalString));

    /// <summary>https で、ローカルを指していない URL だけを返す。</summary>
    internal static Uri? Allowed(string? text)
        => Uri.TryCreate(text, UriKind.Absolute, out var url) && url.Scheme == "https" && url.UserInfo.Length == 0 && !RelayUrl.IsLocal(url) ? url : null;
}

/// <summary>LNURL-pay の応答（LUD-06、NIP-57）。正しくない項目は null。</summary>
public sealed record LnurlPay(Uri? Callback, long? MinSendable, long? MaxSendable, string? Metadata, bool AllowsNostr, string? NostrPubkey)
{
    static readonly Rule Format = new("lnurl.format", "LUD-06"), Status = new("lnurl.status", "LUD-06"), Tag = new("lnurl.tag", "LUD-06"), CallbackRule = new("lnurl.callback", "LUD-06"),
        Range = new("lnurl.range", "LUD-06"), MetadataRule = new("lnurl.metadata", "LUD-06"), AllowsNostrRule = new("lnurl.allowsNostr", "NIP-57 C"),
        PubkeyRule = new("lnurl.nostrPubkey", "NIP-57 C"), Amount = new("lnurl.amount", "LUD-06");

    /// <summary>応答を読んで検証する。JSON でないか、エラーの応答なら response は null。</summary>
    public static void Read(string? text, ISignatureVerifier verifier, out LnurlPay? response, out IReadOnlyList<Finding> findings)
    {
        response = null;
        if (!JsonValue.TryParse(text, out var json) || !json!.IsObject) { findings = new[] { new Finding(Format, Verdict.Fail) }; return; }
        if (string.Equals(json["status"]?.AsString, "ERROR", StringComparison.OrdinalIgnoreCase)) { findings = new[] { new Finding(Status, Verdict.Fail, null, json["reason"]?.AsString) }; return; }

        var tag = json["tag"]?.AsString;
        var callback = json["callback"]?.AsString;
        long? min = json["minSendable"]?.AsLong, max = json["maxSendable"]?.AsLong;
        var metadata = json["metadata"]?.AsString;
        var texts = JsonValue.TryParse(metadata, out var entries) ? entries!.Items.Count(x => x.Items.Count > 1 && x.Items[0].AsString == "text/plain" && x.Items[1].AsString is not null) : 0;
        var allows = json["allowsNostr"]?.AsBool == true;
        var pubkey = json["nostrPubkey"]?.AsString;
        var isPubkey = Hex.Parse(pubkey) is { } bytes && verifier.IsPubkey(bytes);

        response = new(Lnurl.Allowed(callback), min, max, metadata, allows, isPubkey ? pubkey : null);
        findings = new Finding[]
        {
            new(Tag, Judge(tag == "payRequest"), "payRequest", tag),
            new(CallbackRule, Judge(Uri.TryCreate(callback, UriKind.Absolute, out var url) && url.Scheme == "https"), "https://…", callback),
            new(Range, Judge(min >= 1 && min <= max), "1 <= minSendable <= maxSendable", $"{min} – {max}"),
            new(MetadataRule, Judge(texts == 1), "text/plain × 1", $"text/plain × {texts}"),
            new(AllowsNostrRule, Judge(allows), "true", allows ? "true" : "false"),
            new(PubkeyRule, Judge(isPubkey), null, pubkey),
        };

        static Verdict Judge(bool ok) => ok ? Verdict.Pass : Verdict.Fail;
    }

    /// <summary>送る金額が、受け付ける範囲に入っているか。</summary>
    public Finding CheckAmount(long msat)
        => new(Amount, MinSendable is null || MaxSendable is null ? Verdict.Unknown : msat >= MinSendable && msat <= MaxSendable ? Verdict.Pass : Verdict.Fail, $"{MinSendable} – {MaxSendable} msat", $"{msat} msat");
}
