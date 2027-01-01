using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using ZapFlow.Application;
using ZapFlow.Domain;
using ZapFlow.Infrastructure;
using ZapFlow.ViewModel;

namespace ZapFlow.Tests;

public class RelayCheckTests
{
    sealed class Socket : ITextSocket
    {
        public Queue<string> Answers = new();
        public List<string> Sent = new();
        public bool Closed;
        public void Send(string text) => Sent.Add(text);
        public Task<string> ReceiveAsync(CancellationToken cancel) => Answers.Count > 0 ? Task.FromResult(Answers.Dequeue()) : new TaskCompletionSource<string>().Task;
        public void Dispose() => Closed = true;
    }

    sealed class Transport : IPlatformTransport
    {
        public Socket? Socket = new();
        public Task<ITextSocket> ConnectAsync(Uri relay, CancellationToken cancel)
            => Socket is null ? Task.FromException<ITextSocket>(new TransportException("closed")) : Task.FromResult<ITextSocket>(Socket);
    }

    sealed class Delay : IDelay
    {
        public bool Elapsed;
        public Task WaitAsync(TimeSpan time, CancellationToken cancel) => Elapsed ? Task.CompletedTask : new TaskCompletionSource<bool>().Task;
    }

    static Task<Verdict> Run(Transport transport, bool elapsed = false)
        => new RelayCheck(transport, new Delay { Elapsed = elapsed }, new("wss://relay.example.com")).RunAsync(default);

    [TestCase("[\"EVENT\",\"check\",{}]", Verdict.Pass)]
    [TestCase("[\"EOSE\",\"check\"]", Verdict.Pass)]
    [TestCase("[\"CLOSED\",\"check\",\"auth-required: \"]", Verdict.Unknown)]
    public async Task 返事に応じて判定し接続を閉じる(string answer, Verdict expected)
    {
        var transport = new Transport();
        transport.Socket!.Answers.Enqueue("[\"NOTICE\",\"hello\"]");
        transport.Socket.Answers.Enqueue(answer);
        Assert.That(await Run(transport), Is.EqualTo(expected));
        Assert.That(transport.Socket.Sent, Has.Count.EqualTo(1));
        Assert.That(transport.Socket.Closed, Is.True);
    }

    [Test]
    public async Task つながらなければ違反ではなく判定不能() => Assert.That(await Run(new Transport { Socket = null }), Is.EqualTo(Verdict.Unknown));

    [Test]
    public async Task 返事が無ければ時間切れで判定不能() => Assert.That(await Run(new Transport(), true), Is.EqualTo(Verdict.Unknown));
}

public class StartupViewModelTests
{
    sealed class Check : ISelfCheck
    {
        readonly Func<Verdict> run;
        public Check(string name, Func<Verdict> run) { Name = name; this.run = run; }
        public string Name { get; }
        public Task<Verdict> RunAsync(CancellationToken cancel) => Task.FromResult(run());
    }

    sealed class Clipboard : IClipboard
    {
        public string? Text;
        public bool Allowed = true;
        public Task<bool> CopyAsync(string text) { Text = text; return Task.FromResult(Allowed); }
    }

    [Test]
    public async Task 途中で例外が出ても残りを確かめる()
    {
        using var vm = new StartupViewModel(new[] { new Check("R3", () => throw new InvalidOperationException()), new Check("ZLinq", () => Verdict.Pass) }, new Clipboard(), new Localizer("ja"));
        Assert.That(vm.Rows.Select(x => x.Verdict), Is.All.Null);
        await vm.RunAsync(default);
        Assert.That(vm.Rows.Select(x => x.Verdict), Is.EqualTo(new Verdict?[] { Verdict.Fail, Verdict.Pass }));
        Assert.That(vm.IsRunning.CurrentValue, Is.False);
    }

    [Test]
    public async Task 結果を選んだ言語でコピーする()
    {
        var clipboard = new Clipboard();
        using var vm = new StartupViewModel(new[] { new Check("check.relay", () => Verdict.Unknown) }, clipboard, new Localizer("ja"));
        await vm.RunAsync(default);
        await vm.CopyAsync();
        Assert.That(clipboard.Text, Is.EqualTo("- Nostr リレーへの接続: 判定不能"));
        Assert.That(vm.Notice.CurrentValue, Is.EqualTo("copy.done"));
        clipboard.Allowed = false;
        await vm.CopyAsync();
        Assert.That(vm.Notice.CurrentValue, Is.EqualTo("copy.failed"));
    }
}

public class SchnorrTests
{
    static byte[] Hex(string text) => Enumerable.Range(0, text.Length / 2).Select(i => Convert.ToByte(text.Substring(i * 2, 2), 16)).ToArray();

    // BIP-340 のテストベクトル 0
    const string Pubkey = "F9308A019258C31049344F85F89D5229B531C845836F99B08601F113BCE036F9";
    const string Signature = "E907831F80848D1069A5371B402410364BDF1C5F8307B0084C55F1CE2DCA821525F66A4A85EA8B71E482A74F382D2CE5EBEEE8FDB2172F477DF4900D310536C0";

    [Test]
    public void BIP340の例を正しく判定する()
    {
        var hash = new byte[32];
        Assert.That(Schnorr.Verify(Hex(Pubkey), hash, Hex(Signature)), Is.True);
        hash[0] = 1;
        Assert.That(Schnorr.Verify(Hex(Pubkey), hash, Hex(Signature)), Is.False);
        Assert.That(Schnorr.Verify(new byte[31], hash, new byte[3]), Is.False);
    }

    [Test]
    public void 使い捨ての鍵は毎回違い署名を検証できる()
    {
        using EphemeralSigner a = new(), b = new();
        var hash = new byte[32];
        Assert.That(a.Pubkey, Is.Not.EqualTo(b.Pubkey));
        Assert.That(Schnorr.Verify(a.Pubkey, hash, a.Sign(hash)), Is.True);
        Assert.That(Schnorr.Verify(b.Pubkey, hash, a.Sign(hash)), Is.False);
    }
}

public class TextInboxTests
{
    [Test]
    public async Task 受け取った直後に次を待っても取りこぼさない()
    {
        var inbox = new TextInbox();
        var received = new List<string>();
        async Task ReadAsync() { while (received.Count < 3) received.Add(await inbox.ReceiveAsync(default)); }
        var reading = ReadAsync();
        foreach (var text in new[] { "AUTH", "EVENT", "EOSE" }) inbox.Add(text);
        Assert.That(reading.IsCompleted, Is.True);
        await reading;
        Assert.That(received, Is.EqualTo(new[] { "AUTH", "EVENT", "EOSE" }));
    }

    [Test]
    public void 切れたら届いた分を渡してから例外にする()
    {
        var inbox = new TextInbox();
        inbox.Add("EVENT");
        inbox.Close();
        Assert.That(inbox.ReceiveAsync(default).Result, Is.EqualTo("EVENT"));
        Assert.ThrowsAsync<TransportException>(() => inbox.ReceiveAsync(default));
    }

    [Test]
    public async Task 待つのをやめた後に届いた文字列は次の人に渡る()
    {
        var inbox = new TextInbox();
        using var stop = new CancellationTokenSource();
        var first = inbox.ReceiveAsync(stop.Token);
        stop.Cancel();
        inbox.Add("EVENT");
        var canceled = false;
        try { await first; } catch (OperationCanceledException) { canceled = true; } // Unity では続きが次のフレームに回るので、待ってから見る
        Assert.That(canceled, Is.True);
        Assert.That(await inbox.ReceiveAsync(default), Is.EqualTo("EVENT"));
    }
}
