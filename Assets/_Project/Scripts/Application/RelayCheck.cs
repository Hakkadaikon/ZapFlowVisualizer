using System;
using System.Threading;
using System.Threading.Tasks;
using ZapFlow.Domain;

namespace ZapFlow.Application;

/// <summary>リレーにつなぎ、Zap Receipt を1件求めて、返事が来るかを確かめる。</summary>
public sealed class RelayCheck : ISelfCheck
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    const string Request = "[\"REQ\",\"check\",{\"kinds\":[9735],\"limit\":1}]";

    readonly IPlatformTransport transport;
    readonly IDelay delay;
    readonly Uri relay;

    public RelayCheck(IPlatformTransport transport, IDelay delay, Uri relay)
    {
        this.transport = transport;
        this.delay = delay;
        this.relay = relay;
    }

    public string Name => "check.relay";

    /// <summary>つながらない、返事が無いときは「判定不能」。リレー側の都合かもしれず、違反とは言えない。</summary>
    public async Task<Verdict> RunAsync(CancellationToken cancel)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var answer = AskAsync(stop.Token);
        var timeout = delay.WaitAsync(Timeout, stop.Token);
        try
        {
            return await Task.WhenAny(answer, timeout) == answer && await answer ? Verdict.Pass : Verdict.Unknown;
        }
        catch (TransportException) { return Verdict.Unknown; }
        finally
        {
            stop.Cancel(); // 待ち残した方を止める
            Forget(answer);
            Forget(timeout);
            cancel.ThrowIfCancellationRequested();
        }
    }

    async Task<bool> AskAsync(CancellationToken cancel)
    {
        using var socket = await transport.ConnectAsync(relay, cancel);
        socket.Send(Request);
        while (true)
        {
            var text = await socket.ReceiveAsync(cancel);
            if (text.StartsWith("[\"EVENT\",\"check\"") || text.StartsWith("[\"EOSE\",\"check\"")) return true;
            if (text.StartsWith("[\"CLOSED\",\"check\"")) return false;
        }
    }

    /// <summary>もう待たない Task の例外を、見たことにする。</summary>
    static void Forget(Task task) => task.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
}
