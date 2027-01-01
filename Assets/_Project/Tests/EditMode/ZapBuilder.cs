using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NBitcoin.Secp256k1;
using ZapFlow.Domain;

namespace ZapFlow.Tests;

/// <summary>正しい Zap の一式を作る。テストは、1か所だけ変えて判定がどう変わるかを見る。</summary>
public sealed class ZapBuilder
{
    public static readonly ECPrivKey SenderKey = Key(1), RecipientKey = Key(2), ServiceKey = Key(3), NodeKey = Key(4);
    public static readonly string Sender = Pubkey(SenderKey), Recipient = Pubkey(RecipientKey), Service = Pubkey(ServiceKey), Note = new('a', 64), Preimage = new('b', 64);
    public static readonly Uri RecipientLnurl = Lnurl.FromAddress("ostrich@wallet.example")!;
    public static readonly LnurlPay Provider = new(new("https://wallet.example/callback"), 1000, 100_000_000, "[[\"text/plain\",\"x\"]]", true, Service);

    static ECPrivKey Key(byte value) => ECPrivKey.Create(Enumerable.Repeat(value, 32).ToArray());
    static string Pubkey(ECPrivKey key) => Hex.Format(key.CreateXOnlyPubKey().ToBytes());

    public List<string[]> RequestTags = new()
    {
        new[] { "relays", "wss://relay.example.com" }, new[] { "amount", "21000" }, new[] { "p", Recipient }, new[] { "e", Note }, new[] { "lnurl", Lnurl.Encode(RecipientLnurl) },
    };
    public List<string[]> ReceiptTags = new() { new[] { "p", Recipient }, new[] { "e", Note }, new[] { "P", Sender }, new[] { "preimage", Preimage } };
    public int RequestKind = 9734, ReceiptKind = 9735;
    public long Amount = 210, InvoiceTime = 1_700_000_000, ReceiptTime = 1_700_000_004;
    public string ReceiptContent = "";
    public Func<string, string> Description = x => x, Json = x => x;
    public string? InvoiceDescription;
    public string? Invoice;

    public string Build()
    {
        var description = Description(Serialize(Sign(SenderKey, RequestKind, 1_699_999_999, RequestTags, "GM \"Nostr\"\n\\🦤")));
        var invoice = Invoice ?? MakeInvoice(description);
        var tags = ReceiptTags.Append(new[] { "bolt11", invoice }).Append(new[] { "description", description }).ToList();
        return Json(Serialize(Sign(ServiceKey, ReceiptKind, ReceiptTime, tags, ReceiptContent)));
    }

    /// <summary>金額は n（0.1 sat = 100 msat）で書く。</summary>
    string MakeInvoice(string description)
    {
        var prefix = Amount > 0 ? $"lnbc{Amount}n" : "lnbc";
        var words = Enumerable.Range(0, 7).Select(i => (byte)(InvoiceTime >> 5 * (6 - i) & 31)).ToList();
        void Field(byte type, byte[] value) { var data = Bech32.ToWords(value); words.AddRange(new[] { type, (byte)(data.Length >> 5), (byte)(data.Length & 31) }.Concat(data)); }
        Field(1, Sha256.Hash(Hex.Parse(Preimage)!));
        Field(16, new byte[32]);
        if (InvoiceDescription is { } text) Field(13, Encoding.UTF8.GetBytes(text)); else Field(23, Sha256.Hash(description));
        var hash = Sha256.Hash(Encoding.UTF8.GetBytes(prefix).Concat(Bech32.ToPaddedBytes(words.ToArray())).ToArray());
        NodeKey.TrySignRecoverable(hash, out var signature);
        var bytes = new byte[65];
        signature!.WriteToSpanCompact(bytes.AsSpan(0, 64), out var number);
        bytes[64] = (byte)number;
        return Bech32.Encode(prefix, words.Concat(Bech32.ToWords(bytes)).ToArray());
    }

    static NostrEvent Sign(ECPrivKey key, int kind, long time, IReadOnlyList<string[]> tags, string content)
    {
        var draft = new NostrEvent("", Pubkey(key), time, kind, tags, content, "");
        var id = draft.ComputeId();
        var signature = new byte[64];
        key.SignBIP340(Hex.Parse(id)!).WriteToSpan(signature);
        return draft with { Id = id, Sig = Hex.Format(signature) };
    }

    static string Text(string x) => NostrEvent.Quote(x);
    public static string Serialize(NostrEvent x) => $"{{\"id\":\"{x.Id}\",\"pubkey\":\"{x.Pubkey}\",\"created_at\":{x.CreatedAt},\"kind\":{x.Kind},\"tags\":[{string.Join(",", x.Tags.Select(t => $"[{string.Join(",", t.Select(Text))}]"))}],\"content\":{Text(x.Content)},\"sig\":\"{x.Sig}\"}}";
}
