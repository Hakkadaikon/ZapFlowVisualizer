using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AOT;
using ZapFlow.Application;

namespace ZapFlow.Platform.Web;

public sealed class WebClipboard : IClipboard
{
    delegate void CopyCallback(int ok);
    static TaskCompletionSource<bool>? pending;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void ZapFlowCopy(string text, CopyCallback callback);
#else
    static void ZapFlowCopy(string text, CopyCallback callback) { UnityEngine.GUIUtility.systemCopyBuffer = text; callback(1); }
#endif

    public Task<bool> CopyAsync(string text)
    {
        pending?.TrySetResult(false);
        var current = pending = new();
        ZapFlowCopy(text, OnCopied);
        return current.Task;
    }

    [MonoPInvokeCallback(typeof(CopyCallback))]
    static void OnCopied(int ok) => pending?.TrySetResult(ok != 0);
}
