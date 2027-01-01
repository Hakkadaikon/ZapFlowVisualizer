using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using MemoryPack;
using MessagePipe;
using Microsoft.Extensions.Logging;
using ObservableCollections;
using R3;
using ZapFlow.Application;
using ZapFlow.Domain;
using ZapFlow.Infrastructure;
using ZLinq;
using ZLogger;

namespace ZapFlow.Bootstrap;

/// <summary>1つのライブラリが、変換後の Web でも動くかを小さく試す。</summary>
public sealed class LibraryCheck : ISelfCheck
{
    readonly Func<CancellationToken, Task<bool>> run;
    public LibraryCheck(string name, Func<CancellationToken, Task<bool>> run) { Name = name; this.run = run; }
    public LibraryCheck(string name, Func<bool> run) : this(name, _ => Task.FromResult(run())) { }

    public string Name { get; }
    public async Task<Verdict> RunAsync(CancellationToken cancel) => await run(cancel) ? Verdict.Pass : Verdict.Fail;
}

[MemoryPackable]
public partial record CheckNote(int Number, string Text);

public readonly record struct Ping(int Number);

public static partial class LibraryChecks
{
    public static ISelfCheck[] Create(ILogger logger, IPublisher<Ping> publisher, ISubscriber<Ping> subscriber) => new ISelfCheck[]
    {
        new LibraryCheck("R3", async cancel =>
        {
            // フレームをまたぐ時計も、Unity 用の TimeProvider で動くことを確かめる
            var values = await Observable.Timer(TimeSpan.FromMilliseconds(50), UnityTimeProvider.Update).Select(_ => 7).ToArrayAsync(cancel);
            return values.SequenceEqual(new[] { 7 });
        }),
        new LibraryCheck("ObservableCollections", () =>
        {
            var list = new ObservableList<int>();
            var count = 0;
            using var _ = list.ObserveAdd().Subscribe(x => count += x.Value);
            list.Add(3);
            return count == 3;
        }),
        new LibraryCheck("UniTask", async cancel => { await UniTask.DelayFrame(2, cancellationToken: cancel); return true; }),
        new LibraryCheck("MessagePipe", () =>
        {
            var received = 0;
            using var _ = subscriber.Subscribe(x => received = x.Number);
            publisher.Publish(new(5));
            return received == 5;
        }),
        new LibraryCheck("MemoryPack", () =>
        {
            var note = new CheckNote(9735, "投稿");
            return MemoryPackSerializer.Deserialize<CheckNote>(MemoryPackSerializer.Serialize(note)) == note;
        }),
        new LibraryCheck("ZLogger", () => { LogReady(logger, 1); return logger.IsEnabled(LogLevel.Information); }),
        new LibraryCheck("ZString / ZLinq", () => ZString.Concat("kind:", Flow.Steps.AsValueEnumerable().Count(x => x.IsVerifiable)) == "kind:7"),
        new LibraryCheck("check.signature", () =>
        {
            using var signer = new EphemeralSigner();
            var hash = new byte[32];
            var signature = signer.Sign(hash);
            if (!Schnorr.Verify(signer.Pubkey, hash, signature)) return false;
            hash[0] ^= 1;
            return !Schnorr.Verify(signer.Pubkey, hash, signature); // 書き換えたら通らない
        }),
    };

    [ZLoggerMessage(LogLevel.Information, "[ZF] ZLogger ready {number}")]
    static partial void LogReady(ILogger logger, int number);
}
