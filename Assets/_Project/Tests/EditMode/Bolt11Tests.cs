using System;
using System.Linq;
using NUnit.Framework;
using ZapFlow.Domain;
using ZapFlow.Infrastructure;

namespace ZapFlow.Tests;

public class Bolt11Tests
{
    /// <summary>仕様の例に署名した鍵の公開鍵。</summary>
    const string Payee = "03e7156ae33b0a208d0744199163177e909e80176e55d97a2f221ede0f934dd9ad";
    /// <summary>S だけを反転し、番号は変えていない例なので、求まる公開鍵は別のものになる。</summary>
    const string HighSPayee = "02d0139ce7427d6dfffd26a326c18be754ef1e64672b42694ba5b23ef6e6e7803d";
    const string PaymentHash = "0001020304050607080900010203040506070809000102030405060708090102";

    static readonly Secp256k1Verifier Verifier = new();
    static string Example(string title) => Bolt11Vectors.Valid.Concat(Bolt11Vectors.Invalid).First(x => x[0].Contains(title))[1];
    static Bolt11Invoice Parse(string title)
    {
        Assert.That(Bolt11Invoice.TryParse(Example(title), out var invoice), Is.EqualTo(Bolt11Error.None));
        return invoice!;
    }

    [TestCaseSource(typeof(Bolt11Vectors), nameof(Bolt11Vectors.Valid))]
    public void 仕様の正しい例を通す(string title, string text)
    {
        Assert.That(Bolt11Invoice.TryParse(text, out var invoice), Is.EqualTo(Bolt11Error.None));
        Assert.That(invoice!.Problems, Is.Empty);
        Assert.That(Verifier.FindPayee(invoice), Is.EqualTo(title.Contains("high-S") ? HighSPayee : Payee));
        Assert.That(invoice.PaymentHash, title.Contains("list of items") ? Is.Not.Null : Is.EqualTo(PaymentHash));
    }

    [TestCaseSource(typeof(Bolt11Vectors), nameof(Bolt11Vectors.Invalid))]
    public void 仕様の誤った例を通さない(string title, string text)
        => Assert.That(Bolt11Invoice.TryParse(text, out var invoice) is Bolt11Error.None && invoice!.Problems.Count == 0 && Verifier.FindPayee(invoice) is not null, Is.False);

    [TestCase("donation", null)]
    [TestCase("for a cup of coffee", 250_000_000L)]
    [TestCase("entire list of things", 2_000_000_000L)]
    [TestCase("list of items", 967_878_534L)]
    public void 金額をmsatで読む(string title, long? msat) => Assert.That(Parse(title).AmountMsat, Is.EqualTo(msat));

    [Test]
    public void 日時と期限と説明を読む()
    {
        var invoice = Parse("cup of nonsense");
        Assert.That(invoice.Timestamp, Is.EqualTo(1496314658));
        Assert.That(invoice.ExpirySeconds, Is.EqualTo(60));
        Assert.That(invoice.Description, Is.EqualTo("ナンセンス 1杯"));
        Assert.That(invoice.Currency, Is.EqualTo("bc"));
        Assert.That(Parse("donation").ExpirySeconds, Is.EqualTo(3600), "書かれていなければ1時間");
        Assert.That(Parse("entire list of things").DescriptionHash, Is.EqualTo("3925b6f67e2c340036ed12093dd44e0368df1b6ea26c53dbe4811f58fd5db8c1"));
    }

    [Test]
    public void 経路ヒントを読む()
    {
        var hint = Parse("extra routing info").RouteHints.Single();
        Assert.That(hint, Is.EqualTo(new[]
        {
            new RouteHintHop("029e03a901b85534ff1e92c43c74431f7ce72046060fcf7a95c37e148f78c77255", "66051x263430x1800", 1, 20, 3),
            new RouteHintHop("039e03a901b85534ff1e92c43c74431f7ce72046060fcf7a95c37e148f78c77255", "197637x395016x2314", 2, 30, 4),
        }));
    }

    [TestCase("unknown feature 100", Bolt11Problem.UnknownRequiredFeature)]
    [TestCase("`n` field of invalid length", Bolt11Problem.FieldLength)]
    [TestCase("Missing required `p`", Bolt11Problem.PaymentHashCount)]
    [TestCase("Two distinct p", Bolt11Problem.PaymentHashCount)]
    [TestCase("same p field twice", Bolt11Problem.PaymentHashCount)]
    [TestCase("Missing required `s`", Bolt11Problem.PaymentSecretCount)]
    [TestCase("Two distinct s", Bolt11Problem.PaymentSecretCount)]
    public void 読めるが仕様に反する所を名指しする(string title, Bolt11Problem problem) => Assert.That(Parse(title).Problems, Does.Contain(problem));

    [TestCase("checksum is invalid", Bolt11Error.Checksum)]
    [TestCase("no 1", Bolt11Error.Malformed)]
    [TestCase("mixed case", Bolt11Error.Malformed)]
    [TestCase("too short", Bolt11Error.TooShort)]
    [TestCase("Invalid multiplier", Bolt11Error.Amount)]
    [TestCase("sub-millisatoshi", Bolt11Error.Amount)]
    public void 読めない理由を名指しする(string title, Bolt11Error error) => Assert.That(Bolt11Invoice.TryParse(Example(title), out _), Is.EqualTo(error));

    /// <summary>どこで切れても、どの字が変わっても、例外を出さずに断る。</summary>
    [Test]
    public void 壊れた文字列で例外を出さない()
    {
        var text = Example("extra routing info");
        for (var i = 0; i < text.Length; i++)
        {
            Assert.That(Bolt11Invoice.TryParse(text[..i], out _), Is.Not.EqualTo(Bolt11Error.None));
            Assert.That(Bolt11Invoice.TryParse(text[..i] + (text[i] == 'q' ? 'p' : 'q') + text[(i + 1)..], out _), Is.Not.EqualTo(Bolt11Error.None));
        }
        var random = new Random(1);
        for (var n = 0; n < 3000; n++) // チェックサムは正しいが中身がでたらめ
        {
            var data = Enumerable.Range(0, random.Next(0, 260)).Select(_ => (byte)random.Next(32)).ToArray();
            if (Bolt11Invoice.TryParse(Bech32.Encode("lnbc1m", data), out var invoice) is Bolt11Error.None) Verifier.FindPayee(invoice!);
        }
    }
}
