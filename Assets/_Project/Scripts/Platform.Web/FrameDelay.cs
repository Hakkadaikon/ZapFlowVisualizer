using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using ZapFlow.Application;

namespace ZapFlow.Platform.Web;

/// <summary>Unity のフレームで数える待ち時間。</summary>
public sealed class FrameDelay : IDelay
{
    public Task WaitAsync(TimeSpan time, CancellationToken cancel) => UniTask.Delay(time, DelayType.Realtime, PlayerLoopTiming.Update, cancel).AsTask();
}
