using System.Collections.Generic;

namespace ZapFlow.ViewModel;

/// <summary>画面の文言。言語を足すときは All に1つ加える。言葉は docs/用語集.md に合わせる。</summary>
public static class Messages
{
    /// <summary>その言語に文言が無いときに使う言語。</summary>
    public const string Fallback = "en";

    static readonly Dictionary<string, string> Japanese = new()
    {
        ["language"] = "日本語",
        ["language.next"] = "English",
        ["app.subtitle"] = "Zap の手順を検証して見せる道具",
        ["checks.title"] = "起動の確認",
        ["checks.ready"] = "使えます",
        ["checks.running"] = "確認中",
        ["check.relay"] = "Nostr リレーへの接続",
        ["check.signature"] = "署名と検証",
        ["verdict.Pass"] = "合格",
        ["verdict.Fail"] = "違反",
        ["verdict.Warning"] = "注意",
        ["verdict.Unknown"] = "判定不能",
        ["verdict.NotApplicable"] = "対象外",
        ["copy"] = "結果をコピー",
        ["copy.done"] = "コピーしました",
        ["copy.failed"] = "コピーできませんでした",
        ["actor.RoutingNode"] = "中継ノード",
        ["frame"] = "{0} fps（中央値 {1} ms）",
    };

    static readonly Dictionary<string, string> English = new()
    {
        ["language"] = "English",
        ["language.next"] = "日本語",
        ["app.subtitle"] = "Verifies and shows each step of a zap",
        ["checks.title"] = "Startup checks",
        ["checks.ready"] = "Ready",
        ["checks.running"] = "Checking",
        ["check.relay"] = "Nostr relay connection",
        ["check.signature"] = "Signing and verifying",
        ["verdict.Pass"] = "Pass",
        ["verdict.Fail"] = "Fail",
        ["verdict.Warning"] = "Warning",
        ["verdict.Unknown"] = "Unknown",
        ["verdict.NotApplicable"] = "N/A",
        ["copy"] = "Copy results",
        ["copy.done"] = "Copied",
        ["copy.failed"] = "Could not copy",
        ["actor.RoutingNode"] = "Routing nodes",
        ["frame"] = "{0} fps (median {1} ms)",
    };

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> All { get; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>> { ["ja"] = Japanese, ["en"] = English };
}
