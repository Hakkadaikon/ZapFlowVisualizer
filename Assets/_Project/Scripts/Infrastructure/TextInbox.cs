using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ZapFlow.Application;

namespace ZapFlow.Infrastructure;

/// <summary>届いた文字列を、待っている側へ順に渡す。</summary>
public sealed class TextInbox
{
    readonly Queue<string> received = new();
    TaskCompletionSource<string>? waiting;
    bool closed;

    public async Task<string> ReceiveAsync(CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (received.Count > 0) return received.Dequeue();
        if (closed) throw new TransportException("接続が切れました");
        var next = waiting = new();
        using (cancel.Register(() => next.TrySetCanceled())) return await next.Task;
    }

    public void Add(string text)
    {
        // 結果を渡すと、受け取った側がその場で次を待ち始める。先に空けないと、その待ちを消してしまう
        var next = waiting;
        waiting = null;
        if (next is null || !next.TrySetResult(text)) received.Enqueue(text);
    }

    public void Close()
    {
        closed = true;
        waiting?.TrySetException(new TransportException("接続が切れました"));
    }
}
