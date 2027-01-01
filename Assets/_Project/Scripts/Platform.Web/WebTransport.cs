using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AOT;
using ZapFlow.Application;
using ZapFlow.Infrastructure;

namespace ZapFlow.Platform.Web;

/// <summary>ブラウザーの WebSocket。Web では ClientWebSocket が使えない。</summary>
public sealed class WebTransport : IPlatformTransport
{
    /// <summary>これより長い文字列は捨てる。相手が送る大きさを信用しない。</summary>
    const int MaxLength = 1024 * 1024;

    delegate void SocketCallback(int id, int kind, IntPtr text);
    static readonly Dictionary<int, WebSocketConnection> Open = new();

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int ZapFlowSocketOpen(string url, int maxLength, SocketCallback callback);
    [DllImport("__Internal")] static extern void ZapFlowSocketSend(int id, string text);
    [DllImport("__Internal")] static extern void ZapFlowSocketClose(int id);
#else
    static int ZapFlowSocketOpen(string url, int maxLength, SocketCallback callback) => 0; // エディターではつながらない
    static void ZapFlowSocketSend(int id, string text) { }
    static void ZapFlowSocketClose(int id) { }
#endif

    public async Task<ITextSocket> ConnectAsync(Uri relay, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var id = ZapFlowSocketOpen(relay.AbsoluteUri, MaxLength, OnEvent);
        if (id == 0) throw new TransportException("WebSocket を開けませんでした");
        var connection = new WebSocketConnection(id);
        Open.Add(id, connection);
        try
        {
            await connection.WaitOpenAsync(cancel);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    [MonoPInvokeCallback(typeof(SocketCallback))]
    static void OnEvent(int id, int kind, IntPtr text)
    {
        if (!Open.TryGetValue(id, out var connection)) return;
        switch (kind)
        {
            case 0: connection.OnOpen(); break;
            case 1: connection.OnText(Marshal.PtrToStringUTF8(text) ?? ""); break;
            default: Open.Remove(id); connection.OnClosed(); break;
        }
    }

    sealed class WebSocketConnection : ITextSocket
    {
        readonly int id;
        readonly TextInbox inbox = new();
        readonly TaskCompletionSource<bool> opened = new();

        public WebSocketConnection(int id) => this.id = id;

        public async Task WaitOpenAsync(CancellationToken cancel)
        {
            using (cancel.Register(() => opened.TrySetCanceled())) await opened.Task;
        }

        public void Send(string text) => ZapFlowSocketSend(id, text);

        public Task<string> ReceiveAsync(CancellationToken cancel) => inbox.ReceiveAsync(cancel);

        public void OnOpen() => opened.TrySetResult(true);

        public void OnText(string text) => inbox.Add(text);

        public void OnClosed()
        {
            opened.TrySetException(new TransportException("つながりませんでした"));
            inbox.Close();
        }

        public void Dispose()
        {
            if (Open.Remove(id)) ZapFlowSocketClose(id);
            inbox.Close();
        }
    }
}
