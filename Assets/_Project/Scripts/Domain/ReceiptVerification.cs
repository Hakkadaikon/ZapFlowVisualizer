using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ZapFlow.Domain;

/// <summary>Zap Receipt の検証の結果。読めなかったものは null。</summary>
/// <param name="PayeePubkey">支払い先のノードの公開鍵。</param>
/// <param name="HasAnonTag">仕様外の拡張らしい anon タグがある。合否には入れない。</param>
public sealed record ReceiptReport(NostrEvent? Receipt, NostrEvent? Request, Bolt11Invoice? Invoice, string? PayeePubkey, bool HasAnonTag, IReadOnlyList<Finding> Findings);

/// <summary>Zap Receipt と、その中の Zap Request、BOLT11 インボイスを突き合わせる（NIP-57）。通信はしない。</summary>
public sealed class ReceiptVerification
{
    readonly ISignatureVerifier verifier;
    public ReceiptVerification(ISignatureVerifier verifier) => this.verifier = verifier;

    /// <param name="service">受取人の LNURL の、今の応答。取れていなければ null。</param>
    /// <param name="recipientLnurl">受取人の LNURL。分からなければ null。</param>
    public ReceiptReport Verify(string? receiptJson, LnurlPay? service, Uri? recipientLnurl)
    {
        List<Finding> findings = new();
        void Add(string id, string source, Verdict verdict, string? expected = null, string? actual = null, FindingNote? note = null) => findings.Add(new(new(id, source), verdict, expected, actual, note));

        if (!NostrEvent.TryParse(receiptJson, out var parsed))
        {
            Add("receipt.format", "NIP-01", Verdict.Fail);
            return new(null, null, null, null, false, findings);
        }
        var receipt = parsed!;
        var bolt11 = receipt.TagValues("bolt11").FirstOrDefault();
        var description = receipt.TagValues("description").FirstOrDefault();
        NostrEvent.TryParse(description, out var request);
        var error = Bolt11Invoice.TryParse(bolt11, out var invoice);
        var payee = invoice is null ? null : verifier.FindPayee(invoice);

        // Zap Receipt
        Add("receipt.format", "NIP-01", Verdict.Pass);
        CheckEvent("receipt", receipt, 9735, "NIP-57 E");
        Add("receipt.content", "NIP-57 E", receipt.Content.Length == 0 ? Verdict.Pass : Verdict.Warning, "", receipt.Content);
        Add("receipt.bolt11", "NIP-57 E", Judge(bolt11 is not null));
        Add("receipt.description", "NIP-57 E", Judge(request is not null));
        Add("receipt.pubkey", "NIP-57 F", service?.NostrPubkey is null ? Verdict.Unknown : Judge(service.NostrPubkey == receipt.Pubkey), service?.NostrPubkey, receipt.Pubkey,
            service?.NostrPubkey is { } expected && expected != receipt.Pubkey ? FindingNote.ServiceMayHaveChanged : null);
        var recipients = receipt.TagValues("p");
        Add("receipt.p", "NIP-57 E", request is null ? Verdict.Unknown : Judge(recipients.Count == 1 && Hex.Parse(recipients[0]) is not null && recipients[0] == request.TagValues("p").FirstOrDefault()),
            request?.TagValues("p").FirstOrDefault(), string.Join(", ", recipients));
        CheckCopied("e");
        CheckCopied("a");
        CheckReceiptSender();
        CheckPreimage();

        // Zap Request
        if (request is null) foreach (var name in new[] { "kind", "id", "sig" }) Add($"request.{name}", "NIP-57 D", Verdict.Unknown);
        else CheckEvent("request", request, 9734, "NIP-57 D");
        CheckRequest("p", x => (Judge(x.Count == 1 && Hex.Parse(x[0]) is not null), null));
        CheckRequest("e", x => (x.Count == 0 ? Verdict.NotApplicable : Judge(x.Count == 1 && Hex.Parse(x[0]) is not null), null));
        CheckRequest("a", x => (x.Count == 0 ? Verdict.NotApplicable : Judge(x.All(IsCoordinate)), null));
        // 付録 A は必須、付録 D は推奨と書いている。弱い方に合わせる
        CheckRequest("relays", x => (x.Any(y => y.Length > 0) ? Verdict.Pass : Verdict.Warning, null));
        CheckRequest("P", x => x.Count == 0 ? (Verdict.NotApplicable, null)
            : x.Count > 1 ? (Verdict.Fail, null)
            : x[0] == request!.Pubkey || x[0] == receipt.Pubkey ? (Verdict.Pass, null) : (Verdict.Warning, FindingNote.SpecDisagreesOnSender));
        CheckAmount();
        CheckLnurl();

        // BOLT11 インボイス
        Add("bolt11.format", "BOLT11", bolt11 is null ? Verdict.Unknown : Judge(invoice is not null), null, error is Bolt11Error.None ? null : error.ToString());
        Add("bolt11.fields", "BOLT11", invoice is null ? Verdict.Unknown
            : invoice.Problems.Count == 0 ? Verdict.Pass
            : invoice.Problems.All(x => x is Bolt11Problem.UnknownRequiredFeature) ? Verdict.Warning : Verdict.Fail, // 知らない機能は、このツールが古いだけかもしれない
            null, invoice is null ? null : string.Join(", ", invoice.Problems));
        Add("bolt11.signature", "BOLT11", invoice is null ? Verdict.Unknown : Judge(payee is not null), invoice?.DeclaredPayee, payee);
        // タグの文字列をそのまま使う。JSON を書き直すと別の値になる。
        // ハッシュが書かれていることは MUST、一致することは SHOULD（NIP-57 付録 E）。実際に、違う値を書くサービスがある
        var hash = description is null ? null : Hex.Format(Sha256.Hash(description));
        Add("bolt11.descriptionHash", "NIP-57 E", invoice is null || hash is null ? Verdict.Unknown
            : invoice.DescriptionHash is null ? Verdict.Fail : invoice.DescriptionHash == hash ? Verdict.Pass : Verdict.Warning, hash, invoice?.DescriptionHash);
        Add("bolt11.expiry", "BOLT11", invoice is null ? Verdict.Unknown : receipt.CreatedAt >= invoice.Timestamp && receipt.CreatedAt <= invoice.ExpiresAt ? Verdict.Pass : Verdict.Warning,
            invoice is null ? null : $"{invoice.Timestamp} – {invoice.ExpiresAt}", Text(receipt.CreatedAt), FindingNote.TimeIsNotPaymentTime);

        return new(receipt, request, invoice, payee, request?.Tags.Any(x => x.Count > 0 && x[0] == "anon") == true, findings);

        void CheckEvent(string name, NostrEvent x, int kind, string source)
        {
            var id = x.ComputeId();
            Add($"{name}.kind", source, Judge(x.Kind == kind), Text(kind), Text(x.Kind));
            Add($"{name}.id", "NIP-01", Judge(x.Id == id), id, x.Id);
            // 書かれた ID ではなく、計算し直した ID に対する署名を確かめる
            Add($"{name}.sig", "NIP-01", Judge(verifier.VerifySchnorr(Hex.Parse(x.Pubkey)!, Hex.Parse(id)!, Hex.Parse(x.Sig, 64)!)));
        }

        // Zap Request の e と a は、Zap Receipt に写す決まり
        void CheckCopied(string name)
        {
            var copied = receipt.TagValues(name);
            var original = request?.TagValues(name).FirstOrDefault();
            Add($"receipt.{name}", "NIP-57 E", request is null ? Verdict.Unknown
                : copied.Count == 0 ? original is null ? Verdict.NotApplicable : Verdict.Warning
                : Judge(copied.Count == 1 && copied[0] == original), original, string.Join(", ", copied));
        }

        void CheckReceiptSender()
        {
            var senders = receipt.TagValues("P");
            var verdict = senders.Count == 0 ? Verdict.NotApplicable : request is null ? Verdict.Unknown
                : senders.Count > 1 ? Verdict.Fail : senders[0] == request.Pubkey ? Verdict.Pass
                : senders[0] == receipt.Pubkey ? Verdict.Warning : Verdict.Fail;
            Add("receipt.P", "NIP-57 E", verdict, request?.Pubkey, string.Join(", ", senders), verdict is Verdict.Warning ? FindingNote.SpecDisagreesOnSender : null);
        }

        void CheckPreimage()
        {
            var preimage = receipt.TagValues("preimage").FirstOrDefault();
            var actual = Hex.Parse(preimage) is { } bytes ? Hex.Format(Sha256.Hash(bytes)) : null;
            Add("receipt.preimage", "NIP-57 E", preimage is null ? Verdict.NotApplicable : invoice?.PaymentHash is null ? Verdict.Unknown : Judge(actual == invoice.PaymentHash), invoice?.PaymentHash, actual);
        }

        void CheckRequest(string name, Func<IReadOnlyList<string>, (Verdict, FindingNote?)> judge)
        {
            var values = request?.TagValues(name);
            var (verdict, note) = values is null ? (Verdict.Unknown, null) : judge(values);
            Add($"request.{name}", "NIP-57 D", verdict, null, values is null ? null : string.Join(", ", values), note);
        }

        void CheckAmount()
        {
            var amount = request?.TagValues("amount").FirstOrDefault();
            Add("request.amount", "NIP-57 F", request is null ? Verdict.Unknown : amount is null ? Verdict.NotApplicable : invoice is null ? Verdict.Unknown
                : Judge(long.TryParse(amount, NumberStyles.None, CultureInfo.InvariantCulture, out var msat) && msat == invoice.AmountMsat), amount, invoice?.AmountMsat is { } actual ? Text(actual) : null);
        }

        void CheckLnurl()
        {
            var lnurl = request?.TagValues("lnurl").FirstOrDefault();
            var url = Lnurl.Decode(lnurl);
            Add("request.lnurl", "NIP-57 F", request is null ? Verdict.Unknown : lnurl is null ? Verdict.NotApplicable : recipientLnurl is null ? Verdict.Unknown
                : url is not null && url.AbsoluteUri == recipientLnurl.AbsoluteUri ? Verdict.Pass : Verdict.Warning, recipientLnurl?.AbsoluteUri, url?.AbsoluteUri ?? lnurl);
        }
    }

    static Verdict Judge(bool ok) => ok ? Verdict.Pass : Verdict.Fail;
    static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>置き換え可能なイベントの座標（kind:公開鍵:d の値）。</summary>
    static bool IsCoordinate(string text) => Regex.IsMatch(text, @"\A[0-9]{1,5}:[0-9a-f]{64}:", RegexOptions.CultureInvariant) && int.Parse(text[..text.IndexOf(':')], CultureInfo.InvariantCulture) <= 65535;
}
