using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ZapFlow.Domain;
using ZapFlow.Infrastructure;

namespace ZapFlow.Tests;

public class ReceiptVerificationTests
{
    static readonly ReceiptVerification Verification = new(new Secp256k1Verifier());
    static ReceiptReport Verify(ZapBuilder zap) => Verification.Verify(zap.Build(), ZapBuilder.Provider, ZapBuilder.RecipientLnurl);
    static Finding Find(ReceiptReport report, string rule) => report.Findings.Single(x => x.Rule.Id == rule);
    static void Drop(List<string[]> tags, string name) => tags.RemoveAll(x => x[0] == name);
    static void Set(List<string[]> tags, string name, string value) { Drop(tags, name); tags.Add(new[] { name, value }); }

    [Test]
    public void 正しいZapはすべて合格か対象外になる()
    {
        var report = Verify(new());
        Assert.That(report.Findings.Where(x => x.Verdict is not (Verdict.Pass or Verdict.NotApplicable)), Is.Empty);
        Assert.That(report.Findings.Where(x => x.Verdict is Verdict.NotApplicable).Select(x => x.Rule.Id), Is.EquivalentTo(new[] { "request.a", "request.P", "receipt.a" }));
        Assert.That(report.Findings.Select(x => x.Rule.Id), Is.Unique);
        Assert.That((report.Invoice!.AmountMsat, report.PayeePubkey), Is.EqualTo(((long?)21000, Hex.Format(ZapBuilder.NodeKey.CreatePubKey().ToBytes(true)))));
    }

    static readonly string Other = new('c', 64);

    /// <summary>1か所だけ変えたとき、その規則だけが期待した判定になる。</summary>
    static IEnumerable<TestCaseData> Changes()
    {
        static TestCaseData Case(string name, Action<ZapBuilder> change, params (string, Verdict)[] expected) => new TestCaseData(change, expected).SetName(name);
        yield return Case("kindが違うZapReceipt", x => x.ReceiptKind = 1, ("receipt.kind", Verdict.Fail));
        yield return Case("kindが違うZapRequest", x => x.RequestKind = 1, ("request.kind", Verdict.Fail));
        yield return Case("中身を書き換えたZapReceipt", x => x.Json = j => j.Replace("\"created_at\":1700000004", "\"created_at\":1700000005"), ("receipt.id", Verdict.Fail), ("receipt.sig", Verdict.Fail));
        yield return Case("署名だけを書き換えたZapReceipt", x => x.Json = j => j[..^4] + (j[^4] == '0' ? '1' : '0') + j[^3..], ("receipt.sig", Verdict.Fail));
        yield return Case("書き換えたZapRequest", x => x.Description = d => d.Replace("GM", "GN"), ("request.id", Verdict.Fail), ("request.sig", Verdict.Fail));
        yield return Case("空でないcontent", x => x.ReceiptContent = "hi", ("receipt.content", Verdict.Warning));
        yield return Case("受取人が2人", x => x.RequestTags.Add(new[] { "p", Other }), ("request.p", Verdict.Fail));
        yield return Case("受取人の公開鍵が崩れている", x => { Set(x.RequestTags, "p", "abc"); Set(x.ReceiptTags, "p", "abc"); }, ("request.p", Verdict.Fail), ("receipt.p", Verdict.Fail));
        yield return Case("投稿が2つ", x => x.RequestTags.Add(new[] { "e", Other }), ("request.e", Verdict.Fail));
        yield return Case("座標が崩れている", x => { x.RequestTags.Add(new[] { "a", "30023:xyz" }); x.ReceiptTags.Add(new[] { "a", "30023:xyz" }); }, ("request.a", Verdict.Fail));
        yield return Case("座標が正しい", x => { var a = $"30023:{Recipient}:a:b"; x.RequestTags.Add(new[] { "a", a }); x.ReceiptTags.Add(new[] { "a", a }); });
        yield return Case("relaysが無い", x => Drop(x.RequestTags, "relays"), ("request.relays", Verdict.Warning));
        yield return Case("金額が書かれていない", x => Drop(x.RequestTags, "amount"), ("request.amount", Verdict.NotApplicable));
        yield return Case("金額がインボイスと違う", x => Set(x.RequestTags, "amount", "21001"), ("request.amount", Verdict.Fail));
        yield return Case("インボイスに金額が無い", x => x.Amount = 0, ("request.amount", Verdict.Fail));
        yield return Case("lnurlが受取人と違う", x => Set(x.RequestTags, "lnurl", Lnurl.Encode(new("https://other.example/x"))), ("request.lnurl", Verdict.Warning));
        yield return Case("lnurlが無い", x => Drop(x.RequestTags, "lnurl"), ("request.lnurl", Verdict.NotApplicable));
        yield return Case("PがZapReceiptの公開鍵", x => x.RequestTags.Add(new[] { "P", ZapBuilder.Service }));
        yield return Case("Pが送金者の公開鍵", x => x.RequestTags.Add(new[] { "P", ZapBuilder.Sender }));
        yield return Case("Pがどちらでもない", x => x.RequestTags.Add(new[] { "P", Other }), ("request.P", Verdict.Warning));
        yield return Case("Pが2つ", x => { x.RequestTags.Add(new[] { "P", ZapBuilder.Sender }); x.RequestTags.Add(new[] { "P", ZapBuilder.Sender }); }, ("request.P", Verdict.Fail));
        yield return Case("ZapReceiptの受取人が違う", x => Set(x.ReceiptTags, "p", Other), ("receipt.p", Verdict.Fail));
        yield return Case("ZapReceiptの投稿が違う", x => Set(x.ReceiptTags, "e", Other), ("receipt.e", Verdict.Fail));
        yield return Case("ZapReceiptに投稿が無い", x => Drop(x.ReceiptTags, "e"), ("receipt.e", Verdict.Warning));
        yield return Case("ZapRequestに無い投稿がある", x => Drop(x.RequestTags, "e"), ("receipt.e", Verdict.Fail), ("request.e", Verdict.NotApplicable));
        yield return Case("ZapReceiptの送金者が違う", x => Set(x.ReceiptTags, "P", Other), ("receipt.P", Verdict.Fail));
        yield return Case("ZapReceiptの送金者が無い", x => Drop(x.ReceiptTags, "P"), ("receipt.P", Verdict.NotApplicable));
        yield return Case("preimageが合わない", x => Set(x.ReceiptTags, "preimage", Other), ("receipt.preimage", Verdict.Fail));
        yield return Case("preimageが無い", x => Drop(x.ReceiptTags, "preimage"), ("receipt.preimage", Verdict.NotApplicable));
        yield return Case("説明がハッシュでない", x => x.InvoiceDescription = "zap", ("bolt11.descriptionHash", Verdict.Fail));
        yield return Case("期限を過ぎて公開された", x => x.ReceiptTime = x.InvoiceTime + 3601, ("bolt11.expiry", Verdict.Warning));
        yield return Case("インボイスより前に公開された", x => x.ReceiptTime = x.InvoiceTime - 1, ("bolt11.expiry", Verdict.Warning));
        yield return Case("空白入りのZapRequest", x => x.Description = d => " " + d.Replace(",\"", " ,\n \""));
    }

    static string Recipient => ZapBuilder.Recipient;

    [TestCaseSource(nameof(Changes))]
    public void 変えた所だけを名指しする(Action<ZapBuilder> change, (string, Verdict)[] expected)
    {
        var usual = Verify(new()).Findings.ToDictionary(x => x.Rule.Id, x => x.Verdict);
        var zap = new ZapBuilder();
        change(zap);
        var report = Verify(zap);
        var changed = report.Findings.Where(x => usual[x.Rule.Id] != x.Verdict && !(x.Verdict is Verdict.Pass)).Select(x => (x.Rule.Id, x.Verdict));
        Assert.That(changed, Is.EquivalentTo(expected));
    }

    /// <summary>
    /// NIP-57 の例は、仕様書の側で後から書き換えられていて、ID が中身と合わない。それを見つけられることと、残りが読めることを確かめる。
    /// </summary>
    [Test]
    public void 仕様書の例を読み書き換えられた所を見つける()
    {
        NostrEvent.TryParse(Nip57Examples.Request, out var request);
        Assert.That(new Secp256k1Verifier().VerifySchnorr(Hex.Parse(request!.Pubkey)!, Hex.Parse(request.Id)!, Hex.Parse(request.Sig, 64)!), Is.True, "書かれた ID への署名としては正しい");

        var report = Verification.Verify(Nip57Examples.Receipt.Replace("SIG", new string('0', 128)), null, null);
        Assert.That(report.Findings.Where(x => x.Verdict is Verdict.Fail).Select(x => x.Rule.Id), Is.EquivalentTo(new[] { "receipt.id", "receipt.sig", "request.id", "request.sig" }));
        Assert.That(Find(report, "bolt11.descriptionHash").Verdict, Is.EqualTo(Verdict.Warning));
        Assert.That(report.Invoice!.AmountMsat, Is.EqualTo(1_000_000));
        Assert.That(Find(report, "receipt.preimage").Verdict, Is.EqualTo(Verdict.Pass));
    }

    [Test]
    public void 説明を書き直すとハッシュが合わず注意になる()
    {
        var first = new ZapBuilder().Build();
        NostrEvent.TryParse(first, out var receipt);
        var report = Verify(new() { Invoice = receipt!.Tags.First(x => x[0] == "bolt11")[1], Description = d => d.Replace(",\"", ", \"") });
        Assert.That(Find(report, "bolt11.descriptionHash").Verdict, Is.EqualTo(Verdict.Warning), "一致は SHOULD");
        Assert.That(Find(report, "request.sig").Verdict, Is.EqualTo(Verdict.Pass), "中身は同じなので、署名は正しい");
    }

    [Test]
    public void 署名した公開鍵が今の応答と違うときは理由の候補を添える()
    {
        var report = Verification.Verify(new ZapBuilder().Build(), ZapBuilder.Provider with { NostrPubkey = Other }, ZapBuilder.RecipientLnurl);
        var finding = Find(report, "receipt.pubkey");
        Assert.That((finding.Verdict, finding.Note, finding.Expected, finding.Actual), Is.EqualTo((Verdict.Fail, (FindingNote?)FindingNote.ServiceMayHaveChanged, Other, ZapBuilder.Service)));
    }

    [Test]
    public void 通信で得る情報が無ければ判定不能()
    {
        var report = Verification.Verify(new ZapBuilder().Build(), null, null);
        Assert.That(report.Findings.Where(x => x.Verdict is Verdict.Unknown).Select(x => x.Rule.Id), Is.EquivalentTo(new[] { "receipt.pubkey", "request.lnurl" }));
        Assert.That(report.Findings.Any(x => x.Verdict is Verdict.Fail), Is.False);
    }

    [TestCase("lnbc1こわれている")]
    [TestCase("")]
    public void インボイスが読めなければ金額などは判定不能(string invoice)
    {
        var report = Verify(new() { Invoice = invoice });
        Assert.That(Find(report, "bolt11.format").Verdict, Is.EqualTo(Verdict.Fail));
        foreach (var rule in new[] { "request.amount", "receipt.preimage", "bolt11.signature", "bolt11.descriptionHash", "bolt11.expiry" })
            Assert.That(Find(report, rule).Verdict, Is.EqualTo(Verdict.Unknown), rule);
    }

    [Test]
    public void ZapRequestが読めなければ突き合わせは判定不能()
    {
        var report = Verify(new() { Description = _ => "zap!" });
        Assert.That(Find(report, "receipt.description").Verdict, Is.EqualTo(Verdict.Fail));
        Assert.That(Find(report, "receipt.p").Verdict, Is.EqualTo(Verdict.Unknown));
        Assert.That(Find(report, "bolt11.descriptionHash").Verdict, Is.EqualTo(Verdict.Pass));
    }

    [Test]
    public void どんな入力でも例外を出さず規則の並びは変わらない()
    {
        var all = Verify(new()).Findings.Select(x => x.Rule.Id).ToArray();
        var text = new ZapBuilder().Build();
        foreach (var broken in new[] { null, "", "{}", "[]", "null", text[..^1], "{\"kind\":9735}" })
        {
            var report = Verification.Verify(broken, null, null);
            Assert.That(report.Findings.Single().Rule.Id, Is.EqualTo("receipt.format"));
            Assert.That(report.Findings[0].Verdict, Is.EqualTo(Verdict.Fail));
        }
        foreach (var zap in new[] { new ZapBuilder { Invoice = "x", Description = _ => "{}" }, new() { ReceiptTags = new() { new[] { "p" }, new string[0], new[] { "preimage" } } }, new() { RequestTags = new() { new string[0], new[] { "amount" }, new[] { "a" }, new[] { "P" }, new[] { "lnurl" } } } })
            Assert.That(Verify(zap).Findings.Select(x => x.Rule.Id), Is.EqualTo(all));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 匿名の拡張は合否に入れず情報として示す(bool anonymous)
    {
        var zap = new ZapBuilder();
        if (anonymous) zap.RequestTags.Add(new[] { "anon" });
        var report = Verify(zap);
        Assert.That(report.HasAnonTag, Is.EqualTo(anonymous));
        Assert.That(report.Findings.Any(x => x.Verdict is Verdict.Fail or Verdict.Warning), Is.False);
    }
}
