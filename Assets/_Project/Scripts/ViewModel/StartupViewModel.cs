using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ObservableCollections;
using R3;
using ZapFlow.Application;
using ZapFlow.Domain;

namespace ZapFlow.ViewModel;

/// <summary>1項目の名前と判定。判定が null の間は確認中。</summary>
public sealed record CheckRow(string Name, Verdict? Verdict);

/// <summary>起動の確認。M0 の画面で、使うものがこの環境で動くかを見せる。</summary>
public sealed class StartupViewModel : IDisposable
{
    readonly IReadOnlyList<ISelfCheck> checks;
    readonly IClipboard clipboard;
    readonly ILocalizer localizer;
    readonly ReactiveProperty<bool> isRunning = new(false);
    readonly ReactiveProperty<string?> notice = new(null);

    public StartupViewModel(IEnumerable<ISelfCheck> checks, IClipboard clipboard, ILocalizer localizer)
    {
        this.checks = checks.ToArray();
        this.clipboard = clipboard;
        this.localizer = localizer;
        foreach (var check in this.checks) Rows.Add(new(check.Name, null));
    }

    public ObservableList<CheckRow> Rows { get; } = new();
    public ReadOnlyReactiveProperty<bool> IsRunning => isRunning;
    /// <summary>コピーの結果の、文言のキー。</summary>
    public ReadOnlyReactiveProperty<string?> Notice => notice;

    /// <summary>1項目ずつ確かめる。例外が出た項目は「違反」とし、残りは続ける。</summary>
    public async Task RunAsync(CancellationToken cancel)
    {
        isRunning.Value = true;
        try
        {
            for (var i = 0; i < checks.Count; i++)
            {
                Verdict verdict;
                try { verdict = await checks[i].RunAsync(cancel); }
                catch (Exception e) when (e is not OperationCanceledException) { verdict = Verdict.Fail; }
                Rows[i] = Rows[i] with { Verdict = verdict };
            }
        }
        finally { isRunning.Value = false; }
    }

    public async Task CopyAsync() => notice.Value = await clipboard.CopyAsync(ToMarkdown()) ? "copy.done" : "copy.failed";

    public string ToMarkdown() => string.Join("\n", Rows.Select(x => $"- {localizer.Text(x.Name)}: {localizer.Text(x.Verdict is { } v ? $"verdict.{v}" : "checks.running")}"));

    public void Dispose()
    {
        isRunning.Dispose();
        notice.Dispose();
    }
}
