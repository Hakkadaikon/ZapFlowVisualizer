using System.Linq;
using NUnit.Framework;
using ZapFlow.Domain;

namespace ZapFlow.Tests;

public class FlowTests
{
    [Test]
    public void 手順は番号の順に13個ある()
        => Assert.That(Flow.Steps.Select(x => (int)x.Step), Is.EqualTo(Enumerable.Range(1, 13)));

    [Test]
    public void 公開情報から確かめられないのはウォレットの中とLightningの支払いだけ()
        => Assert.That(Flow.Steps.Where(x => !x.IsVerifiable).Select(x => (int)x.Step), Is.EqualTo(new[] { 6, 7, 8, 9, 10, 11 }));

    [Test]
    public void HTLCを送るのはアプリではなく送金者のウォレット()
        => Assert.That(Flow.Steps.Single(x => x.Step is Step.SendHtlc).From, Is.EqualTo(Actor.SenderWallet));

    [Test]
    public void ZapReceiptを公開するのはウォレットサービスで検証するのは表示するアプリ()
    {
        Assert.That(Flow.Steps.Single(x => x.Step is Step.PublishZapReceipt), Has.Property("From").EqualTo(Actor.WalletService).And.Property("To").EqualTo(Actor.Relay));
        Assert.That(Flow.Steps.Single(x => x.Step is Step.VerifyZapReceipt).To, Is.EqualTo(Actor.ViewerApp));
    }
}

public class RelayUrlTests
{
    [TestCase("wss://relay.example.com")]
    [TestCase(" wss://relay.example.com:7777/path ")]
    [TestCase("wss://8.8.8.8/")]
    public void wssの公開アドレスは受け付ける(string text) => Assert.That(RelayUrl.TryParse(text, out _), Is.True);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("relay.example.com")]
    [TestCase("ws://relay.example.com")]
    [TestCase("https://relay.example.com")]
    [TestCase("wss://user:pass@relay.example.com")]
    [TestCase("wss://localhost")]
    [TestCase("wss://printer.local")]
    [TestCase("wss://127.0.0.1")]
    [TestCase("wss://10.0.0.1")]
    [TestCase("wss://172.16.0.1")]
    [TestCase("wss://192.168.1.1")]
    [TestCase("wss://169.254.1.1")]
    [TestCase("wss://[::1]")]
    [TestCase("wss://[fd00::1]")]
    [TestCase("wss://[::ffff:192.168.0.1]")]
    public void 暗号化しない接続とローカルのアドレスは断る(string? text) => Assert.That(RelayUrl.TryParse(text, out _), Is.False);
}
