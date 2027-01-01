using System;
using System.Linq;
using NUnit.Framework;
using ZapFlow.Domain;

namespace ZapFlow.Tests;

public class JsonTests
{
    [Test]
    public void 値を読む()
    {
        Assert.That(JsonValue.TryParse(" {\"a\":[1,-2,true,null,\"x\\n\\u3042\\ud83e\\udda4\\/\"],\"b\":{},\"a2\":1.5e3, \"c\":1,\"c\":2} ", out var json), Is.True);
        var items = json!["a"]!.Items;
        Assert.That((items[0].AsLong, items[1].AsLong, items[2].AsBool, items[4].AsString), Is.EqualTo(((long?)1, (long?)-2, (bool?)true, "x\nあ🦤/")));
        Assert.That(json["a2"]!.AsLong, Is.Null, "整数でない数は、整数として読まない");
        Assert.That(json["c"]!.AsLong, Is.EqualTo(2), "同じ名前が2つあれば、ブラウザーと同じく後の方");
        Assert.That(json["なし"], Is.Null);
    }

    [Test]
    public void 崩れたJSONは例外を出さずに断る()
    {
        foreach (var text in new[] { null, "", " ", "{", "[1,]", "{\"a\"}", "{\"a\":1,}", "01", "1.", "-", "+1", "tru", "\"\n\"", "\"\\x\"", "\"\\u12\"", "\"", "[1] 2", "{a:1}", "'a'", "NaN", new string('[', 100_000), new string('[', 200) + new string(']', 200) })
            Assert.That(JsonValue.TryParse(text, out _), Is.False, text?[..Math.Min(20, text.Length)]);
    }
}

public class NostrEventTests
{
    /// <summary>NIP-01 の決まり: 7種類の文字だけを逃がし、ほかはそのまま。</summary>
    [Test]
    public void IDを計算する形にする()
    {
        var x = new NostrEvent("", new('0', 64), 1, 1, new[] { new[] { "t", "\"" } }, "\n\"\\\r\t\b\fあ/<\u2028\u007f", "");
        Assert.That(x.Serialize(), Is.EqualTo($"[0,\"{new string('0', 64)}\",1,1,[[\"t\",\"\\\"\"]],\"\\n\\\"\\\\\\r\\t\\b\\fあ/<\u2028\u007f\"]"));
    }

    [Test]
    public void 形の崩れたイベントは断る()
    {
        var good = new ZapBuilder().Build();
        Assert.That(NostrEvent.TryParse(good, out _), Is.True);
        foreach (var (from, to) in new[] { ("\"kind\":9735", "\"kind\":\"9735\""), ("\"kind\":9735", "\"kind\":70000"), ("\"created_at\":1700000004", "\"created_at\":1.5"), ("\"content\":\"\"", "\"content\":null"), ("[\"p\",", "[1,"), ("\"sig\":\"", "\"sig\":\"A"), ("\"tags\":[", "\"tags\":[1,") })
        {
            Assert.That(good, Does.Contain(from));
            Assert.That(NostrEvent.TryParse(good.Replace(from, to), out _), Is.False, to);
        }
    }
}

public class LnurlTests
{
    [Test]
    public void 支払い先の問い合わせURLにする()
    {
        Assert.That(Lnurl.FromAddress("Ostrich@wallet.example")!.AbsoluteUri, Is.EqualTo("https://wallet.example/.well-known/lnurlp/ostrich"));
        foreach (var bad in new[] { null, "", "ostrich", "@wallet.example", "a@b@c.example", "a/b@wallet.example", "a@wallet.example/x", "a@localhost", "a@127.0.0.1", "a@wallet.example:8080?x" })
            Assert.That(Lnurl.FromAddress(bad), Is.Null, bad);
    }

    /// <summary>NIP-57 の例に書かれている lnurl。</summary>
    [Test]
    public void lnurlを読み書きする()
    {
        const string Text = "lnurl1dp68gurn8ghj7um5v93kketj9ehx2amn9uh8wetvdskkkmn0wahz7mrww4excup0dajx2mrv92x9xp";
        var url = Lnurl.Decode(Text);
        Assert.That(url!.Scheme, Is.EqualTo("https"));
        Assert.That(Lnurl.Encode(url), Is.EqualTo(Text));
        Assert.That(Lnurl.Decode(Bech32.EncodeBytes("lnurl", System.Text.Encoding.UTF8.GetBytes("http://wallet.example/"))), Is.Null, "https だけを受け付ける");
    }

    const string Good = "{\"tag\":\"payRequest\",\"callback\":\"https://wallet.example/cb\",\"minSendable\":1000,\"maxSendable\":5000,\"metadata\":\"[[\\\"text/plain\\\",\\\"hi\\\"]]\",\"allowsNostr\":true,\"nostrPubkey\":\"PUBKEY\"}";

    [TestCase("", "", null)]
    [TestCase("payRequest", "withdrawRequest", "lnurl.tag")]
    [TestCase("https://wallet.example/cb", "http://wallet.example/cb", "lnurl.callback")]
    [TestCase("\"minSendable\":1000", "\"minSendable\":0", "lnurl.range")]
    [TestCase("\"minSendable\":1000", "\"minSendable\":6000", "lnurl.range")]
    [TestCase("text/plain", "text/html", "lnurl.metadata")]
    [TestCase("\"allowsNostr\":true", "\"allowsNostr\":false", "lnurl.allowsNostr")]
    [TestCase("PUBKEY", "zz", "lnurl.nostrPubkey")]
    public void 応答を検証する(string from, string to, string? failed)
    {
        var text = (from == "" ? Good : Good.Replace(from, to)).Replace("PUBKEY", ZapBuilder.Service);
        LnurlPay.Read(text, new Infrastructure.Secp256k1Verifier(), out var response, out var findings);
        Assert.That(findings.Where(x => x.Verdict is not Verdict.Pass).Select(x => x.Rule.Id), Is.EqualTo(failed is null ? new string[0] : new[] { failed }));
        Assert.That(response, Is.Not.Null, "ほかの項目は使えるので、読めた分を返す");
    }

    [Test]
    public void 曲線の上に無い公開鍵は断る()
    {
        LnurlPay.Read(Good.Replace("PUBKEY", new string('f', 64)), new Infrastructure.Secp256k1Verifier(), out _, out var findings);
        Assert.That(findings.Single(x => x.Verdict is Verdict.Fail).Rule.Id, Is.EqualTo("lnurl.nostrPubkey"));
    }

    [Test]
    public void エラーの応答は理由をそのまま伝える()
    {
        LnurlPay.Read("{\"status\":\"ERROR\",\"reason\":\"not found\"}", new Infrastructure.Secp256k1Verifier(), out var response, out var findings);
        Assert.That(response, Is.Null);
        Assert.That((findings.Single().Rule.Id, findings[0].Actual), Is.EqualTo(("lnurl.status", "not found")));
    }

    [TestCase(999, Verdict.Fail)]
    [TestCase(1000, Verdict.Pass)]
    [TestCase(100_000_000, Verdict.Pass)]
    [TestCase(100_000_001, Verdict.Fail)]
    public void 金額が範囲に入るか(long msat, Verdict expected) => Assert.That(ZapBuilder.Provider.CheckAmount(msat).Verdict, Is.EqualTo(expected));
}
