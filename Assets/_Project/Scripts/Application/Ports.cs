using System;
using System.Threading;
using System.Threading.Tasks;
using ZapFlow.Domain;

namespace ZapFlow.Application;

/// <summary>動く環境ごとに違う通信を吸収する。</summary>
public interface IPlatformTransport
{
    /// <summary>リレーにつなぐ。つながらなければ <see cref="TransportException"/>。</summary>
    Task<ITextSocket> ConnectAsync(Uri relay, CancellationToken cancel);
}

/// <summary>文字列をやり取りする1本の接続。Dispose で閉じる。</summary>
public interface ITextSocket : IDisposable
{
    void Send(string text);
    /// <summary>次の文字列を待つ。切れたら <see cref="TransportException"/>。</summary>
    Task<string> ReceiveAsync(CancellationToken cancel);
}

public sealed class TransportException : Exception
{
    public TransportException(string message) : base(message) { }
}

/// <summary>待ち時間。Web では Task.Delay も CancellationTokenSource の時間切れも使えないので、必ずここを通す。</summary>
public interface IDelay
{
    Task WaitAsync(TimeSpan time, CancellationToken cancel);
}

public interface IClipboard
{
    /// <summary>書き込めたら true。ブラウザーは、押した直後でないと断ることがある。</summary>
    Task<bool> CopyAsync(string text);
}

/// <summary>起動したときに確かめる1項目。</summary>
public interface ISelfCheck
{
    /// <summary>文言のキー。</summary>
    string Name { get; }
    Task<Verdict> RunAsync(CancellationToken cancel);
}

/// <summary>文言のキーと値から、選んだ言語の文を作る。</summary>
public interface ILocalizer
{
    string Language { get; }
    event Action? Changed;
    void Use(string language);
    string Text(string key, params object[] values);
}
